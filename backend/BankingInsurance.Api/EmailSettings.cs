
namespace BankingInsurance.Api;

public sealed class EmailSettings
{
    public string EmailSubject { get; set; } = "Password Reset";
    public string Initials { get; set; } = "Dear Sir/Madam,\n\n";
    public int SMTP_Port { get; set; } = 587;
    public string ServerIPAdress { get; set; } = "";
    public string SenderMailID { get; set; } = "";
    public string SenderMailPassword { get; set; } = "";
    public string IV { get; set; } = "";
    public string Key { get; set; } = "";
    public bool IsCertificate { get; set; }
    public bool EnableSsl { get; set; } = true;
}
