
using UglyToad.PdfPig;
using Microsoft.Extensions.Options;
using BankingInsurance.Api.Models;

namespace BankingInsurance.Api.Services;

public sealed class PolicyDocumentTextExtractor
{
    private readonly LocalPolicyOcrService _ocr;
    private readonly PolicySettings _settings;

    public PolicyDocumentTextExtractor(
        LocalPolicyOcrService ocr,
        IOptions<PolicySettings> options)
    {
        _ocr = ocr;
        _settings = options.Value;
    }

    public async Task<string> ExtractPdfTextAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        string extractedText = string.Empty;

        using (var document = PdfDocument.Open(filePath))
        {
            if (document.NumberOfPages > _settings.MaxPdfPages)
            {
                throw new InvalidOperationException(
                    $"PDF exceeds the maximum of {_settings.MaxPdfPages} pages.");
            }

            var builder = new System.Text.StringBuilder();

            foreach (var page in document.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                builder.AppendLine(page.Text);
            }

            extractedText = builder.ToString();
        }

        if (extractedText.Trim().Length >=
            _settings.MinimumOcrTextLength)
        {
            return extractedText;
        }

        return await _ocr.ExtractScannedPdfTextAsync(
            filePath, cancellationToken);
    }

    public async Task<string> ExtractImageTextAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        return await _ocr.ExtractImageTextAsync(
            filePath, cancellationToken);
    }
}
