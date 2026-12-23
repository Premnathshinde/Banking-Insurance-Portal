
using System.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;

namespace BankingInsurance.Api;

public sealed class UserTwoFactorRepository
{
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _protector;
    private readonly ILogger<UserTwoFactorRepository> _logger;

    public UserTwoFactorRepository(
        IConfiguration configuration,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<UserTwoFactorRepository> logger)
    {
         _logger = logger;

        _configuration = configuration;

        _protector = dataProtectionProvider.CreateProtector(
            "BankingInsurance.UserTwoFactor.AuthenticatorSecret.v1");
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

    /// <summary>
    /// Returns the decrypted secret only for a verified enrollment.
    /// </summary>
    public async Task<string?> GetEnabledSecretAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            SELECT AuthenticatorSecretProtected
            FROM dbo.UserTwoFactor
            WHERE UserId = @UserId
              AND IsAuthenticatorEnabled = 1
              AND AuthenticatorSecretProtected IS NOT NULL;";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@UserId", SqlDbType.VarChar, 50).Value = userId;

        var result = await command.ExecuteScalarAsync(cancellationToken);

        if (result is null || result == DBNull.Value)
            return null;

        string protectedSecret = Convert.ToString(result)!;

        // If unprotecting fails, let the caller fail closed.
       // return _protector.Unprotect(protectedSecret);
       try
{
    return _protector.Unprotect(protectedSecret);
}
catch (CryptographicException ex)
{
    _logger.LogError(
        ex,
        "Unable to decrypt authenticator secret for user {UserId}.",
        userId);

    throw new InvalidOperationException(
        "Authenticator enrollment requires recovery. Please contact your administrator.",
        ex);
}
    }

    /// <summary>
    /// Saves the secret only after the caller has verified
    /// the first authenticator code successfully.
    /// </summary>
    public async Task SaveEnabledSecretAsync(
        string userId,
        string base32Secret,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User ID is required.", nameof(userId));

        if (string.IsNullOrWhiteSpace(base32Secret))
            throw new ArgumentException(
                "Authenticator secret is required.",
                nameof(base32Secret));

        string protectedSecret = _protector.Protect(base32Secret);

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            UPDATE dbo.UserTwoFactor
            SET AuthenticatorSecretProtected = @Secret,
                IsAuthenticatorEnabled = 1,
                ModifiedOn = SYSUTCDATETIME()
            WHERE UserId = @UserId;

            IF @@ROWCOUNT = 0
            BEGIN
                INSERT INTO dbo.UserTwoFactor
                    (UserId, AuthenticatorSecretProtected,
                     IsAuthenticatorEnabled)
                VALUES
                    (@UserId, @Secret, 1);
            END;";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@UserId", SqlDbType.VarChar, 50).Value = userId;

        command.Parameters.Add(
            "@Secret", SqlDbType.NVarChar, 2000).Value =
            protectedSecret;

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task DisableAuthenticatorAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            UPDATE dbo.UserTwoFactor
            SET AuthenticatorSecretProtected = NULL,
                IsAuthenticatorEnabled = 0,
                ModifiedOn = SYSUTCDATETIME()
            WHERE UserId = @UserId;";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@UserId", SqlDbType.VarChar, 50).Value = userId;

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
