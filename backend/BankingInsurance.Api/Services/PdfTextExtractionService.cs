
using System.Text;
using UglyToad.PdfPig;

namespace BankingInsurance.Api.Services;

public sealed class PdfTextExtractionService
{
    public Task<string> ExtractTextAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var text = new StringBuilder();

        using var document = PdfDocument.Open(filePath);

        foreach (var page in document.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();

            text.AppendLine(page.Text);
        }

        return Task.FromResult(text.ToString());
    }
}
