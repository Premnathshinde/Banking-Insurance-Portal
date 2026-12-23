
using System.Data;
using BankingInsurance.Api.Models;
using Microsoft.Data.SqlClient;

namespace BankingInsurance.Api.Repositories;

public sealed class PolicyImportRepository
{
    private readonly IConfiguration _configuration;

    public PolicyImportRepository(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    private SqlConnection CreateConnection()
    {
        var connectionString =
            _configuration.GetConnectionString("BankInsuranceDb");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'BankInsuranceDb' is missing.");
        }

        return new SqlConnection(connectionString);
    }

    // 1. Create import batch
    public async Task<long> CreateBatchAsync(
        string batchReference,
        string uploadedBy,
        int totalDocuments,
        CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            INSERT INTO dbo.PolicyImportBatch
            (
                BatchReference,
                UploadedBy,
                UploadedOn,
                BatchStatus,
                TotalDocuments,
                TotalExtracted,
                TotalValid,
                TotalInvalid
            )
            VALUES
            (
                @BatchReference,
                @UploadedBy,
                SYSUTCDATETIME(),
                'Processing',
                @TotalDocuments,
                0,
                0,
                0
            );

            SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@BatchReference", SqlDbType.NVarChar, 100).Value =
            batchReference;

        command.Parameters.Add(
            "@UploadedBy", SqlDbType.NVarChar, 200).Value =
            uploadedBy;

        command.Parameters.Add(
            "@TotalDocuments", SqlDbType.Int).Value =
            totalDocuments;

        var result = await command.ExecuteScalarAsync(cancellationToken);

        return Convert.ToInt64(result);
    }

    // 2. Save uploaded document metadata
    public async Task<long> InsertDocumentAsync(
        long batchId,
        string originalFileName,
        string storedFileName,
        string filePath,
        string fileExtension,
        long fileSizeBytes,
        CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            INSERT INTO dbo.PolicyImportDocument
            (
                BatchId,
                OriginalFileName,
                StoredFileName,
                FilePath,
                FileExtension,
                FileSizeBytes,
                ProcessingStatus,
                UploadedOn
            )
            VALUES
            (
                @BatchId,
                @OriginalFileName,
                @StoredFileName,
                @FilePath,
                @FileExtension,
                @FileSizeBytes,
                'Uploaded',
                SYSUTCDATETIME()
            );

            SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@BatchId", SqlDbType.BigInt).Value =
            batchId;

        command.Parameters.Add(
            "@OriginalFileName", SqlDbType.NVarChar, 260).Value =
            originalFileName;

        command.Parameters.Add(
            "@StoredFileName", SqlDbType.NVarChar, 260).Value =
            storedFileName;

        command.Parameters.Add(
            "@FilePath", SqlDbType.NVarChar, 1000).Value =
            filePath;

        command.Parameters.Add(
            "@FileExtension", SqlDbType.VarChar, 10).Value =
            fileExtension;

        command.Parameters.Add("@FileSizeBytes", SqlDbType.BigInt).Value =
            fileSizeBytes;

        var result = await command.ExecuteScalarAsync(cancellationToken);

        return Convert.ToInt64(result);
    }

    // 3. Save extracted text and document processing status
public async Task UpdateDocumentExtractionAsync(
    long documentId,
    string? extractedText,
    string processingStatus,
    string? errorMessage,
    CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            UPDATE dbo.PolicyImportDocument
            SET
                ExtractedText = @ExtractedText,
                ProcessingStatus = @ProcessingStatus,
                ErrorMessage = @ErrorMessage
            WHERE DocumentId = @DocumentId;";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@DocumentId", SqlDbType.BigInt).Value =
            documentId;

        // command.Parameters.Add("@ExtractedText", SqlDbType.NVarChar, -1)
        //     .Value = (object?)extractedText ?? DBNull.Value;
    command.Parameters.AddWithValue(
    "@ExtractedText",
    (object?)extractedText ?? DBNull.Value);

        command.Parameters.Add(
            "@ProcessingStatus", SqlDbType.VarChar, 30).Value =
            processingStatus;

