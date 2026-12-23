
using BankingInsurance.Api.Models;
using BankingInsurance.Api.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace BankingInsurance.Api.Services
{
    public sealed class PolicyImportProcessingService
    {
        private readonly PolicyImportRepository _repository;
        private readonly PolicyDocumentExtractionService _documentExtractor;
        private readonly PolicyFieldExtractionService _fieldExtractor;
        private readonly PolicyValidationService _validationService;
        private readonly ExcelPolicyExtractionService _excelService;
        private readonly PolicySettings _settings;
        private readonly ILogger<PolicyImportProcessingService> _logger;

        private static readonly HashSet<string> AllowedExtensions =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ".pdf",
                ".jpg",
                ".jpeg",
                ".png",
                ".tif",
                ".tiff",
                ".xlsx",
                ".xlsm"
            };

        public PolicyImportProcessingService(
            PolicyImportRepository repository,
            PolicyDocumentExtractionService documentExtractor,
            PolicyFieldExtractionService fieldExtractor,
            PolicyValidationService validationService,
            ExcelPolicyExtractionService excelService,
            IOptions<PolicySettings> settings,
            ILogger<PolicyImportProcessingService> logger)
        {
            _repository = repository;
            _documentExtractor = documentExtractor;
            _fieldExtractor = fieldExtractor;
            _validationService = validationService;
            _excelService = excelService;
            _settings = settings.Value;
            _logger = logger;
        }

        public async Task<PolicyImportResult> ProcessFilesAsync(
            IReadOnlyList<IFormFile> files,
            string uploadedBy,
            CancellationToken cancellationToken)
        {
            if (files == null || files.Count == 0)
                throw new ArgumentException(
                    "Please select at least one file.");

            if (files.Count > _settings.MaxFilesPerBatch)
            {
                throw new ArgumentException(
                    $"Maximum {_settings.MaxFilesPerBatch} files are allowed per batch.");
            }

            if (string.IsNullOrWhiteSpace(uploadedBy))
            {
                throw new UnauthorizedAccessException(
                    "Authenticated user was not found.");
            }

            ValidateFiles(files);

            if (string.IsNullOrWhiteSpace(_settings.StorageRoot))
            {
                throw new InvalidOperationException(
                    "Policy document storage path is not configured.");
            }

            Directory.CreateDirectory(_settings.StorageRoot);

            string batchReference =
                $"POL-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..32];

            long batchId = await _repository.CreateBatchAsync(
                batchReference,
                uploadedBy,
                files.Count,
                cancellationToken);

            foreach (IFormFile file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string extension =
                    Path.GetExtension(file.FileName).ToLowerInvariant();

                string storedFileName =
                    $"{Guid.NewGuid():N}{extension}";

                string storedFilePath = Path.Combine(
                    _settings.StorageRoot,
                    storedFileName);

                long documentId = 0;
                string? extractedText = null;

                try
                {
                    // Insert document metadata.
                    documentId = await _repository.InsertDocumentAsync(
                        batchId,
                        Path.GetFileName(file.FileName),
                        storedFileName,
                        storedFilePath,
                        extension,
                        file.Length,
                        cancellationToken);

                    // Store file outside web root.
                    await using (var stream = new FileStream(
                        storedFilePath,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None,
                        81920,
                        useAsync: true))
                    {
                        await file.CopyToAsync(
                            stream,
                            cancellationToken);
                    }

                    // Validate actual file signature.
                    ValidateFileSignature(
                        storedFilePath,
                        extension);

                    int timeoutSeconds = Math.Max(
                        1,
                        _settings.ProcessingTimeoutSeconds);

                    using var timeoutCts =
                        new CancellationTokenSource(
                            TimeSpan.FromSeconds(timeoutSeconds));

                    using var linkedCts =
                        CancellationTokenSource.CreateLinkedTokenSource(
                            cancellationToken,
                            timeoutCts.Token);

                    // ==========================================
                    // EXCEL BULK IMPORT
                    // One Excel row = one staging record
                    // ==========================================

                    if (extension == ".xlsx" || extension == ".xlsm")
                    {
                        linkedCts.Token.ThrowIfCancellationRequested();

                        var excelRows =
                            _excelService.ExtractPolicies(storedFilePath);

                        if (excelRows == null || excelRows.Count == 0)
                        {
                            throw new InvalidDataException(
                                "No policy records found in the Excel file.");
                        }

                        int validCount = 0;
                        int invalidCount = 0;

                        foreach (var excelRow in excelRows)
                        {
                            linkedCts.Token.ThrowIfCancellationRequested();

                            PolicyExtractedData extractedPolicy =
                                excelRow.Policy;

                            PolicyValidationResult validation =
                                _validationService.Validate(extractedPolicy);

                            // Insert every row, including invalid rows.
                            long stagingId =
                                await _repository.InsertStagingAsync(
                                    batchId,
                                    documentId,
                                    extractedPolicy,
                                    validation,
                                    linkedCts.Token);

                            if (!validation.IsValid)
                            {
                                invalidCount++;

                                var rowErrors = validation.Errors
                                    .Select(error =>
                                        $"Excel Row {excelRow.RowNumber}: {error}")
                                    .ToList();

                                await _repository.InsertValidationErrorsAsync(
                                    batchId,
                                    stagingId,
                                    rowErrors,
                                    linkedCts.Token);
                            }
                            else
                            {
                                validCount++;
                            }
                        }

                        extractedText =
                            $"Excel bulk import completed. " +
                            $"Total rows: {excelRows.Count}, " +
                            $"Valid: {validCount}, " +
                            $"Invalid: {invalidCount}.";

                        await _repository.UpdateDocumentExtractionAsync(
                            documentId,
                            extractedText,
                            "Processed",
                            null,
                            cancellationToken);

                        _logger.LogInformation(
                            "Excel bulk import completed. BatchId: {BatchId}, " +
                            "DocumentId: {DocumentId}, TotalRows: {TotalRows}, " +
                            "Valid: {ValidCount}, Invalid: {InvalidCount}",
                            batchId,
                            documentId,
                            excelRows.Count,
                            validCount,
                            invalidCount);
                    }
                    else
                    {
                        // ==========================================
                        // EXISTING PDF / IMAGE OCR PROCESSING
                        // ==========================================

                        extractedText =
                            await _documentExtractor.ExtractAsync(
                                storedFilePath,
                                linkedCts.Token);

                        if (string.IsNullOrWhiteSpace(extractedText))
                        {
                            throw new InvalidOperationException(
                                "No readable text could be extracted from this document.");
                        }

                        await _repository.UpdateDocumentExtractionAsync(
                            documentId,
                            extractedText,
                            "Processed",
                            null,
                            cancellationToken);

                        PolicyExtractedData extractedPolicy =
                            _fieldExtractor.Extract(extractedText);

                        PolicyValidationResult validation =
                            _validationService.Validate(extractedPolicy);

                        long stagingId =
                            await _repository.InsertStagingAsync(
                                batchId,
                                documentId,
                                extractedPolicy,
                                validation,
                                cancellationToken);

                        if (!validation.IsValid)
                        {
                            await _repository.InsertValidationErrorsAsync(
                                batchId,
                                stagingId,
                                validation.Errors,
                                cancellationToken);
                        }

                        _logger.LogInformation(
                            "Policy document processed. BatchId: {BatchId}, " +
                            "DocumentId: {DocumentId}, Valid: {IsValid}",
                            batchId,
                            documentId,
                            validation.IsValid);
                    }
                }
                catch (OperationCanceledException)
                    when (!cancellationToken.IsCancellationRequested)
                {
                    _logger.LogWarning(
                        "Policy document processing timed out. " +
                        "BatchId: {BatchId}, DocumentId: {DocumentId}",
                        batchId,
                        documentId);

                    await MarkDocumentFailedAsync(
                        documentId,
                        extractedText,
                        "Document processing timed out.",
                        cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    // Client/request cancellation.
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Policy document processing failed. " +
                        "BatchId: {BatchId}, DocumentId: {DocumentId}",
                        batchId,
                        documentId);

                    await MarkDocumentFailedAsync(
                        documentId,
                        extractedText,
                        "Document processing failed. Please check the application logs.",
                        cancellationToken);
                }
            }

            // Recalculate batch totals after all documents are processed.
            await _repository.UpdateBatchSummaryAsync(
                batchId,
                cancellationToken);

            return new PolicyImportResult
            {
                BatchId = batchId,
                BatchReference = batchReference,
                Status = "ProcessingCompleted",
                DocumentsReceived = files.Count
            };
        }

        private void ValidateFiles(
            IReadOnlyList<IFormFile> files)
        {
            foreach (IFormFile file in files)
            {
                if (file == null || file.Length <= 0)
                {
                    throw new ArgumentException(
                        "One or more uploaded files are empty.");
                }

                if (file.Length > _settings.MaxFileSizeBytes)
                {
                    throw new ArgumentException(
                        $"File '{Path.GetFileName(file.FileName)}' exceeds the maximum allowed size.");
                }

                string extension =
                    Path.GetExtension(file.FileName);

                if (!AllowedExtensions.Contains(extension))
                {
                    throw new ArgumentException(
                        $"File type '{extension}' is not supported.");
                }
            }
        }

        private static void ValidateFileSignature(
            string filePath,
            string extension)
        {
            byte[] header = new byte[8];

            using (var stream = File.OpenRead(filePath))
            {
                if (stream.Length < header.Length)
                {
                    throw new InvalidDataException(
                        "Invalid or unsupported file format.");
                }

                stream.ReadExactly(header);
            }

            bool valid = extension switch
            {
                ".pdf" =>
                    header[0] == 0x25 &&
                    header[1] == 0x50 &&
                    header[2] == 0x44 &&
                    header[3] == 0x46,

                ".jpg" or ".jpeg" =>
                    header[0] == 0xFF &&
                    header[1] == 0xD8 &&
                    header[2] == 0xFF,

                ".png" =>
                    header[0] == 0x89 &&
                    header[1] == 0x50 &&
                    header[2] == 0x4E &&
                    header[3] == 0x47,

                ".tif" or ".tiff" =>
                    (header[0] == 0x49 &&
                     header[1] == 0x49 &&
                     header[2] == 0x2A &&
                     header[3] == 0x00) ||

                    (header[0] == 0x4D &&
                     header[1] == 0x4D &&
                     header[2] == 0x00 &&
                     header[3] == 0x2A),

                ".xlsx" or ".xlsm" =>
                    header[0] == 0x50 &&
                    header[1] == 0x4B,

                _ => false
            };

            if (!valid)
            {
                throw new InvalidDataException(
                    "The uploaded file content does not match its file extension.");
            }
        }

        private async Task MarkDocumentFailedAsync(
            long documentId,
            string? extractedText,
            string errorMessage,
            CancellationToken cancellationToken)
        {
            if (documentId <= 0)
                return;

            try
            {
                await _repository.UpdateDocumentExtractionAsync(
                    documentId,
                    extractedText,
                    "Failed",
                    errorMessage.Length > 2000
                        ? errorMessage[..2000]
                        : errorMessage,
                    cancellationToken);
            }
            catch (Exception updateException)
            {
                _logger.LogError(
                    updateException,
                    "Could not update failed status for document {DocumentId}",
                    documentId);
            }
        }
    }
}
