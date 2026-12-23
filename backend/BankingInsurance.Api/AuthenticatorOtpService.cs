
using System;
using System.Security.Cryptography;
using OtpNet;

namespace BankingInsurance.Api;

public sealed class AuthenticatorOtpService
{
    /// <summary>
    /// Generate a random secret for a user's authenticator enrollment.
    /// Persist this secret securely for the user.
    /// </summary>
    public string GenerateSecret()
    {
        byte[] secret = KeyGeneration.GenerateRandomKey(20);

        return Base32Encoding.ToString(secret);
    }

    /// <summary>
    /// Generate the provisioning URI used to create an authenticator QR code.
    /// The frontend can render this URI as a QR code.
    /// </summary>
    public string GenerateProvisioningUri(
        string issuer,
        string accountName,
        string base32Secret)
    {
        if (string.IsNullOrWhiteSpace(issuer))
            throw new ArgumentException("Issuer is required.", nameof(issuer));

        if (string.IsNullOrWhiteSpace(accountName))
            throw new ArgumentException(
                "Account name is required.", nameof(accountName));

        // Validate that the secret is valid Base32.
        byte[] secretBytes = Base32Encoding.ToBytes(base32Secret);

        if (secretBytes.Length < 16)
            throw new ArgumentException(
                "The authenticator secret is too short.",
                nameof(base32Secret));

        string encodedIssuer = Uri.EscapeDataString(issuer);
        string encodedAccount = Uri.EscapeDataString(accountName);

        return
            $"otpauth://totp/{encodedIssuer}:{encodedAccount}" +
            $"?secret={Uri.EscapeDataString(base32Secret)}" +
            $"&issuer={encodedIssuer}" +
            "&algorithm=SHA1&digits=6&period=30";
    }

    /// <summary>
    /// Validate a six-digit Google Authenticator or Microsoft Authenticator code.
    /// </summary>
    public bool VerifyCode(
        string base32Secret,
        string submittedCode)
    {
        if (string.IsNullOrWhiteSpace(base32Secret)
            || string.IsNullOrWhiteSpace(submittedCode)
            || submittedCode.Length != 6)
        {
            return false;
        }

        foreach (char character in submittedCode)
        {
            if (character < '0' || character > '9')
                return false;
        }

        try
        {
            byte[] secretBytes = Base32Encoding.ToBytes(base32Secret);

            var totp = new Totp(
                secretBytes,
                step: 30,
                mode: OtpHashMode.Sha1,
                totpSize: 6);

            // Allow a small clock difference between the server and phone.
            return totp.VerifyTotp(
                submittedCode,
                out _,
                new VerificationWindow(previous: 1, future: 1));
        }
        catch (FormatException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
