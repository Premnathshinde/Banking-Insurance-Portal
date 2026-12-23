
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using BankingInsurance.Api.Infrastructure;
using Microsoft.Extensions.Caching.Memory;

namespace BankingInsurance.Api;

public sealed class EmailOtpService
{
    private readonly IConfiguration _configuration;
    private readonly IMemoryCache _cache;
    private readonly ILogger<EmailOtpService> _logger;

    public EmailOtpService(
        IConfiguration configuration,
        IMemoryCache cache,
        ILogger<EmailOtpService> logger)
    {
        _configuration = configuration;
        _cache = cache;
        _logger = logger;
    }

    public async Task SendCodeAsync(
        string challengeId,
        string email,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new InvalidOperationException(
                "No email address is registered for this user.");

        string code = RandomNumberGenerator
            .GetInt32(0, 1_000_000)
            .ToString("D6");

        string cacheKey = $"2fa-email:{challengeId}";

        int expiryMinutes = _configuration.GetValue<int>(
            "TwoFactor:OtpExpiryMinutes", 5);

        if (expiryMinutes < 1 || expiryMinutes > 10)
            expiryMinutes = 5;

        // Store only a hash of the OTP, not the plaintext code.
        byte[] codeHash = SHA256.HashData(
            Encoding.UTF8.GetBytes($"{challengeId}:{code}"));

        _cache.Set(
            cacheKey,
            codeHash,
            TimeSpan.FromMinutes(expiryMinutes));

        try
        {
            string sender = Required("EmailSettings:SenderMailId");
            string host = Required("EmailSettings:ServerIPAddress");
            string encryptedPassword =
                Required("EmailSettings:SenderMailPassword");
            string iv = Required("EmailSettings:IV");
            string key = Required("EmailSettings:Key");
            int smtpPort= Convert.ToInt32(Required("EmailSettings:SmtpPort"));
        bool isCertificate =
                 _configuration.GetValue<bool>(
        "EmailSettings:IsCertificate");
if (!isCertificate)
{
    throw new InvalidOperationException(
        "SMTP password encryption is not enabled.");
}
_logger.LogInformation(
    "AES configuration validation: KeyBytes={KeyBytes}, IVBytes={IVBytes}",
    Encoding.UTF8.GetByteCount(key),
    Encoding.UTF8.GetByteCount(iv));
            string password = AesConfigurationCrypto.Decrypt(
                encryptedPassword, iv, key);

            int port = _configuration.GetValue<int>(
                "EmailSettings:SmtpPort", smtpPort);

            string subject =
                _configuration["EmailSettings:EmailSubject"]
                ?? "Your verification code";

            string initials =
                (_configuration["EmailSettings:Initials"]
                ?? "Dear Sir/Madam,\n\n").Replace("@n", "\n");

            string bankName =
                _configuration["EmailSettings:BankName"] ?? "";

            using var message = new MailMessage
            {
                From = new MailAddress(sender),
                Subject = subject,
                Body = initials
                    + $"Your verification code is {code}.\n\n"
                    + $"It expires in {expiryMinutes} minutes. "
                    + "Do not share this code with anyone.\n\n"
                    + $"Regards,\n{bankName}",
                IsBodyHtml = false
            };

            message.To.Add(new MailAddress(email.Trim()));

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = true,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(sender, password)
            };

            cancellationToken.ThrowIfCancellationRequested();

            // SmtpClient does not accept a CancellationToken here.
            await client.SendMailAsync(message);

            _logger.LogInformation(
                "2FA email sent for challenge {ChallengeId}.",
                challengeId);
                _logger.LogInformation(
    "SMTP submission completed. ChallengeId={ChallengeId}, " +
    "SmtpHost={SmtpHost}, SmtpPort={SmtpPort}, " +
    "RecipientDomain={RecipientDomain}",
    challengeId,
    host,
    port,
    email.Trim().Split('@').LastOrDefault());
        }
        catch (Exception ex)
        {
              _cache.Remove(cacheKey);

            _logger.LogError(
                    ex,
                    "Failed to submit OTP email for challenge {ChallengeId}.",
                    challengeId);

                throw; // Let AuthController handle the failure.
        }
    }

    public bool VerifyCode(string challengeId, string submittedCode)
    {
        if (string.IsNullOrWhiteSpace(submittedCode)
            || submittedCode.Length != 6
            || submittedCode.Any(c => c < '0' || c > '9'))
        {
            return false;
        }

        string cacheKey = $"2fa-email:{challengeId}";

        if (!_cache.TryGetValue(cacheKey, out byte[]? expectedHash)
            || expectedHash is null)
        {
            return false;
        }

        byte[] submittedHash = SHA256.HashData(
            Encoding.UTF8.GetBytes($"{challengeId}:{submittedCode}"));

        bool valid = CryptographicOperations.FixedTimeEquals(
            expectedHash, submittedHash);

        // A valid OTP must be usable only once.
        if (valid)
            _cache.Remove(cacheKey);

        return valid;
    }

    private string Required(string key)
    {
        string? value = _configuration[key];

        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException(
                $"Required configuration '{key}' is missing.");

        return value;
    }
}
