namespace BankingInsurance.Api.Models
{
    public sealed class PolicyImportBatchListDto
    {
        public long BatchId { get; set; }
        public string BatchReference { get; set; } = string.Empty;
        public string BatchStatus { get; set; } = string.Empty;
        public int TotalDocuments { get; set; }
        public int TotalExtracted { get; set; }
        public int TotalValid { get; set; }
        public int TotalInvalid { get; set; }
        public DateTime UploadedOn { get; set; }
        public DateTime? SubmittedOn { get; set; }
    }

    public sealed class PolicyImportBatchPageDto
    {
        public int TotalRecords { get; set; }
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public List<PolicyImportBatchListDto> Records { get; set; } = new();
    }

    public sealed class PolicyReviewRowDto
    {
        public long StagingId { get; set; }
        public long DocumentId { get; set; }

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
        public decimal? ExtractionConfidence { get; set; }

        public string ValidationStatus { get; set; } = string.Empty;
        public string? ValidationRemarks { get; set; }

        public string ReviewStatus { get; set; } = string.Empty;
        public string? ReviewedBy { get; set; }
        public DateTime? ReviewedOn { get; set; }
    }

    public sealed class PolicyReviewPageDto
    {
        public long BatchId { get; set; }
        public string BatchReference { get; set; } = string.Empty;
        public string BatchStatus { get; set; } = string.Empty;

        public int TotalRecords { get; set; }
        public int PageNumber { get; set; }
        public int PageSize { get; set; }

        public List<PolicyReviewRowDto> Records { get; set; } = new();
    }
}