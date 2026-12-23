
using System.Diagnostics;
using Microsoft.Extensions.Options;
using BankingInsurance.Api.Models;

namespace BankingInsurance.Api.Services;

public sealed class LocalPolicyOcrService
{
    private readonly PolicySettings _settings;
    private readonly ILogger<LocalPolicyOcrService> _logger;

    public LocalPolicyOcrService(
        IOptions<PolicySettings> options,
        ILogger<LocalPolicyOcrService> logger)
    {
        _settings = options.Value;
        _logger = logger;
    }

    public async Task<string> ExtractImageTextAsync(
        string imagePath,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(imagePath))
            throw new FileNotFoundException("Image file not found.", imagePath);

        var startInfo = new ProcessStartInfo
        {
            FileName = _settings.TesseractPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        startInfo.ArgumentList.Add(imagePath);
        startInfo.ArgumentList.Add("stdout");
        startInfo.ArgumentList.Add("-l");
        startInfo.ArgumentList.Add(_settings.OcrLanguage);

        return await RunProcessAsync(startInfo, cancellationToken);
    }

    public async Task<string> ExtractScannedPdfTextAsync(
        string pdfPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_settings.PopplerPath))
            throw new InvalidOperationException(
                "PopplerPath is not configured.");

        var pdftoppm = Path.Combine(
            _settings.PopplerPath, "pdftoppm.exe");

        if (!File.Exists(pdftoppm))
            throw new FileNotFoundException(
                "pdftoppm.exe was not found.", pdftoppm);

        var tempFolder = Path.Combine(
            Path.GetTempPath(),
            "PolicyOCR",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(tempFolder);

        try
        {
            var outputPrefix = Path.Combine(tempFolder, "page");

            var startInfo = new ProcessStartInfo
            {
                FileName = pdftoppm,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            startInfo.ArgumentList.Add("-png");
            startInfo.ArgumentList.Add("-r");
            startInfo.ArgumentList.Add("200");
            startInfo.ArgumentList.Add("-f");
            startInfo.ArgumentList.Add("1");
            startInfo.ArgumentList.Add("-l");
            startInfo.ArgumentList.Add(
                _settings.MaxPdfPages.ToString());
            startInfo.ArgumentList.Add(pdfPath);
            startInfo.ArgumentList.Add(outputPrefix);

            await RunProcessAsync(startInfo, cancellationToken);

            var images = Directory.GetFiles(
                tempFolder, "page-*.png")
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (images.Count == 0)
                throw new InvalidOperationException(
                    "No PDF pages were converted to images.");

            var text = new System.Text.StringBuilder();

            foreach (var image in images)
            {
                cancellationToken.ThrowIfCancellationRequested();

                text.AppendLine(
                    await ExtractImageTextAsync(image, cancellationToken));
            }

            return text.ToString();
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempFolder))
                    Directory.Delete(tempFolder, true);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex, "Could not clean temporary OCR directory.");
            }
        }
    }

    private static async Task<string> RunProcessAsync(
        ProcessStartInfo startInfo,
        CancellationToken cancellationToken)
    {
        using var process = new Process
        {
            StartInfo = startInfo
        };

        if (!process.Start())
            throw new InvalidOperationException(
                "Unable to start OCR process.");

        using var timeout = CancellationTokenSource
            .CreateLinkedTokenSource(cancellationToken);

        timeout.CancelAfter(TimeSpan.FromMinutes(3));

        try
        {
            var outputTask = process.StandardOutput.ReadToEndAsync(
                timeout.Token);

            var errorTask = process.StandardError.ReadToEndAsync(
                timeout.Token);

            await process.WaitForExitAsync(timeout.Token);

            var output = await outputTask;
            var error = await errorTask;

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"OCR process failed: {error}");
            }

            return output;
        }
        catch
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(true);
            }
            catch
            {
                // Preserve the original exception.
            }

            throw;
        }
    }
}