        // command.Parameters.Add(
        //     "@ErrorMessage", SqlDbType.NVarChar, 2000).Value =
        //     (object?)errorMessage ?? DBNull.Value;
        command.Parameters.AddWithValue(
    "@ErrorMessage",
    (object?)errorMessage ?? DBNull.Value);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    // 4. Insert extracted policy into staging
    public async Task<long> InsertStagingAsync(
        long batchId,
        long documentId,
        PolicyExtractedData policy,
        PolicyValidationResult validation,
        CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            INSERT INTO dbo.PolicyImportStaging
            (
                BatchId,
                DocumentId,
                PolicyNumber,
                CustomerCode,
                CustomerName,
                InsuranceCompany,
                PolicyType,
                PolicyStartDate,
                PolicyEndDate,
                PremiumAmount,
                SumInsured,
                PolicyStatus,
                ExtractionConfidence,
                ValidationStatus,
                ValidationRemarks,
                ReviewStatus,
                CreatedOn
            )
            VALUES
            (
                @BatchId,
                @DocumentId,
                @PolicyNumber,
                @CustomerCode,
                @CustomerName,
                @InsuranceCompany,
                @PolicyType,
                @PolicyStartDate,
                @PolicyEndDate,
                @PremiumAmount,
                @SumInsured,
                @PolicyStatus,
                @ExtractionConfidence,
                @ValidationStatus,
                @ValidationRemarks,
                'Pending',
                SYSUTCDATETIME()
            );

            SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@BatchId", SqlDbType.BigInt).Value = batchId;
        command.Parameters.Add("@DocumentId", SqlDbType.BigInt).Value = documentId;

        AddNullableString(command, "@PolicyNumber", 50, policy.PolicyNumber);
        AddNullableString(command, "@CustomerCode", 30, policy.CustomerCode);
        AddNullableString(command, "@CustomerName", 150, policy.CustomerName);
        AddNullableString(command, "@InsuranceCompany", 150, policy.InsuranceCompany);
        AddNullableString(command, "@PolicyType", 100, policy.PolicyType);

        AddNullableDate(command, "@PolicyStartDate", policy.PolicyStartDate);
        AddNullableDate(command, "@PolicyEndDate", policy.PolicyEndDate);

        AddNullableDecimal(command, "@PremiumAmount", policy.PremiumAmount);
        AddNullableDecimal(command, "@SumInsured", policy.SumInsured);

        AddNullableString(command, "@PolicyStatus", 30, policy.PolicyStatus);

        var confidence = command.Parameters.Add(
            "@ExtractionConfidence", SqlDbType.Decimal);

        confidence.Precision = 5;
        confidence.Scale = 2;
        confidence.Value = policy.ExtractionConfidence.HasValue
            ? policy.ExtractionConfidence.Value
            : DBNull.Value;

        command.Parameters.Add(
            "@ValidationStatus", SqlDbType.VarChar, 30).Value =
            validation.IsValid ? "Valid" : "Invalid";

        command.Parameters.Add(
            "@ValidationRemarks", SqlDbType.NVarChar, 2000).Value =
            validation.IsValid
                ? DBNull.Value
                : string.Join("; ", validation.Errors);

        var result = await command.ExecuteScalarAsync(cancellationToken);

        return Convert.ToInt64(result);
    }

    // 5. Save individual validation errors
    public async Task InsertValidationErrorsAsync(
        long batchId,
        long stagingId,
        IEnumerable<string> errors,
        CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            INSERT INTO dbo.PolicyImportError
            (
                BatchId,
                StagingId,
                FieldName,
                ErrorCode,
                ErrorMessage,
                CreatedOn
            )
            VALUES
            (
                @BatchId,
                @StagingId,
                NULL,
                @ErrorCode,
                @ErrorMessage,
                SYSUTCDATETIME()
            );";

        foreach (var error in errors)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add("@BatchId", SqlDbType.BigInt).Value =
                batchId;

            command.Parameters.Add("@StagingId", SqlDbType.BigInt).Value =
                stagingId;

            command.Parameters.Add(
                "@ErrorCode", SqlDbType.NVarChar, 50).Value =
                "VALIDATION_ERROR";

            command.Parameters.Add(
                "@ErrorMessage", SqlDbType.NVarChar, 1000).Value =
                error.Length > 1000 ? error[..1000] : error;

            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    // 6. Update batch counts and status
    public async Task UpdateBatchSummaryAsync(
        long batchId,
        CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
            DECLARE @TotalExtracted INT;
            DECLARE @TotalValid INT;
            DECLARE @TotalInvalid INT;
            DECLARE @TotalDocuments INT;

            SELECT
                @TotalExtracted = COUNT(*),
                @TotalValid = COALESCE(
                    SUM(CASE WHEN ValidationStatus = 'Valid'
                        THEN 1 ELSE 0 END), 0),
                @TotalInvalid = COALESCE(
                    SUM(CASE WHEN ValidationStatus = 'Invalid'
                        THEN 1 ELSE 0 END), 0)
            FROM dbo.PolicyImportStaging
            WHERE BatchId = @BatchId;

            SELECT @TotalDocuments = COUNT(*)
            FROM dbo.PolicyImportDocument
            WHERE BatchId = @BatchId;

            UPDATE dbo.PolicyImportBatch
            SET
                TotalDocuments = @TotalDocuments,
                TotalExtracted = @TotalExtracted,
                TotalValid = @TotalValid,
                TotalInvalid = @TotalInvalid,
                BatchStatus = 'Review'
            WHERE BatchId = @BatchId
              AND BatchStatus = 'Processing';";

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@BatchId", SqlDbType.BigInt).Value =
            batchId;

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void AddNullableString(
        SqlCommand command,
        string name,
        int size,
        string? value)
    {
        command.Parameters.Add(name, SqlDbType.NVarChar, size).Value =
            string.IsNullOrWhiteSpace(value)
                ? DBNull.Value
                : value.Trim();
    }

    private static void AddNullableDate(
        SqlCommand command,
        string name,
        DateTime? value)
    {
        command.Parameters.Add(name, SqlDbType.Date).Value =
            value.HasValue ? value.Value.Date : DBNull.Value;
    }

    private static void AddNullableDecimal(
        SqlCommand command,
        string name,
        decimal? value)
    {
        var parameter = command.Parameters.Add(name, SqlDbType.Decimal);
        parameter.Precision = 18;
        parameter.Scale = 2;
        parameter.Value = value.HasValue
            ? value.Value
            : DBNull.Value;
    }
}
