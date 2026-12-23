
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using BankingInsurance.Api.Models;


namespace BankingInsurance.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly LoginRepository _repository;
    private readonly ILogger<AuthController> _logger;
    private readonly LegacyPasswordVerifier _passwordVerifier;
    private readonly LoginAttemptRepository _loginAttemptRepository;
    private readonly EmailOtpService _emailOtpService;
    private readonly AuthenticatorOtpService _authenticatorOtpService;
    private readonly UserTwoFactorRepository _userTwoFactorRepository;
    private readonly IMemoryCache _cache;
    private readonly TwoFactorSettings _twoFactorSettings;

    private static readonly TimeSpan ChallengeLifetime =
        TimeSpan.FromMinutes(5);

    private const string ChallengeCachePrefix = "BI_LOGIN_2FA_";

    public AuthController(
        LoginRepository repository,
        ILogger<AuthController> logger,
        LegacyPasswordVerifier passwordVerifier,
        LoginAttemptRepository loginAttemptRepository,
        EmailOtpService emailOtpService,
        AuthenticatorOtpService authenticatorOtpService,
        UserTwoFactorRepository userTwoFactorRepository,
        IMemoryCache cache,
        IOptions<TwoFactorSettings> twoFactorOptions)
    {
        _repository = repository;
        _logger = logger;
        _passwordVerifier = passwordVerifier;
        _loginAttemptRepository = loginAttemptRepository;
        _emailOtpService = emailOtpService;
        _authenticatorOtpService = authenticatorOtpService;
        _userTwoFactorRepository = userTwoFactorRepository;
        _cache = cache;
        _twoFactorSettings = twoFactorOptions.Value;
    }

    // GET /api/auth/two-factor-options
    // React uses this to decide whether to display the method dropdown.
    [AllowAnonymous]
    [HttpGet("two-factor-options")]
    public IActionResult GetTwoFactorOptions()
    {
        var allowedMethods = GetAllowedMethods();

        return Ok(new
        {
            enabled = _twoFactorSettings.Enabled,
            allowMethodSelection =
                _twoFactorSettings.AllowMethodSelection,
            defaultMethod = _twoFactorSettings.DefaultMethod,
            allowedMethods
        });
    }

    // POST /api/auth/login
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest? request,
        CancellationToken cancellationToken)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.Username) ||
            string.IsNullOrEmpty(request.Password))
        {
            return BadRequest(new
            {
                message = "Username and password are required."
            });
        }

        string username = request.Username.Trim();

        if (username.Length > 50 || request.Password.Length > 1024)
        {
            return BadRequest(new
            {
                message = "Invalid login request."
            });
        }

        try
        {
            LoginData? loginData =
                await _repository.GetLoginDataAsync(
                    username, cancellationToken);

            if (loginData == null ||
                !loginData.AccountFound ||
                !loginData.UserFound ||
                string.IsNullOrWhiteSpace(loginData.UserId) ||
                string.IsNullOrEmpty(loginData.Password) ||
                string.IsNullOrEmpty(loginData.Salt))
            {
                return InvalidCredentials();
            }

            if (!loginData.InvalidAttemptLimit.HasValue ||
                loginData.InvalidAttemptLimit.Value <= 0)
            {
                _logger.LogError(
                    "InvalidAttempt configuration is missing or invalid.");

                return StatusCode(500, new
                {
                    message = "Unable to validate account status."
                });
            }

            int maxAttempts = loginData.InvalidAttemptLimit.Value;

            int? currentAttempts =
                await _loginAttemptRepository.GetFailedAttemptCountAsync(
                    username, cancellationToken);

            if (!currentAttempts.HasValue)
                return InvalidCredentials();

            if (currentAttempts.Value >= maxAttempts)
            {
                return Unauthorized(new
                {
                    message =
                        "Your account has been locked. Please contact your system administrator.",
                    attemptsRemaining = 0
                });
            }

            bool passwordValid = _passwordVerifier.Verify(
                request.Password,
                loginData.Salt,
                loginData.Password);

            if (!passwordValid)
            {
                await _loginAttemptRepository.UpdateAttemptAsync(
                    username, "Unsuccessful", cancellationToken);

                int? updatedAttempts =
                    await _loginAttemptRepository.GetFailedAttemptCountAsync(
                        username, cancellationToken);

                if (!updatedAttempts.HasValue)
                {
                    return StatusCode(500, new
                    {
                        message = "Unable to process login. Please try again."
                    });
                }

                int remaining = Math.Max(
                    0, maxAttempts - updatedAttempts.Value);

                if (updatedAttempts.Value >= maxAttempts)
                {
                    return Unauthorized(new
                    {
                        message =
                            "Your account has been locked. Please contact your system administrator.",
                        attemptsRemaining = 0
                    });
                }

                return Unauthorized(new
                {
                    message =
                        $"Invalid username or password. You have {remaining} login attempts left.",
                    attemptsRemaining = remaining
                });
            }

            // Preserve the existing account and password checks.
            if (!loginData.DaysToExpire.HasValue ||
                !loginData.DaysToPasswordExpire.HasValue ||
                !loginData.IsResetRequested.HasValue)
            {
                return StatusCode(500, new
                {
                    message = "Unable to validate account status."
                });
            }

            if (loginData.DaysToExpire.Value <= 0)
            {
                return StatusCode(403, new
                {
                    message = "Account has expired."
                });
            }

            if (loginData.DaysToPasswordExpire.Value <= 0)
            {
                return StatusCode(403, new
                {
                    message =
                        "Password has expired. Password reset is required."
                });
            }

            if (loginData.IsResetRequested.Value != 100)
            {
                return StatusCode(403, new
                {
                    message = "Password reset action is required."
                });
            }

            if (!loginData.RoleId.HasValue ||
                string.IsNullOrWhiteSpace(loginData.RoleName))
            {
                return StatusCode(403, new
                {
                    message = "User role is not configured."
                });
            }

            // If 2FA is disabled, retain the password-only login flow.
            // Do not reset the failed-attempt counter until all
            // required authentication steps have succeeded.
            if (!_twoFactorSettings.Enabled)
            {
                return await CompleteLoginAsync(
                    loginData, username, cancellationToken);
            }

            var allowedMethods = GetAllowedMethods();

            if (allowedMethods.Count == 0)
            {
                _logger.LogError(
                    "2FA is enabled but no valid methods are configured.");

                return StatusCode(500, new
                {
                    message = "Two-factor authentication is not configured correctly."
                });
            }

            // LoginRequest must include an optional TwoFactorMethod property.
            string method = ResolveMethod(
                request.TwoFactorMethod, allowedMethods);

            if (string.IsNullOrEmpty(method))
            {
                return BadRequest(new
                {
                    message = "The selected authentication method is not allowed."
                });
            }

            string challengeId =
                Guid.NewGuid().ToString("N");

            var challenge = new PendingLoginChallenge
            {
                LoginData = loginData,
                Username = username,
                Method = method,
                CreatedUtc = DateTimeOffset.UtcNow
            };

            if (method == "Email")
            {
                if (string.IsNullOrWhiteSpace(loginData.Email))
                {
                    return StatusCode(403, new
                    {
                        message =
                            "No email address is configured for this account."
                    });
                }

                _cache.Set(
                    ChallengeCachePrefix + challengeId,
                    challenge,
                    ChallengeLifetime);

                try
                {
                    _logger.LogInformation(
    "OTP email requested for challenge {ChallengeId}. EmailConfigured: {EmailConfigured}",
    challengeId,
    !string.IsNullOrWhiteSpace(loginData.Email));
                    await _emailOtpService.SendCodeAsync(
                        challengeId,
                        loginData.Email,
                        cancellationToken);
                }
                catch
                {
                    _cache.Remove(ChallengeCachePrefix + challengeId);
                    throw;
                }

                return Ok(new
                {
                    requiresTwoFactor = true,
                    requiresEnrollment = false,
                    challengeId,
                    method = "Email",
                    message = "A verification code has been sent to your registered email address.",
                    expiresInSeconds = (int)ChallengeLifetime.TotalSeconds
                });
            }

            if (method == "Authenticator")
            {
                  _logger.LogInformation(
        "Authenticator login started. TraceId: {TraceId}",
        HttpContext.TraceIdentifier);
                string? secret =
                    await _userTwoFactorRepository.GetEnabledSecretAsync(
                        loginData.UserId, cancellationToken);

    _logger.LogInformation(
        "Authenticator secret retrieval completed. SecretAvailable: {Available}",
        !string.IsNullOrWhiteSpace(secret));

                if (!string.IsNullOrWhiteSpace(secret))
                {
                    // Existing authenticator enrollment.
                    challenge.AuthenticatorEnrolled = true;

                    _cache.Set(
                        ChallengeCachePrefix + challengeId,
                        challenge,
                        ChallengeLifetime);

                    return Ok(new
                    {
                        requiresTwoFactor = true,
                        requiresEnrollment = false,
                        challengeId,
                        method = "Authenticator",
                        message = "Enter the current code from your authenticator app.",
                        expiresInSeconds = (int)ChallengeLifetime.TotalSeconds
                    });
                }

                // First-time enrollment: keep the secret only in the
                // short-lived server-side pending challenge until verified.
                string newSecret =
                    _authenticatorOtpService.GenerateSecret();

                string provisioningUri =
                    _authenticatorOtpService.GenerateProvisioningUri(
                        _twoFactorSettings.Issuer,
                        loginData.UserId,
                        newSecret);

                challenge.PendingAuthenticatorSecret = newSecret;
                challenge.AuthenticatorEnrolled = false;

                _cache.Set(
                    ChallengeCachePrefix + challengeId,
                    challenge,
                    ChallengeLifetime);

                // React should render a QR code from provisioningUri.
                // Do not issue an authenticated cookie at this stage.
                return Ok(new
                {
                    requiresTwoFactor = true,
                    requiresEnrollment = true,
                    challengeId,
                    method = "Authenticator",
                    provisioningUri,
                    manualEntryKey = newSecret,
                    message = "Scan the QR code and enter the six-digit code to complete enrollment.",
                    expiresInSeconds = (int)ChallengeLifetime.TotalSeconds
                });
            }

            _cache.Remove(ChallengeCachePrefix + challengeId);

            return BadRequest(new
            {
                message = "Unsupported authentication method."
            });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Database error during login.");

            return StatusCode(500, new
            {
                message = "A database error occurred."
            });
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
             var traceId = HttpContext.TraceIdentifier;

    _logger.LogError(
        ex,
        "Unexpected login exception. TraceId: {TraceId}, Username: {Username}",
        traceId,
        username);

    return StatusCode(StatusCodes.Status500InternalServerError, new
    {
        message = "An unexpected error occurred during login.",
        traceId
    });
            // _logger.LogError(ex, "Unexpected error during login.");

            // return StatusCode(500, new
            // {
            //     message = "An unexpected error occurred."
            // });
        }
    }

    // POST /api/auth/verify-two-factor
    // Email OTP verification, authenticator verification and
    // first-time authenticator enrollment all use this endpoint.
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("verify-two-factor")]
    public async Task<IActionResult> VerifyTwoFactor(
        [FromBody] VerifyTwoFactorRequest? request,
        CancellationToken cancellationToken)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.ChallengeId) ||
            string.IsNullOrWhiteSpace(request.Code))
        {
            return BadRequest(new
            {
                message = "Challenge ID and verification code are required."
            });
        }

        if (request.ChallengeId.Length != 32 ||
            request.Code.Length != 6 ||
            request.Code.Any(c => c < '0' || c > '9'))
        {
            return BadRequest(new
            {
                message = "Invalid verification request."
            });
        }

        string cacheKey = ChallengeCachePrefix + request.ChallengeId;

        if (!_cache.TryGetValue(
                cacheKey, out PendingLoginChallenge? challenge) ||
            challenge == null)
        {
            return Unauthorized(new
            {
                message = "The verification challenge has expired. Please sign in again."
            });
        }

        try
        {
            bool verified;

            if (challenge.Method == "Email")
            {
                verified = _emailOtpService.VerifyCode(
                    request.ChallengeId, request.Code);
            }
            else if (challenge.Method == "Authenticator")
            {
                string? secret;

                if (!challenge.AuthenticatorEnrolled)
                {
                    // First-time enrollment uses the pending secret.
                    secret = challenge.PendingAuthenticatorSecret;
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(challenge.LoginData.UserId))
                    {
                        _logger.LogWarning(
                            "Cannot retrieve authenticator secret because user ID is missing.");

                        return Unauthorized(new
                        {
                            message = "Unable to verify authentication. Please sign in again."
                        });
                    }
                    secret =
                        await _userTwoFactorRepository.GetEnabledSecretAsync(
                            challenge.LoginData.UserId,
                            cancellationToken);
                }

                verified =
                    !string.IsNullOrWhiteSpace(secret) &&
                    _authenticatorOtpService.VerifyCode(
                        secret, request.Code);

                if (verified && !challenge.AuthenticatorEnrolled)
                {
                    if (string.IsNullOrWhiteSpace(challenge.LoginData.UserId))
                    {
                        _logger.LogWarning(
                            "Cannot save authenticator secret because user ID is missing.");

                        return Unauthorized(new
                        {
                            message = "Unable to complete authentication. Please sign in again."
                        });
                    }
                    // Persist the secret only after the user proves
                    // possession by entering a valid authenticator code.
                    await _userTwoFactorRepository.SaveEnabledSecretAsync(
                        challenge.LoginData.UserId,
                        secret!,
                        cancellationToken);
                }
            }
            else
            {
                return Unauthorized(new
                {
                    message = "Invalid verification challenge."
                });
            }

            if (!verified)
            {
                return Unauthorized(new
                {
                    message = "Invalid or expired verification code."
                });
            }

            // Remove before signing in so the same challenge cannot
            // be replayed to create another authenticated session.
            _cache.Remove(cacheKey);

            return await CompleteLoginAsync(
                challenge.LoginData,
                challenge.Username,
                cancellationToken);
        }
        catch (SqlException ex)
        {
            _logger.LogError(
                ex, "Database error during two-factor verification.");

            return StatusCode(500, new
            {
                message = "A database error occurred."
            });
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
        var traceId = HttpContext.TraceIdentifier;

    _logger.LogError(
        ex,
        "Unexpected two-factor verification exception. TraceId: {TraceId}",
        traceId);

    return StatusCode(StatusCodes.Status500InternalServerError, new
    {
        message = "Unable to verify authentication.",
        traceId
    });
        }
    }

    // Called only after password-only login when 2FA is disabled,
    // or after successful verification when 2FA is enabled.
    private async Task<IActionResult> CompleteLoginAsync(
        LoginData loginData,
        string username,
        CancellationToken cancellationToken)
    {
        await _loginAttemptRepository.UpdateAttemptAsync(
            username, "Successful", cancellationToken);

        // var claims = new List<Claim>
        // {
        //     new(ClaimTypes.NameIdentifier, loginData.UserId),
        //     new(ClaimTypes.Name, loginData.UserId),
        //     new(ClaimTypes.Role, loginData.RoleName!),
        //     new("RoleId", loginData.RoleId!.Value.ToString())
        // };

         if (string.IsNullOrWhiteSpace(loginData.UserId))
            {
                throw new InvalidOperationException(
                    "Cannot create authentication claims without a valid user ID.");
        }
var claims = new List<Claim>
{
   
    new(ClaimTypes.NameIdentifier, loginData.UserId),
    new(ClaimTypes.Name, loginData.UserId),
    new(ClaimTypes.Role, loginData.RoleName!),
    new("RoleId", loginData.RoleId!.Value.ToString()),

    // Used by the API to enforce absolute session timeout.
    new(
        "SessionStartedUtc",
        DateTimeOffset.UtcNow.ToString(
            "O",
            System.Globalization.CultureInfo.InvariantCulture))
};

        if (loginData.BankId.HasValue)
        {
            claims.Add(new Claim(
                "BankId", loginData.BankId.Value.ToString()));
        }

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme);

        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = true
               //, ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(30)
            });

        _logger.LogInformation(
            "Login completed for user {Username}.", username);

        return Ok(new
        {
            message = "Login successful.",
            authenticated = true,
            user = new
            {
                userId = loginData.UserId,
                roleId = loginData.RoleId,
                roleName = loginData.RoleName,
                bankId = loginData.BankId
            },
            services = loginData.Services,
            configuration = loginData.Configuration
        });
    }

    // GET /api/auth/me
    [Authorize]
    [HttpGet("me")]
    public IActionResult GetCurrentUser()
    {
        return Ok(new
        {
            userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
            roleId = User.FindFirst("RoleId")?.Value,
            roleName = User.FindFirst(ClaimTypes.Role)?.Value,
            bankId = User.FindFirst("BankId")?.Value
        });
    }

    // POST /api/auth/logout
    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(
            CookieAuthenticationDefaults.AuthenticationScheme);

        return Ok(new { message = "Logged out successfully." });
    }

    private List<string> GetAllowedMethods()
    {
        return (_twoFactorSettings.AllowedMethods ?? new List<string>())
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Select(m => m.Trim())
            .Where(m =>
                m.Equals("Email", StringComparison.OrdinalIgnoreCase) ||
                m.Equals("Authenticator", StringComparison.OrdinalIgnoreCase))
            .Select(m => m.Equals(
                "Email", StringComparison.OrdinalIgnoreCase)
                    ? "Email"
                    : "Authenticator")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private string ResolveMethod(
        string? requestedMethod,
        List<string> allowedMethods)
    {
        string? selected;

        if (_twoFactorSettings.AllowMethodSelection)
        {
            selected = string.IsNullOrWhiteSpace(requestedMethod)
                ? _twoFactorSettings.DefaultMethod
                : requestedMethod.Trim();
        }
        else
        {
            selected = _twoFactorSettings.DefaultMethod;
        }

        return allowedMethods.FirstOrDefault(
            m => m.Equals(
                selected, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
    }

    private UnauthorizedObjectResult InvalidCredentials()
    {
        return Unauthorized(new
        {
            message = "Invalid username or password."
        });
    }

    private sealed class PendingLoginChallenge
    {
        public required LoginData LoginData { get; init; }
        public required string Username { get; init; }
        public required string Method { get; init; }
        public DateTimeOffset CreatedUtc { get; init; }
        public bool AuthenticatorEnrolled { get; set; }
        public string? PendingAuthenticatorSecret { get; set; }
    }
}

// Request DTOs can instead be placed in your existing DTO files.
public sealed class VerifyTwoFactorRequest
{
    public string ChallengeId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}
