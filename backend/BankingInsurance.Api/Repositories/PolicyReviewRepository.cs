using BankingInsurance.Api.Models;
using Microsoft.Data.SqlClient;
using System.Data;

namespace BankingInsurance.Api.Repositories
{
    public sealed class PolicyReviewRepository
    {
        private readonly IConfiguration _configuration;

        public PolicyReviewRepository(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private SqlConnection CreateConnection()
        {
            string? connectionString =
                _configuration.GetConnectionString("BankInsuranceDb");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "BankInsuranceDb connection string is missing.");
            }

            return new SqlConnection(connectionString);
        }

        public async Task<PolicyImportBatchPageDto> GetMakerBatchesAsync(
            string uploadedBy,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken)
        {
            pageNumber = Math.Max(1, pageNumber);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var result = new PolicyImportBatchPageDto
            {
                PageNumber = pageNumber,
                PageSize = pageSize
            };

            await using var connection = CreateConnection();
            await connection.OpenAsync(cancellationToken);

            const string countSql = @"
                SELECT COUNT(1)
                FROM dbo.PolicyImportBatch
                WHERE UploadedBy = @UploadedBy;";

            await using (var countCommand =
                new SqlCommand(countSql, connection))
            {
                countCommand.Parameters.Add(
                    "@UploadedBy",
                    SqlDbType.NVarChar,
                    200).Value = uploadedBy;

                result.TotalRecords = Convert.ToInt32(
                    await countCommand.ExecuteScalarAsync(cancellationToken));
            }

            const string dataSql = @"
                SELECT
                    BatchId,
                    BatchReference,
                    BatchStatus,
                    TotalDocuments,
                    TotalExtracted,
                    TotalValid,
                    TotalInvalid,
                    UploadedOn,
                    SubmittedOn
                FROM dbo.PolicyImportBatch
                WHERE UploadedBy = @UploadedBy
                ORDER BY UploadedOn DESC, BatchId DESC
                OFFSET @Offset ROWS
                FETCH NEXT @PageSize ROWS ONLY;";

            await using var command =
                new SqlCommand(dataSql, connection);

            command.Parameters.Add(
                "@UploadedBy",
                SqlDbType.NVarChar,
                200).Value = uploadedBy;

            command.Parameters.Add(
                "@Offset",
                SqlDbType.Int).Value = (pageNumber - 1) * pageSize;

            command.Parameters.Add(
                "@PageSize",
                SqlDbType.Int).Value = pageSize;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                result.Records.Add(new PolicyImportBatchListDto
                {
                    BatchId = reader.GetInt64(
                        reader.GetOrdinal("BatchId")),

                    BatchReference = reader.GetString(
                        reader.GetOrdinal("BatchReference")),

                    BatchStatus = reader.GetString(
                        reader.GetOrdinal("BatchStatus")),

                    TotalDocuments = reader.GetInt32(
                        reader.GetOrdinal("TotalDocuments")),

                    TotalExtracted = reader.GetInt32(
                        reader.GetOrdinal("TotalExtracted")),

                    TotalValid = reader.GetInt32(
                        reader.GetOrdinal("TotalValid")),

                    TotalInvalid = reader.GetInt32(
                        reader.GetOrdinal("TotalInvalid")),

                    UploadedOn = reader.GetDateTime(
                        reader.GetOrdinal("UploadedOn")),

                    SubmittedOn = reader.IsDBNull(
                        reader.GetOrdinal("SubmittedOn"))
                        ? null
                        : reader.GetDateTime(
                            reader.GetOrdinal("SubmittedOn"))
                });
            }

