
using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Threading.RateLimiting;

using BankingInsurance.Api;
using BankingInsurance.Api.Models;
using BankingInsurance.Api.Services;
using BankingInsurance.Api.Repositories;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;

using Prometheus;

var builder = WebApplication.CreateBuilder(args);

// ==================================================
// 1. CONTROLLERS
// ==================================================

builder.Services.AddControllers();

// ==================================================
// 2. APPLICATION DEPENDENCY INJECTION
// ==================================================

builder.Services.AddScoped<LoginRepository>();
builder.Services.AddScoped<LegacyPasswordVerifier>();
builder.Services.AddScoped<CustomerRecordRepository>();
builder.Services.AddScoped<DashboardRepository>();
builder.Services.AddScoped<BankingInsurance.Api.LoginAttemptRepository>();

builder.Services.AddScoped<AuthenticatorOtpService>();
builder.Services.AddScoped<UserTwoFactorRepository>();
builder.Services.AddScoped<EmailOtpService>();

builder.Services.AddSingleton<TwoFactorMethodResolver>();

builder.Services.Configure<TwoFactorSettings>(
    builder.Configuration.GetSection("TwoFactor"));

// ==================================================
// 3. POLICY SETTINGS VALIDATION
// ==================================================

builder.Services
    .AddOptions<PolicySettings>()
    .Bind(builder.Configuration.GetSection("PolicySettings"))

    .Validate(
        x => !string.IsNullOrWhiteSpace(x.StorageRoot),
        "PolicySettings:StorageRoot is required.")

    .Validate(
        x => !string.IsNullOrWhiteSpace(x.TesseractPath),
        "PolicySettings:TesseractPath is required.")

    .Validate(
        x => !string.IsNullOrWhiteSpace(x.TessDataPath),
        "PolicySettings:TessDataPath is required.")

    .Validate(
        x => !string.IsNullOrWhiteSpace(x.PopplerPath),
        "PolicySettings:PopplerPath is required.")

    .Validate(
        x => !string.IsNullOrWhiteSpace(x.OcrLanguage),
        "PolicySettings:OcrLanguage is required.")

    .Validate(
        x => x.OcrDpi >= 150 && x.OcrDpi <= 600,
        "PolicySettings:OcrDpi must be between 150 and 600.")

    .Validate(
        x => x.MaxPdfPages >= 1 && x.MaxPdfPages <= 500,
        "PolicySettings:MaxPdfPages must be between 1 and 500.")

    .Validate(
        x => x.MaxFileSizeBytes > 0 &&
             x.MaxFilesPerBatch > 0 &&
             x.MinimumOcrTextLength >= 0,
        "Invalid policy document processing limits.")

    .ValidateOnStart();

// Policy services

builder.Services.AddScoped<PolicyValidationService>();
builder.Services.AddScoped<PdfTextExtractionService>();
builder.Services.AddScoped<TesseractOcrService>();
builder.Services.AddScoped<ExcelPolicyExtractionService>();
builder.Services.AddScoped<PolicyDocumentExtractionService>();
builder.Services.AddScoped<PolicyFieldExtractionService>();
builder.Services.AddScoped<LocalPolicyOcrService>();
builder.Services.AddScoped<PolicyImportRepository>();
builder.Services.AddScoped<PolicyReviewRepository>();
builder.Services.AddScoped<PolicyImportProcessingService>();

// ==================================================
// 4. MEMORY CACHE
// ==================================================

builder.Services.AddMemoryCache();

// ==================================================
// 5. REDIS / GARNET DISTRIBUTED CACHE
// ==================================================

var redisConnection =
    builder.Configuration.GetConnectionString("Redis");

if (string.IsNullOrWhiteSpace(redisConnection))
{
    throw new InvalidOperationException(
        "ConnectionStrings:Redis is not configured.");
}

builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnection;
    options.InstanceName = "BankInsurance:";
});

builder.Services.AddScoped<RedisTestService>();



// ==================================================
// 6. DATA PROTECTION - DEVELOPMENT / UAT / PRODUCTION
// ==================================================

var environmentName = builder.Environment.EnvironmentName;
var isDevelopment = builder.Environment.IsDevelopment();

var dataProtectionSection =
    builder.Configuration.GetSection("DataProtection");

var usePersistentKeys =
    dataProtectionSection.GetValue<bool>("UsePersistentKeys");

var keyPath =
    dataProtectionSection["KeyPath"];

var applicationName =
    dataProtectionSection["ApplicationName"];

var protectKeysWithDpapi =
    dataProtectionSection.GetValue<bool>("ProtectKeysWithDpapi");

