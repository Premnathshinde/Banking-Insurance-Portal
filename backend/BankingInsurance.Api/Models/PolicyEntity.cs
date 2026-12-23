
namespace BankingInsurance.Api.Models;

public sealed class PolicyEntity
{
    public long PolicyId { get; set; }
    public string PolicyNumber { get; set; } = "";
    public string CustomerCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string InsuranceCompany { get; set; } = "";
    public string PolicyType { get; set; } = "";
    public DateTime PolicyStartDate { get; set; }
    public DateTime PolicyEndDate { get; set; }
    public decimal PremiumAmount { get; set; }
    public decimal SumInsured { get; set; }
    public string PolicyStatus { get; set; } = "";
    public DateTime CreatedOn { get; set; }
}

public sealed class PolicyImportBatchDto
{
    public long BatchId { get; set; }
    public string BatchReference { get; set; } = "";
    public string BatchStatus { get; set; } = "";
    public int TotalDocuments { get; set; }
    public int TotalExtracted { get; set; }
    public int TotalValid { get; set; }
    public int TotalInvalid { get; set; }
    public string UploadedBy { get; set; } = "";
    public DateTime UploadedOn { get; set; }
}

public sealed class PolicyStagingDto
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
    public string ValidationStatus { get; set; } = "";
    public string? ValidationRemarks { get; set; }
}

public sealed class PolicyPageDto
{
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
    public long TotalCount { get; set; }
    public List<PolicyEntity> Items { get; set; } = new();
}

public sealed class PolicyExtractedData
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
    public decimal? ExtractionConfidence { get; set; }
}


public sealed class PolicySettings
{
    public string StorageRoot { get; set; } = string.Empty;

    public long MaxFileSizeBytes { get; set; } = 20 * 1024 * 1024;

    public int MaxFilesPerBatch { get; set; } = 20;

    public int MaxPdfPages { get; set; } = 50;

    public int MinimumOcrTextLength { get; set; } = 30;

    public string OcrLanguage { get; set; } = "eng";

    public string TesseractPath { get; set; } = string.Empty;

    public string TessDataPath { get; set; } = string.Empty;

    public int OcrDpi { get; set; } = 300;

    public string PopplerPath { get; set; } = string.Empty;
    public int ProcessingTimeoutSeconds { get; set; } = 120;
    public int MaxExcelRows { get; set; } = 5000;
}