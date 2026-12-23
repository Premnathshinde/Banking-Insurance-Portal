
using System.Globalization;
using System.Text.RegularExpressions;
using BankingInsurance.Api.Models;

namespace BankingInsurance.Api.Services;

public sealed class PolicyFieldExtractionService
{
    private static readonly string[] AllLabels =
    {
        @"POLICY\s*(?:NUMBER|NO\.?)",
        @"CUSTOMER\s*CODE",
        @"CUSTOMER\s*NAME",
        @"INSURANCE\s*COMPANY",
        @"POLICY\s*TYPE",
        @"POLICY\s*START\s*DATE",
        @"POLICY\s*END\s*DATE",
        @"PREMIUM\s*AMOUNT",
        @"SUM\s*INSURED",
        @"POLICY\s*STATUS"
    };

    public PolicyExtractedData Extract(string extractedText)
    {
        if (string.IsNullOrWhiteSpace(extractedText))
            throw new ArgumentException(
                "Document text is empty.",
                nameof(extractedText));

        var text = extractedText
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Replace("\t", " ");

        text = Regex.Replace(text, @"\s+", " ").Trim();

        var result = new PolicyExtractedData
        {
            PolicyNumber = GetValue(text, AllLabels[0]),
            CustomerCode = GetValue(text, AllLabels[1]),
            CustomerName = GetValue(text, AllLabels[2]),
            InsuranceCompany = GetValue(text, AllLabels[3]),
            PolicyType = GetValue(text, AllLabels[4]),
            PolicyStartDate = ParseDate(
                GetValue(text, AllLabels[5])),
            PolicyEndDate = ParseDate(
                GetValue(text, AllLabels[6])),
            PremiumAmount = ParseAmount(
                GetValue(text, AllLabels[7])),
            SumInsured = ParseAmount(
                GetValue(text, AllLabels[8])),
            PolicyStatus = GetValue(text, AllLabels[9])
        };

        return result;
    }

    private static string? GetValue(
        string text,
        string fieldLabel)
    {
        var allLabelsPattern = string.Join("|", AllLabels);

        var pattern =
            $@"(?:^|\s)(?:{fieldLabel})\s*[:\-]?\s*(.*?)" +
            $@"(?=\s+(?:{allLabelsPattern})\s*[:\-]?|$)";

        var match = Regex.Match(
            text,
            pattern,
            RegexOptions.IgnoreCase |
            RegexOptions.Singleline |
            RegexOptions.CultureInvariant);

        if (!match.Success)
            return null;

        var value = match.Groups[1].Value.Trim();

        value = value.Trim(
            ' ', ':', '-', '|', ';', ',', '.');

        return string.IsNullOrWhiteSpace(value)
            ? null
            : value;
    }

    private static DateTime? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string[] formats =
        {
            "dd-MM-yyyy",
            "d-M-yyyy",
            "dd/MM/yyyy",
            "d/M/yyyy",
            "yyyy-MM-dd",
            "MM/dd/yyyy",
            "M/d/yyyy"
        };

        if (DateTime.TryParseExact(
            value.Trim(),
            formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date))
        {
            return date;
        }

        return null;
    }

    private static decimal? ParseAmount(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var cleaned = Regex.Replace(
            value,
            @"[^\d.,\-]",
            "");

        // Interpret commas as thousands separators.
        cleaned = cleaned.Replace(",", "");

        if (decimal.TryParse(
            cleaned,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var amount))
        {
            return amount;
        }

        return null;
    }
}
