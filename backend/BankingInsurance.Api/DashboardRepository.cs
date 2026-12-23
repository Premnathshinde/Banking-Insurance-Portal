
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json.Serialization;

namespace BankingInsurance.Api;

public sealed class DashboardRepository
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<DashboardRepository> _logger;
    private readonly IDistributedCache _cache;

    private static readonly TimeSpan CacheDuration =
        TimeSpan.FromSeconds(60);

    public DashboardRepository(
        IConfiguration configuration,
        ILogger<DashboardRepository> logger,
        IDistributedCache cache)
    {
        _configuration = configuration;
        _logger = logger;
        _cache = cache;
    }

    public async Task<DashboardSummaryResponse> GetSummaryAsync(
        string cacheScope,
        CancellationToken cancellationToken = default)
    {
        // Cache is scoped to the authenticated user's identity.
        string cacheKey = CreateCacheKey(cacheScope);

        // STEP 1: Check Redis.
        try
        {
            string? cachedData = await _cache.GetStringAsync(
                cacheKey, cancellationToken);

            if (!string.IsNullOrWhiteSpace(cachedData))
            {
                var cachedResponse =
                    JsonSerializer.Deserialize<DashboardSummaryResponse>(
                        cachedData);

                if (cachedResponse != null)
                { cachedResponse.CacheHit = true;
                    _logger.LogInformation(
                        "Dashboard summary returned from Redis.");

                    return cachedResponse;
                }
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Redis failure must not stop the dashboard.
            _logger.LogWarning(
                ex,
                "Redis read failed. Falling back to SQL Server.");
        }

        // STEP 2: Redis MISS - execute SQL stored procedure.
        DashboardSummaryResponse response;

        try
        {
            await using var connection = CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(
                "dbo.usp_Dashboard_GetSummary",
                connection)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            };

            long totalCustomers = 0;
            long activeCustomers = 0;
            long inactiveCustomers = 0;
            long customersCreatedToday = 0;

            var registrations =
                new List<CustomerRegistrationPoint>();

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            // Result set 1: customer summary KPIs.
// Result set 1: Customer summary KPIs.
if (await reader.ReadAsync(cancellationToken))
{
    activeCustomers = Convert.ToInt64(
        reader["ActiveCustomers"]);

    inactiveCustomers = Convert.ToInt64(
        reader["InactiveCustomers"]);

    customersCreatedToday = Convert.ToInt64(
        reader["CustomersCreatedToday"]);

    // Assumption: Active and inactive records cover all customers.
    totalCustomers = activeCustomers + inactiveCustomers;
}

// Result set 2: Daily customer registrations.
if (await reader.NextResultAsync(cancellationToken))
{
    int dateOrdinal = reader.GetOrdinal("Date");
    int countOrdinal = reader.GetOrdinal("Count");

    while (await reader.ReadAsync(cancellationToken))
    {
        registrations.Add(
            new CustomerRegistrationPoint
            {
                RegistrationDate = Convert.ToDateTime(
                    reader.GetValue(dateOrdinal))
                    .ToString("yyyy-MM-dd"),

                CustomerCount = Convert.ToInt64(
                    reader.GetValue(countOrdinal))
            });
    }
}

            response = new DashboardSummaryResponse
            {
                TotalCustomers = totalCustomers,
                ActiveCustomers = activeCustomers,
                InactiveCustomers = inactiveCustomers,
                CustomersCreatedToday = customersCreatedToday,
                CustomerRegistrations = registrations,
                CacheHit = false
            };
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
        
            _logger.LogError(
                ex,
                "Unable to execute dashboard summary stored procedure.");

            throw;
        }

        // STEP 3: Save SQL response in Redis.
        try
        {
            string serializedData =
                JsonSerializer.Serialize(response);

            await _cache.SetStringAsync(
                cacheKey,
                serializedData,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = CacheDuration
                },
                cancellationToken);

            _logger.LogInformation(
                "Dashboard summary saved in Redis.");
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Return SQL data even if Redis write fails.
            _logger.LogWarning(
                ex,
                "Redis write failed. Returning SQL response.");
        }

        return response;
    }

    public async Task<bool> CheckDatabaseHealthAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = CreateConnection();

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(
                "SELECT 1", connection)
            {
                CommandTimeout = 5
            };

            var result =
                await command.ExecuteScalarAsync(cancellationToken);

            return Convert.ToInt32(result) == 1;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Database health check failed.");

            return false;
        }
    }

    public async Task<bool> CheckRedisHealthAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            string key = $"health-check:{Guid.NewGuid():N}";

            await _cache.SetStringAsync(
                key,
                "Redis Connected",
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow =
                        TimeSpan.FromSeconds(10)
                },
                cancellationToken);

            string? value = await _cache.GetStringAsync(
                key, cancellationToken);

            await _cache.RemoveAsync(key, cancellationToken);

            return value == "Redis Connected";
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Redis health check failed.");

            return false;
        }
    }

    public async Task RemoveSummaryCacheAsync(
        string cacheScope,
        CancellationToken cancellationToken = default)
    {
        string cacheKey = CreateCacheKey(cacheScope);

        await _cache.RemoveAsync(cacheKey, cancellationToken);
    }

    private static string CreateCacheKey(string cacheScope)
    {
        if (string.IsNullOrWhiteSpace(cacheScope))
        {
            throw new ArgumentException(
                "Cache scope is required.",
                nameof(cacheScope));
        }

        byte[] hash = SHA256.HashData(
            Encoding.UTF8.GetBytes(cacheScope));

        return $"dashboard:summary:v1:{Convert.ToHexString(hash)}";
    }

    private SqlConnection CreateConnection()
    {
        var connectionString =
            _configuration.GetConnectionString("BankInsuranceDb");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'BankInsuranceDb' is missing.");
        }

        return new SqlConnection(connectionString);
    }
}



public sealed class DashboardSummaryResponse
{
    public long TotalCustomers { get; set; }

    public long ActiveCustomers { get; set; }

    public long InactiveCustomers { get; set; }

    public long CustomersCreatedToday { get; set; }

    public List<CustomerRegistrationPoint> CustomerRegistrations
        { get; set; } = new();

    // Indicates whether the response came from Redis.
    [JsonIgnore]
    public bool CacheHit { get; set; } = false;
}


public sealed class CustomerRegistrationPoint
{
    public string RegistrationDate { get; set; } = string.Empty;
    public long CustomerCount { get; set; }
}
