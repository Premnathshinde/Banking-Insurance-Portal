namespace BankingInsurance.Api.Models
{
    public sealed class PolicyReviewUpdateRequest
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
}