Console.WriteLine("========== DATA PROTECTION CONFIGURATION ==========");
Console.WriteLine($"Environment: {environmentName}");
Console.WriteLine($"UsePersistentKeys: {usePersistentKeys}");
Console.WriteLine($"KeyPath: {keyPath}");
Console.WriteLine($"ApplicationName: {applicationName}");
Console.WriteLine($"ProtectKeysWithDpapi: {protectKeysWithDpapi}");
Console.WriteLine("====================================================");

if (!usePersistentKeys)
{
    throw new InvalidOperationException(
        "DataProtection:UsePersistentKeys must be true.");
}

if (string.IsNullOrWhiteSpace(keyPath) ||
    !Path.IsPathFullyQualified(keyPath))
{
    throw new InvalidOperationException(
        "DataProtection:KeyPath must be a valid absolute path.");
}

if (!isDevelopment &&
    string.IsNullOrWhiteSpace(applicationName))
{
    throw new InvalidOperationException(
        "DataProtection:ApplicationName is required outside Development.");
}

if (protectKeysWithDpapi && !OperatingSystem.IsWindows())
{
    throw new InvalidOperationException(
        "DPAPI protection requires Windows.");
}

// Create key directory.
Directory.CreateDirectory(keyPath);

// Verify write access.
var testFile = Path.Combine(
    keyPath,
    $"dp-test-{Guid.NewGuid():N}.tmp");

try
{
    File.WriteAllText(testFile, "DataProtection access test");
    File.Delete(testFile);
}
catch (Exception ex)
{
    throw new InvalidOperationException(
        $"Cannot write to DataProtection directory: {keyPath}", ex);
}

// Register Data Protection.
var dataProtectionBuilder = builder.Services
    .AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keyPath));

// IMPORTANT:
// Keep the existing Development discriminator behavior.
// Do not set ApplicationName in Development because your
// existing local encrypted secrets may use the default discriminator.

if (!isDevelopment)
{
    dataProtectionBuilder.SetApplicationName(applicationName);
}

// Enable DPAPI only when explicitly configured.
if (protectKeysWithDpapi)
{
    dataProtectionBuilder.ProtectKeysWithDpapi(
        protectToLocalMachine: true);
}

Console.WriteLine(
    $"Data Protection initialized successfully for {environmentName}.");

// // ==================================================
// // 6. DATA PROTECTION
// // IMPORTANT: USED FOR AUTHENTICATOR SECRET ENCRYPTION
// // ==================================================
// Console.WriteLine("========== DATA PROTECTION DIAGNOSTICS ==========");
// Console.WriteLine(
//     $"Environment: {builder.Environment.EnvironmentName}");

// var dataProtectionSection =
//     builder.Configuration.GetSection("DataProtection");

// var usePersistentKeys =
//     dataProtectionSection.GetValue<bool>("UsePersistentKeys");
// Console.WriteLine(
//     $"UsePersistentKeys: {usePersistentKeys}");
// var keyPath =
//     dataProtectionSection["KeyPath"];

// Console.WriteLine(
//     $"KeyPath: {keyPath}");

// var applicationName =
//     dataProtectionSection["ApplicationName"];
//     Console.WriteLine(
//     $"ApplicationName: {applicationName}");


// var protectKeysWithDpapi =
//     dataProtectionSection.GetValue<bool>("ProtectKeysWithDpapi");

// Console.WriteLine(
//     $"protectKeysWithDpapi: {protectKeysWithDpapi}");
// Console.WriteLine("=================================================");
// if (!usePersistentKeys)
// {
//     throw new InvalidOperationException(
//         "DataProtection:UsePersistentKeys must be true.");
// }

// if (string.IsNullOrWhiteSpace(keyPath))
// {
//     throw new InvalidOperationException(
//         "DataProtection:KeyPath is required.");
// }

// if (!Path.IsPathFullyQualified(keyPath))
// {
//     throw new InvalidOperationException(
//         "DataProtection:KeyPath must be an absolute path.");
// }

// if (string.IsNullOrWhiteSpace(applicationName))
// {
//     throw new InvalidOperationException(
//         "DataProtection:ApplicationName is required.");
// }

// if (protectKeysWithDpapi && !OperatingSystem.IsWindows())
// {
//     throw new InvalidOperationException(
//         "DPAPI key protection can only be enabled on Windows.");
// }

// // Create the persistent key directory if it does not exist.

// Directory.CreateDirectory(keyPath);

// // Verify that the application can write to the key directory.

// var testFile = Path.Combine(
//     keyPath,
//     $"dp-test-{Guid.NewGuid():N}.tmp");

// try
// {
//     File.WriteAllText(testFile, "DataProtection directory access test");
//     File.Delete(testFile);
// }
// catch (Exception ex)
// {
//     throw new InvalidOperationException(
//         $"The application cannot write to DataProtection key directory: {keyPath}",
//         ex);
// }

// // Register Data Protection using the persistent key ring.

