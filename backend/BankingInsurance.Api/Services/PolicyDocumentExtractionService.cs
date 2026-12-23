
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BankingInsurance.Api.Models;
using Microsoft.Extensions.Options;

namespace BankingInsurance.Api.Services;

public sealed class PolicyDocumentExtractionService
{
    private readonly PdfTextExtractionService _pdfService;
    private readonly TesseractOcrService _ocrService;
    private readonly PolicySettings _settings;
    private readonly ILogger<PolicyDocumentExtractionService> _logger;

    public PolicyDocumentExtractionService(
        PdfTextExtractionService pdfService,
        TesseractOcrService ocrService,
        IOptions<PolicySettings> settings,
        ILogger<PolicyDocumentExtractionService> logger)
    {
        _pdfService = pdfService;
        _ocrService = ocrService;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<string> ExtractAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException(
                "Policy document not found.", filePath);
        }

        cancellationToken.ThrowIfCancellationRequested();

        string extension =
            Path.GetExtension(filePath).ToLowerInvariant();

        switch (extension)
        {
            case ".pdf":
                return await ExtractPdfAsync(
                    filePath, cancellationToken);

            case ".jpg":
            case ".jpeg":
            case ".png":
            case ".tif":
            case ".tiff":
                return await _ocrService.ExtractImageTextAsync(
                    filePath, cancellationToken);

            case ".xlsx":
            case ".xlsm":
                throw new InvalidOperationException(
                    "Excel files must be processed using " +
                    "ExcelPolicyExtractionService.ExtractPolicies().");

            default:
                throw new InvalidOperationException(
                    $"Unsupported policy document format: {extension}");
        }
    }

    private async Task<string> ExtractPdfAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        // First attempt normal PDF text extraction.
        string pdfText = await _pdfService.ExtractTextAsync(
            filePath, cancellationToken);

        // If meaningful text exists, do not run OCR.
        if (!string.IsNullOrWhiteSpace(pdfText) &&
            pdfText.Count(c => !char.IsWhiteSpace(c)) >= 50)
        {
            _logger.LogInformation(
                "Text-based PDF extraction completed: {FileName}",
                Path.GetFileName(filePath));

            return pdfText;
        }

        // Otherwise, treat it as a scanned PDF.
        _logger.LogInformation(
            "Scanned PDF detected. Starting OCR: {FileName}",
            Path.GetFileName(filePath));

        return await ExtractScannedPdfAsync(
            filePath, cancellationToken);
    }

    private async Task<string> ExtractScannedPdfAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        string popplerExe = Path.Combine(
            _settings.PopplerPath,
            "pdftoppm.exe");

        if (!File.Exists(popplerExe))
        {
            throw new FileNotFoundException(
                "Poppler pdftoppm.exe was not found.",
                popplerExe);
        }

        string temporaryFolder = Path.Combine(
            Path.GetTempPath(),
            "PolicyOCR",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(temporaryFolder);

        try
        {
            string outputPrefix = Path.Combine(
                temporaryFolder, "page");

            var startInfo = new ProcessStartInfo
            {
                FileName = popplerExe,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            startInfo.ArgumentList.Add("-png");
            startInfo.ArgumentList.Add("-r");
            startInfo.ArgumentList.Add(
                _settings.OcrDpi.ToString(
                    CultureInfo.InvariantCulture));

            startInfo.ArgumentList.Add(filePath);
            startInfo.ArgumentList.Add(outputPrefix);

            using var process = new Process
            {
                StartInfo = startInfo
            };

            process.Start();

            var errorTask =
                process.StandardError.ReadToEndAsync(
                    cancellationToken);

            await process.WaitForExitAsync(
                cancellationToken);

            string error = await errorTask;

            if (process.ExitCode != 0)
            {
                _logger.LogError(
                    "Poppler conversion failed: {Error}", error);

                throw new InvalidOperationException(
                    "Unable to convert scanned PDF into images.");
            }

            var images = Directory.GetFiles(
                    temporaryFolder, "page-*.png")
                .OrderBy(path => GetPageNumber(path))
                .ToList();

            if (images.Count == 0)
            {
                throw new InvalidOperationException(
                    "No PDF pages were converted into images.");
            }

            var result = new StringBuilder();

            foreach (string imagePath in images)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string pageText =
                    await _ocrService.ExtractImageTextAsync(
                        imagePath, cancellationToken);

                result.AppendLine(pageText);
            }

            _logger.LogInformation(
                "Scanned PDF OCR completed. Pages processed: {PageCount}",
                images.Count);

            return result.ToString();
        }
        finally
        {
            try
            {
                if (Directory.Exists(temporaryFolder))
                {
                    Directory.Delete(temporaryFolder, true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Unable to delete temporary OCR directory.");
            }
        }
    }

    private static int GetPageNumber(string filePath)
    {
        string fileName =
            Path.GetFileNameWithoutExtension(filePath);

        int separator = fileName.LastIndexOf('-');

        if (separator < 0)
        {
            return 0;
        }

        return int.TryParse(
            fileName[(separator + 1)..],
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out int pageNumber)
                ? pageNumber
                : 0;
    }
}
