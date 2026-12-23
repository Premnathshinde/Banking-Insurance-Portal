
using System.Diagnostics;
using BankingInsurance.Api.Models;
using Microsoft.Extensions.Options;

namespace BankingInsurance.Api.Services;

public sealed class TesseractOcrService
{
    private readonly PolicySettings _settings;
    private readonly ILogger<TesseractOcrService> _logger;

    public TesseractOcrService(
        IOptions<PolicySettings> settings,
        ILogger<TesseractOcrService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<string> ExtractImageTextAsync(
        string imagePath,
        CancellationToken cancellationToken)
    {
        ValidateConfiguration();

        if (!File.Exists(imagePath))
            throw new FileNotFoundException(
                "OCR image file not found.", imagePath);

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
        startInfo.ArgumentList.Add("--tessdata-dir");
        startInfo.ArgumentList.Add(_settings.TessDataPath);
        startInfo.ArgumentList.Add("--psm");
        startInfo.ArgumentList.Add("6");

        using var process = new Process
        {
            StartInfo = startInfo
        };

        try
        {
            if (!process.Start())
                throw new InvalidOperationException(
                    "Unable to start Tesseract process.");

            var outputTask =
                process.StandardOutput.ReadToEndAsync(cancellationToken);

            var errorTask =
                process.StandardError.ReadToEndAsync(cancellationToken);

            await process.WaitForExitAsync(cancellationToken);

            var output = await outputTask;
            var error = await errorTask;

            if (process.ExitCode != 0)
            {
                _logger.LogError(
                    "Tesseract failed. ExitCode: {ExitCode}. Error: {Error}",
                    process.ExitCode, error);

                throw new InvalidOperationException(
                    "Unable to extract text using Tesseract.");
            }

            return output.Trim();
        }
        catch
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }

            throw;
        }
    }

    public void ValidateConfiguration()
    {
        if (string.IsNullOrWhiteSpace(_settings.TesseractPath) ||
            !File.Exists(_settings.TesseractPath))
        {
            throw new FileNotFoundException(
                "Configured Tesseract executable was not found.");
        }

        if (string.IsNullOrWhiteSpace(_settings.TessDataPath) ||
            !Directory.Exists(_settings.TessDataPath))
        {
            throw new DirectoryNotFoundException(
                "Configured Tesseract tessdata directory was not found.");
        }

        if (string.IsNullOrWhiteSpace(_settings.OcrLanguage))
            throw new InvalidOperationException(
                "OCR language is not configured.");

        var languageFile = Path.Combine(
            _settings.TessDataPath,
            _settings.OcrLanguage + ".traineddata");

        if (!File.Exists(languageFile))
        {
            throw new FileNotFoundException(
                "Configured Tesseract language data was not found.",
                languageFile);
        }
    }
}
