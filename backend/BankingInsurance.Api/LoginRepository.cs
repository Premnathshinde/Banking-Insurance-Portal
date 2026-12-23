
using Microsoft.Data.SqlClient;
using System.Data;
using System;
using System.Linq;
using Microsoft.Extensions.Logging;

namespace BankingInsurance.Api;

public sealed class LoginRepository
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<LoginRepository> _logger;

    public LoginRepository(IConfiguration configuration,ILogger<LoginRepository> logger)
    {
        _configuration = configuration;
            _logger = logger;
    }

    public async Task<LoginData?> GetLoginDataAsync(
        string username,
        CancellationToken cancellationToken)
    {
        string? connectionString =
            _configuration.GetConnectionString("BankInsuranceDb");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "BankInsuranceDb connection string is missing.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command =
            new SqlCommand("dbo.Proc_UserLogin", connection)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            };

        command.Parameters.Add("@username", SqlDbType.VarChar, 50)
            .Value = username;

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        var result = new LoginData();

        // Result set 0: user_accounts
        if (await reader.ReadAsync(cancellationToken))
        {
            result.AccountFound = true;

            result.Salt = GetString(reader, "Salt");
            result.Salt1 = GetString(reader, "Salt1");
            result.Salt2 = GetString(reader, "Salt2");
            result.Salt3 = GetString(reader, "Salt3");
            result.Salt4 = GetString(reader, "Salt4");

            result.Password1 = GetString(reader, "Password1");
            result.Password2 = GetString(reader, "Password2");
            result.Password3 = GetString(reader, "Password3");
            result.Password4 = GetString(reader, "Password4");

            result.BankId = GetNullableInt(reader, "BankID");
            result.ApplicationType = GetString(reader, "ApplicationType");
            result.Passcount = GetNullableInt(reader, "Passcount");
        }

        // Result set 1: users, roles, expiry and reset information
        if (await reader.NextResultAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                result.UserFound = true;

                result.UserId = GetString(reader, "userid");
                result.Password = GetString(reader, "password");
                result.RoleName = GetString(reader, "RoleName");
                result.RoleId = GetNullableInt(reader, "rollid");
                result.ApplicationType ??=
                    GetString(reader, "ApplicationType");

                result.IsAttemptFailed =
                    GetInt(reader, "IsAttemptFailed");

                result.DaysToExpire =
                    GetNullableInt(reader, "DaysToExpire");

                result.IsResetRequested =
                    GetNullableInt(reader, "IsResetRequested");

                result.DaysToPasswordExpire =
                    GetNullableInt(reader, "DaysToPasswordExpire");

                result.Email = GetString(reader, "Email");
                result.BranchCode = GetString(reader, "BranchCode");
                result.AggregatorCode = GetString(reader, "AggregatorCode");
                result.ReportType = GetString(reader, "ReportType");
            }
        }

        // Result set 2: available UI services
        if (await reader.NextResultAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                result.Services.Add(new UiService
                {
                    UiServiceId = GetNullableInt(reader, "UIServiceID"),
                    BankId = GetInt(reader, "BankID"),
                    BankName = GetString(reader, "BankName"),
                    ServiceAddress = GetString(reader, "ServiceAddress")
                });
            }
        }

        // Result set 3: configuration data
        // if (await reader.NextResultAsync(cancellationToken))
        // {
        //     while (await reader.ReadAsync(cancellationToken))
        //     {
        //         result.Configuration.Add(new ConfigurationItem
        //         {
        //             DataColumn = GetString(reader, "DataColumn"),
        //             DataValue = GetString(reader, "DataValue")
        //         });
        //     }
        // }

        // Result set 3: configuration data
        if (await reader.NextResultAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var configurationItem = new ConfigurationItem
                {
                    DataColumn = GetString(reader, "DataColumn"),
                    DataValue = GetString(reader, "DataValue")
                };

                result.Configuration.Add(configurationItem);
            }
        }

        // Read InvalidAttempt from the database configuration.
        var invalidAttemptItem = result.Configuration
            .FirstOrDefault(item =>
                string.Equals(
                    item.DataColumn?.Trim(),
                    "InvalidAttempt",
                    StringComparison.OrdinalIgnoreCase));

        if (invalidAttemptItem == null ||
            !int.TryParse(
                invalidAttemptItem.DataValue,
                out int attemptLimit) ||
            attemptLimit <= 0)
        {
            result.InvalidAttemptLimit = null;

            _logger.LogWarning(
                "InvalidAttempt configuration is missing or invalid.");
        }
        else
        {
            result.InvalidAttemptLimit = attemptLimit;

            _logger.LogInformation(
                "InvalidAttempt configuration loaded successfully.");
        }

        return result.UserFound || result.AccountFound
            ? result
            : null;
    }

    private static string? GetString(
        SqlDataReader reader,
        string column)
    {
        int index = reader.GetOrdinal(column);

        return reader.IsDBNull(index)
            ? null
            : Convert.ToString(reader.GetValue(index));
    }

    private static int GetInt(
        SqlDataReader reader,
        string column)
    {
        int index = reader.GetOrdinal(column);

        return reader.IsDBNull(index)
            ? 0
            : Convert.ToInt32(reader.GetValue(index));
    }

    private static int? GetNullableInt(
        SqlDataReader reader,
        string column)
    {
        int index = reader.GetOrdinal(column);

        return reader.IsDBNull(index)
            ? null
            : Convert.ToInt32(reader.GetValue(index));
    }
}

public sealed class LoginData
{
    public bool AccountFound { get; set; }
    public bool UserFound { get; set; }

    public string? UserId { get; set; }
    public string? Password { get; set; }

    public string? Salt { get; set; }
    public string? Salt1 { get; set; }
    public string? Salt2 { get; set; }
    public string? Salt3 { get; set; }
    public string? Salt4 { get; set; }

    public string? Password1 { get; set; }
    public string? Password2 { get; set; }
    public string? Password3 { get; set; }
    public string? Password4 { get; set; }

    public string? RoleName { get; set; }
    public int? RoleId { get; set; }
    public int? BankId { get; set; }
    public int? Passcount { get; set; }

    public string? ApplicationType { get; set; }
    public int IsAttemptFailed { get; set; }

    public int? DaysToExpire { get; set; }
    public int? DaysToPasswordExpire { get; set; }
    public int? IsResetRequested { get; set; }

    public string? Email { get; set; }
    public string? BranchCode { get; set; }
    public string? AggregatorCode { get; set; }
    public string? ReportType { get; set; }

    public List<UiService> Services { get; } = new();
    public List<ConfigurationItem> Configuration { get; } = new();
    public int? InvalidAttemptLimit { get; set; }
}

public sealed class UiService
{
    public int? UiServiceId { get; set; }
    public int BankId { get; set; }
    public string? BankName { get; set; }
    public string? ServiceAddress { get; set; }
}

public sealed class ConfigurationItem
{
    public string? DataColumn { get; set; }
    public string? DataValue { get; set; }
}