// var dataProtectionBuilder = builder.Services
//     .AddDataProtection()
//     // .SetApplicationName(applicationName)
//     .PersistKeysToFileSystem(new DirectoryInfo(keyPath));

// if (protectKeysWithDpapi)
// {
//     dataProtectionBuilder.ProtectKeysWithDpapi();
// }

// ==================================================
// 7. CORS CONFIGURATION
// ==================================================

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? Array.Empty<string>();

if (allowedOrigins.Length == 0 ||
    allowedOrigins.Any(string.IsNullOrWhiteSpace))
{
    throw new InvalidOperationException(
        "Cors:AllowedOrigins is not configured correctly.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactApp", policy =>
    {
        policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

// ==================================================
// 8. RATE LIMITING
// ==================================================

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;

    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",

            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

// ==================================================
// 9. SESSION SETTINGS
// ==================================================

var sessionSettings = builder.Configuration
    .GetSection("SessionSettings")
    .Get<SessionSettings>() ?? new SessionSettings();

if (sessionSettings.IdleTimeoutMinutes < 1 ||
    sessionSettings.AbsoluteTimeoutMinutes <
        sessionSettings.IdleTimeoutMinutes ||
    string.IsNullOrWhiteSpace(sessionSettings.CookieName))
{
    throw new InvalidOperationException(
        "Invalid SessionSettings configuration.");
}

// ==================================================
// 10. COOKIE AUTHENTICATION
// ==================================================

builder.Services
    .AddAuthentication(
        CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = sessionSettings.CookieName;

        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;

        options.Cookie.SameSite = SameSiteMode.Lax;

        options.Cookie.SecurePolicy =
            sessionSettings.RequireHttps
                ? CookieSecurePolicy.Always
                : CookieSecurePolicy.SameAsRequest;

        options.ExpireTimeSpan =
            TimeSpan.FromMinutes(
                sessionSettings.IdleTimeoutMinutes);

        options.SlidingExpiration = true;

        // Absolute session timeout validation.

        options.Events.OnValidatePrincipal = async context =>
        {
            var startedClaim = context.Principal?
                .FindFirst("SessionStartedUtc")?.Value;

            if (!DateTimeOffset.TryParse(
                startedClaim,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var sessionStartedUtc))
            {
                context.RejectPrincipal();

                await context.HttpContext.SignOutAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme);

                return;
            }

            var absoluteTimeout = TimeSpan.FromMinutes(
                sessionSettings.AbsoluteTimeoutMinutes);

            if (DateTimeOffset.UtcNow - sessionStartedUtc >= absoluteTimeout)
            {
                context.RejectPrincipal();

                await context.HttpContext.SignOutAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };

        // Return HTTP 401 instead of redirecting API requests.

        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode =
                StatusCodes.Status401Unauthorized;

            return Task.CompletedTask;
        };

        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode =
                StatusCodes.Status403Forbidden;

            return Task.CompletedTask;
        };
    });

// ==================================================
// 11. AUTHORIZATION POLICIES
// ==================================================

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("PolicyMaker", policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole("PolicyMaker"));

    options.AddPolicy("PolicyChecker", policy =>
        policy.RequireAuthenticatedUser()
              .RequireRole("PolicyChecker"));
});

// ==================================================
// 12. BUILD APPLICATION
// ==================================================

var app = builder.Build();

// ==================================================
// 13. EXCEPTION HANDLING
// ==================================================

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler(errorApp =>
    {
        errorApp.Run(async context =>
        {
            var exceptionFeature =
                context.Features.Get<IExceptionHandlerFeature>();

            var logger = context.RequestServices
                .GetRequiredService<ILogger<Program>>();

            if (exceptionFeature?.Error != null)
            {
                logger.LogError(
                    exceptionFeature.Error,
                    "Unhandled API exception. RequestPath: {RequestPath}",
                    context.Request.Path);
            }

            context.Response.StatusCode =
                StatusCodes.Status500InternalServerError;

            context.Response.ContentType = "application/json";

            await context.Response.WriteAsJsonAsync(new
            {
                success = false,
                message = "An unexpected server error occurred."
            });
        });
    });
}

// ==================================================
// 14. MIDDLEWARE PIPELINE
// ==================================================

app.UseRouting();

app.UseCors("ReactApp");

app.UseRateLimiter();

app.UseAuthentication();

app.UseAuthorization();

// ==================================================
// 15. ENDPOINT MAPPING
// ==================================================

app.MapControllers();

app.MapMetrics("/metrics");

app.MapGet("/", () => Results.Ok(new
{
    status = "Running",
    application = "BankingInsurance.Api",
    environment = app.Environment.EnvironmentName
}));

app.MapGet("/health/live", () => Results.Ok(new
{
    status = "Healthy"
}));

// ==================================================
// 16. START APPLICATION
// ==================================================

app.Run();
