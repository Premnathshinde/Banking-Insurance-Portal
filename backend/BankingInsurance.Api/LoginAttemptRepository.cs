
using System.Data;
using Microsoft.Data.SqlClient;

namespace BankingInsurance.Api;

public sealed class LoginAttemptRepository
{
    private readonly IConfiguration _configuration;

    public LoginAttemptRepository(IConfiguration configuration)
    {
        _configuration = configuration;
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

    public async Task<int?> GetFailedAttemptCountAsync(
        string username,
        CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            SELECT IsAttemptFailed
            FROM dbo.Users
            WHERE Userid = @Username
              AND IsRemoved = 0;";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@Username", SqlDbType.VarChar, 20).Value =
            username;

        var result = await command.ExecuteScalarAsync(cancellationToken);

        if (result is null || result == DBNull.Value)
        {
            return null;
        }

        return Convert.ToInt32(result);
    }

    public async Task UpdateAttemptAsync(
        string username,
        string attemptAction,
        CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            "dbo.Proc_updateAttemptFailed", connection)
        {
            CommandType = CommandType.StoredProcedure,
            CommandTimeout = 15
        };

        command.Parameters.Add(
            "@Username", SqlDbType.VarChar, 20).Value = username;

        command.Parameters.Add(
            "@AttemptAction", SqlDbType.VarChar, 20).Value = attemptAction;

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
