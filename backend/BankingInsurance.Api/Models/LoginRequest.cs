
namespace BankingInsurance.Api.Models;

public sealed class LoginRequest
{
    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    // Optional: used when 2FA is enabled.
    public string? TwoFactorMethod { get; set; }
}
