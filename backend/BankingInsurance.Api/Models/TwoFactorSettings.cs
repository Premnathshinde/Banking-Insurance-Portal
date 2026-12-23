
namespace BankingInsurance.Api.Models;

public sealed class TwoFactorSettings
{
    public bool Enabled { get; set; } = false;

    public bool AllowMethodSelection { get; set; } = true;

    public List<string> AllowedMethods { get; set; } =
        new() { "Email", "Authenticator" };

    public string DefaultMethod { get; set; } = "Email";

    public int OtpExpiryMinutes { get; set; } = 5;

    public string Issuer { get; set; } =
        "Banking & Insurance Portal";
}
