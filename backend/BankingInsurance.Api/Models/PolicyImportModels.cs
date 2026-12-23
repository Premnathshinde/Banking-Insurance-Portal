
namespace BankingInsurance.Api.Models;

public sealed class PolicyImportResult
{
    public long BatchId { get; set; }
    public string BatchReference { get; set; } = "";
    public string Status { get; set; } = "";
    public int DocumentsReceived { get; set; }
}

public sealed class PolicyValidationResult
{
    public bool IsValid => Errors.Count == 0;
    public List<string> Errors { get; set; } = new();
}

public sealed class PolicyReviewRequest
{
    public string? PolicyNumber { get; set; }
    public string? CustomerCode { get; set; }
    public string? CustomerName { get; set; }
    public string? InsuranceCompany { get; set; }
    public string? PolicyType { get; set; }
    public DateTime? PolicyStartDate { get; set; }
    public DateTime? PolicyEndDate { get; set; }
    public decimal? PremiumAmount { get; set; }
    public decimal? SumInsured { get; set; }
    public string? PolicyStatus { get; set; }
}
