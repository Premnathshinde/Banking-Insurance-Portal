
namespace BankingInsurance.Api;

public sealed class AuthenticationSettings
{
    public bool TwoFactorEnabled { get; set; }

    public bool ShowAuthenticationMethodDropdown { get; set; }

    public string DefaultAuthenticationMethod { get; set; } = "Email";

    public string[] AllowedAuthenticationMethods { get; set; }
        = ["Email", "GoogleAuthenticator"];

    public int OtpExpiryMinutes { get; set; } = 5;

    public int OtpLength { get; set; } = 6;

    public int MaximumOtpAttempts { get; set; } = 3;
}
