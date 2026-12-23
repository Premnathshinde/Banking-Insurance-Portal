
using System.Globalization;
using System.Text.RegularExpressions;
using BankingInsurance.Api.Models;

namespace BankingInsurance.Api.Services;

public sealed class RuleBasedPolicyExtractor
{
    public PolicyExtractedData Extract(string text)
    {
        var result = new PolicyExtractedData
        {
            PolicyNumber = FindValue(text,
                "Policy Number", "Policy No", "Policy No.",
                "Policy Ref", "Certificate Number"),

            CustomerCode = FindValue(text,
                "Customer Code", "Client Code", "Customer ID"),

            CustomerName = FindValue(text,
                "Insured Name", "Customer Name",
                "Policy Holder", "Policyholder"),

            InsuranceCompany = FindValue(text,
                "Insurance Company", "Insurer",
                "Insurance Provider"),

            PolicyType = FindValue(text,
                "Policy Type", "Product Type", "Plan Type"),

            PolicyStatus = FindValue(text,
                "Policy Status", "Status")
        };

        result.PolicyStartDate = FindDate(text,
            "Policy Start Date", "Start Date",
            "Inception Date", "Effective Date");

        result.PolicyEndDate = FindDate(text,
            "Policy End Date", "End Date",
            "Expiry Date", "Expiration Date");

        result.PremiumAmount = FindAmount(text,
            "Premium Amount", "Total Premium",
            "Net Premium", "Gross Premium", "Premium");

        result.SumInsured = FindAmount(text,
            "Sum Insured", "Sum Assured",
            "Coverage Amount", "Insured Amount");

        int populated = new object?[]
        {
            result.PolicyNumber,
            result.CustomerCode,
            result.CustomerName,
            result.InsuranceCompany,
            result.PolicyType,
            result.PolicyStartDate,
            result.PolicyEndDate,
            result.PremiumAmount,
            result.SumInsured
        }.Count(x => x is not null);

        result.ExtractionConfidence =
            Math.Round(populated / 9m * 100m, 2);

        return result;
    }

    private static string? FindValue(
        string text,
        params string[] labels)
    {
        foreach (var label in labels)
        {
            var pattern =
                $@"(?im)^\s*{Regex.Escape(label)}\s*[:\-]\s*(?<value>[^\r\n|]+)";

            var match = Regex.Match(text, pattern);

            if (match.Success)
            {
                var value = match.Groups["value"].Value.Trim();

                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }
        }

        return null;
    }

    private static DateTime? FindDate(
        string text,
        params string[] labels)
    {
        var value = FindValue(text, labels);

        if (string.IsNullOrWhiteSpace(value))
            return null;

        string[] formats =
        {
            "dd/MM/yyyy",
            "d/M/yyyy",
            "dd-MM-yyyy",
            "d-M-yyyy",
            "yyyy-MM-dd",
            "MM/dd/yyyy",
            "dd MMM yyyy",
            "d MMM yyyy",
            "dd-MMM-yyyy"
        };

        if (DateTime.TryParseExact(
            value,
            formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date))
        {
            return date.Date;
        }

        return DateTime.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date)
            ? date.Date
            : null;
    }

    private static decimal? FindAmount(
        string text,
        params string[] labels)
    {
        var value = FindValue(text, labels);

        if (string.IsNullOrWhiteSpace(value))
            return null;

        value = value.Replace(",", "")
            .Replace("₹", "")
            .Replace("INR", "",
                StringComparison.OrdinalIgnoreCase)
            .Trim();

        var match = Regex.Match(value, @"-?\d+(\.\d{1,2})?");

        if (!match.Success)
            return null;

        return decimal.TryParse(
            match.Value,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var amount)
            ? amount
            : null;
    }
}
