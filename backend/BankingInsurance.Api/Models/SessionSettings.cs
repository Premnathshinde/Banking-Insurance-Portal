namespace BankingInsurance.Api.Models;

public sealed class SessionSettings
{
    public int IdleTimeoutMinutes { get; set; } = 15;

    public int AbsoluteTimeoutMinutes { get; set; } = 30;

    public string CookieName { get; set; } = "BankInsurance.Auth";

    public bool RequireHttps { get; set; } = true;
}