            return result;
        }

        public async Task<PolicyReviewPageDto?> GetMakerStagingAsync(
            long batchId,
            string uploadedBy,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken)
        {
            pageNumber = Math.Max(1, pageNumber);
            pageSize = Math.Clamp(pageSize, 1, 100);

            await using var connection = CreateConnection();
            await connection.OpenAsync(cancellationToken);

            const string batchSql = @"
                SELECT BatchId, BatchReference, BatchStatus
                FROM dbo.PolicyImportBatch
                WHERE BatchId = @BatchId
                  AND UploadedBy = @UploadedBy;";

            var result = new PolicyReviewPageDto
            {
                BatchId = batchId,
                PageNumber = pageNumber,
                PageSize = pageSize
            };

            await using (var batchCommand =
                new SqlCommand(batchSql, connection))
            {
                batchCommand.Parameters.Add(
                    "@BatchId",
                    SqlDbType.BigInt).Value = batchId;

                batchCommand.Parameters.Add(
                    "@UploadedBy",
                    SqlDbType.NVarChar,
                    200).Value = uploadedBy;

                await using var batchReader =
                    await batchCommand.ExecuteReaderAsync(cancellationToken);

                if (!await batchReader.ReadAsync(cancellationToken))
                    return null;

                result.BatchReference =
                    batchReader.GetString(
                        batchReader.GetOrdinal("BatchReference"));

                result.BatchStatus =
                    batchReader.GetString(
                        batchReader.GetOrdinal("BatchStatus"));
            }

            const string countSql = @"
                SELECT COUNT(1)
                FROM dbo.PolicyImportStaging
                WHERE BatchId = @BatchId;";

            await using (var countCommand =
                new SqlCommand(countSql, connection))
            {
                countCommand.Parameters.Add(
                    "@BatchId",
                    SqlDbType.BigInt).Value = batchId;

                result.TotalRecords = Convert.ToInt32(
                    await countCommand.ExecuteScalarAsync(cancellationToken));
            }

            const string dataSql = @"
                SELECT
                    StagingId,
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
                    ReviewedBy,
                    ReviewedOn
                FROM dbo.PolicyImportStaging
                WHERE BatchId = @BatchId
                ORDER BY StagingId
                OFFSET @Offset ROWS
                FETCH NEXT @PageSize ROWS ONLY;";

            await using var command =
                new SqlCommand(dataSql, connection);

            command.Parameters.Add(
                "@BatchId",
                SqlDbType.BigInt).Value = batchId;

            command.Parameters.Add(
                "@Offset",
                SqlDbType.Int).Value = (pageNumber - 1) * pageSize;

            command.Parameters.Add(
                "@PageSize",
                SqlDbType.Int).Value = pageSize;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                result.Records.Add(new PolicyReviewRowDto
                {
                    StagingId = reader.GetInt64(
                        reader.GetOrdinal("StagingId")),

                    DocumentId = reader.GetInt64(
                        reader.GetOrdinal("DocumentId")),

                    PolicyNumber = GetNullableString(reader, "PolicyNumber"),
                    CustomerCode = GetNullableString(reader, "CustomerCode"),
                    CustomerName = GetNullableString(reader, "CustomerName"),
                    InsuranceCompany = GetNullableString(reader, "InsuranceCompany"),
                    PolicyType = GetNullableString(reader, "PolicyType"),

                    PolicyStartDate = GetNullableDate(reader, "PolicyStartDate"),
                    PolicyEndDate = GetNullableDate(reader, "PolicyEndDate"),

                    PremiumAmount = GetNullableDecimal(reader, "PremiumAmount"),
                    SumInsured = GetNullableDecimal(reader, "SumInsured"),
                    ExtractionConfidence = GetNullableDecimal(reader, "ExtractionConfidence"),

                    PolicyStatus = GetNullableString(reader, "PolicyStatus"),

                    ValidationStatus = reader.GetString(
                        reader.GetOrdinal("ValidationStatus")),

                    ValidationRemarks = GetNullableString(
                        reader, "ValidationRemarks"),

                    ReviewStatus = reader.GetString(
                        reader.GetOrdinal("ReviewStatus")),

                    ReviewedBy = GetNullableString(reader, "ReviewedBy"),

                    ReviewedOn = GetNullableDateTime(reader, "ReviewedOn")
                });
            }

            return result;
        }

        private static string? GetNullableString(
            SqlDataReader reader,
            string column)
        {
            int index = reader.GetOrdinal(column);

            return reader.IsDBNull(index)
                ? null
                : reader.GetString(index);
        }

        private static DateTime? GetNullableDate(
            SqlDataReader reader,
            string column)
        {
            int index = reader.GetOrdinal(column);

            return reader.IsDBNull(index)
                ? null
                : reader.GetDateTime(index);
        }

        private static DateTime? GetNullableDateTime(
            SqlDataReader reader,
            string column)
        {
            int index = reader.GetOrdinal(column);

            return reader.IsDBNull(index)
                ? null
                : reader.GetDateTime(index);
        }

        private static decimal? GetNullableDecimal(
            SqlDataReader reader,
            string column)
        {
            int index = reader.GetOrdinal(column);

            return reader.IsDBNull(index)
                ? null
                : reader.GetDecimal(index);
        }

        public async Task<bool> UpdateMakerStagingAsync(
    long batchId,
    long stagingId,
    string uploadedBy,
    string reviewedBy,
    PolicyExtractedData policy,
    PolicyValidationResult validation,
    CancellationToken cancellationToken)
{
    await using var connection = CreateConnection();
    await connection.OpenAsync(cancellationToken);

    await using var transaction =
        await connection.BeginTransactionAsync(cancellationToken);

    try
    {
        const string updateSql = @"
            UPDATE S
            SET
                PolicyNumber = @PolicyNumber,
                CustomerCode = @CustomerCode,
                CustomerName = @CustomerName,
                InsuranceCompany = @InsuranceCompany,
                PolicyType = @PolicyType,
                PolicyStartDate = @PolicyStartDate,
                PolicyEndDate = @PolicyEndDate,
                PremiumAmount = @PremiumAmount,
                SumInsured = @SumInsured,
                PolicyStatus = @PolicyStatus,
                ValidationStatus = @ValidationStatus,
                ValidationRemarks = @ValidationRemarks,
                ReviewStatus = 'Reviewed',
                ReviewedBy = @ReviewedBy,
                ReviewedOn = SYSUTCDATETIME(),
                ModifiedOn = SYSUTCDATETIME()
            FROM dbo.PolicyImportStaging S
            INNER JOIN dbo.PolicyImportBatch B
                ON B.BatchId = S.BatchId
            WHERE S.StagingId = @StagingId
              AND S.BatchId = @BatchId
              AND B.UploadedBy = @UploadedBy
              AND B.BatchStatus = 'Review';";

        await using (var command =
            new SqlCommand(updateSql, connection, (SqlTransaction)transaction))
        {
            command.Parameters.Add("@StagingId", SqlDbType.BigInt).Value =
                stagingId;

            command.Parameters.Add("@BatchId", SqlDbType.BigInt).Value =
                batchId;

            command.Parameters.Add("@UploadedBy", SqlDbType.NVarChar, 200).Value =
                uploadedBy;

            command.Parameters.Add("@ReviewedBy", SqlDbType.NVarChar, 256).Value =
                reviewedBy;

            AddNullableString(command, "@PolicyNumber", policy.PolicyNumber, 50);
            AddNullableString(command, "@CustomerCode", policy.CustomerCode, 30);
            AddNullableString(command, "@CustomerName", policy.CustomerName, 150);
            AddNullableString(command, "@InsuranceCompany", policy.InsuranceCompany, 150);
            AddNullableString(command, "@PolicyType", policy.PolicyType, 100);
            AddNullableString(command, "@PolicyStatus", policy.PolicyStatus, 30);

            AddNullableDate(command, "@PolicyStartDate", policy.PolicyStartDate);
            AddNullableDate(command, "@PolicyEndDate", policy.PolicyEndDate);

            AddNullableDecimal(command, "@PremiumAmount", policy.PremiumAmount);
            AddNullableDecimal(command, "@SumInsured", policy.SumInsured);

            command.Parameters.Add("@ValidationStatus", SqlDbType.VarChar, 30)
                .Value = validation.IsValid ? "Valid" : "Invalid";

            string? remarks = validation.IsValid
                ? null
                : string.Join("; ", validation.Errors);

            command.Parameters.Add("@ValidationRemarks", SqlDbType.NVarChar, 2000)
                .Value = (object?)(
                    remarks?.Length > 2000 ? remarks[..2000] : remarks)
                    ?? DBNull.Value;

            int rowsAffected =
                await command.ExecuteNonQueryAsync(cancellationToken);

            if (rowsAffected == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }
        }

        // Remove previous validation errors for this staging record.
        const string deleteErrorsSql = @"
            DELETE FROM dbo.PolicyImportError
            WHERE BatchId = @BatchId
              AND StagingId = @StagingId;";

        await using (var deleteCommand =
            new SqlCommand(deleteErrorsSql, connection, (SqlTransaction)transaction))
        {
            deleteCommand.Parameters.Add("@BatchId", SqlDbType.BigInt).Value =
                batchId;

            deleteCommand.Parameters.Add("@StagingId", SqlDbType.BigInt).Value =
                stagingId;

            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        // Insert the latest validation errors.
        if (!validation.IsValid)
        {
            const string insertErrorSql = @"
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
                    'VALIDATION_ERROR',
                    @ErrorMessage,
                    SYSUTCDATETIME()
                );";

            foreach (string error in validation.Errors)
            {
                await using var errorCommand =
                    new SqlCommand(
                        insertErrorSql,
                        connection,
                        (SqlTransaction)transaction);

                errorCommand.Parameters.Add(
                    "@BatchId", SqlDbType.BigInt).Value = batchId;

                errorCommand.Parameters.Add(
                    "@StagingId", SqlDbType.BigInt).Value = stagingId;

                string safeError = error.Length > 1000
                    ? error[..1000]
                    : error;

                errorCommand.Parameters.Add(
                    "@ErrorMessage", SqlDbType.NVarChar, 1000).Value =
                    safeError;

                await errorCommand.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        // Update batch valid/invalid totals.
        const string summarySql = @"
            UPDATE dbo.PolicyImportBatch
            SET
                TotalValid = (
                    SELECT COUNT(1)
                    FROM dbo.PolicyImportStaging
                    WHERE BatchId = @BatchId
                      AND ValidationStatus = 'Valid'
                ),
                TotalInvalid = (
                    SELECT COUNT(1)
                    FROM dbo.PolicyImportStaging
                    WHERE BatchId = @BatchId
                      AND ValidationStatus = 'Invalid'
                )
            WHERE BatchId = @BatchId
              AND UploadedBy = @UploadedBy
              AND BatchStatus = 'Review';";

        await using (var summaryCommand =
            new SqlCommand(summarySql, connection, (SqlTransaction)transaction))
        {
            summaryCommand.Parameters.Add(
                "@BatchId", SqlDbType.BigInt).Value = batchId;

            summaryCommand.Parameters.Add(
                "@UploadedBy", SqlDbType.NVarChar, 200).Value = uploadedBy;

            await summaryCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
    catch
    {
        await transaction.RollbackAsync(cancellationToken);
        throw;
    }
}

private static void AddNullableString(
    SqlCommand command,
    string parameterName,
    string? value,
    int size)
{
    command.Parameters.Add(parameterName, SqlDbType.NVarChar, size).Value =
        (object?)value ?? DBNull.Value;
}

private static void AddNullableDate(
    SqlCommand command,
    string parameterName,
    DateTime? value)
{
    command.Parameters.Add(parameterName, SqlDbType.Date).Value =
        (object?)value ?? DBNull.Value;
}

private static void AddNullableDecimal(
    SqlCommand command,
    string parameterName,
    decimal? value)
{
    var parameter = command.Parameters.Add(
        parameterName,
        SqlDbType.Decimal);

    parameter.Precision = 18;
    parameter.Scale = 2;
    parameter.Value = (object?)value ?? DBNull.Value;
}

public async Task<bool> SubmitBatchAsync(
    long batchId,
    string submittedBy,
    CancellationToken cancellationToken)
{
    await using var connection = CreateConnection();
    await connection.OpenAsync(cancellationToken);

    await using var command = new SqlCommand(
        "dbo.usp_PolicyImport_Submit",
        connection);

    command.CommandType = CommandType.StoredProcedure;

    command.Parameters.Add(
        "@BatchId",
        SqlDbType.BigInt).Value = batchId;

    command.Parameters.Add(
        "@SubmittedBy",
        SqlDbType.NVarChar,
        200).Value = submittedBy;

    await command.ExecuteNonQueryAsync(cancellationToken);

    return true;
}
    }

    
}