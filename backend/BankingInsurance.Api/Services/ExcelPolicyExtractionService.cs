using System.Globalization;
using ClosedXML.Excel;
using Microsoft.Extensions.Options;
using BankingInsurance.Api.Models;

namespace BankingInsurance.Api.Services
{
    public sealed class ExcelPolicyExtractionService
    {
        private readonly PolicySettings _settings;

        private static readonly string[] RequiredHeaders =
        {
            "PolicyNumber",
            "CustomerCode",
            "CustomerName",
            "InsuranceCompany",
            "PolicyType",
            "PolicyStartDate",
            "PolicyEndDate",
            "PremiumAmount",
            "SumInsured",
            "PolicyStatus"
        };

        public ExcelPolicyExtractionService(
            IOptions<PolicySettings> options)
        {
            _settings = options.Value;
        }

        public List<ExcelPolicyRowResult> ExtractPolicies(string filePath)
        {
            var results = new List<ExcelPolicyRowResult>();

            using var workbook = new XLWorkbook(filePath);

            var worksheet = workbook.Worksheets
                .FirstOrDefault(x => x.Name == "Policies")
                ?? throw new InvalidDataException(
                    "Worksheet 'Policies' was not found.");

            var headerRow = worksheet.Row(1);

            var headers = new Dictionary<string, int>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var cell in headerRow.CellsUsed())
            {
                var header = cell.GetString().Trim();

                if (string.IsNullOrWhiteSpace(header))
                    continue;

                if (!headers.TryAdd(header, cell.Address.ColumnNumber))
                {
                    throw new InvalidDataException(
                        $"Duplicate Excel column header: {header}");
                }
            }

            var missingHeaders = RequiredHeaders
                .Where(x => !headers.ContainsKey(x))
                .ToList();

            if (missingHeaders.Count > 0)
            {
                throw new InvalidDataException(
                    "Missing Excel columns: " +
                    string.Join(", ", missingHeaders));
            }

            var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 1;

            if (lastRow <= 1)
                throw new InvalidDataException(
                    "Excel file does not contain policy records.");

            if (lastRow - 1 > _settings.MaxExcelRows)
            {
                throw new InvalidDataException(
                    $"Maximum allowed Excel records are " +
                    $"{_settings.MaxExcelRows}.");
            }

            for (int rowNumber = 2; rowNumber <= lastRow; rowNumber++)
            {
                var row = worksheet.Row(rowNumber);

                // Ignore completely empty rows.
                if (!row.CellsUsed().Any())
                    continue;

                var policy = new PolicyExtractedData
                {
                    PolicyNumber = GetText(row, headers, "PolicyNumber"),
                    CustomerCode = GetText(row, headers, "CustomerCode"),
                    CustomerName = GetText(row, headers, "CustomerName"),
                    InsuranceCompany = GetText(row, headers, "InsuranceCompany"),
                    PolicyType = GetText(row, headers, "PolicyType"),
                    PolicyStartDate = GetDate(
                        row, headers, "PolicyStartDate"),
                    PolicyEndDate = GetDate(
                        row, headers, "PolicyEndDate"),
                    PremiumAmount = GetDecimal(
                        row, headers, "PremiumAmount"),
                    SumInsured = GetDecimal(
                        row, headers, "SumInsured"),
                    PolicyStatus = GetText(row, headers, "PolicyStatus"),
                    ExtractionConfidence = 100
                };

                results.Add(new ExcelPolicyRowResult
                {
                    RowNumber = rowNumber,
                    Policy = policy
                });
            }

            return results;
        }

        private static string? GetText(
            IXLRow row,
            Dictionary<string, int> headers,
            string columnName)
        {
            var value = row.Cell(headers[columnName]).GetString().Trim();

            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        private static DateTime? GetDate(
            IXLRow row,
            Dictionary<string, int> headers,
            string columnName)
        {
            var cell = row.Cell(headers[columnName]);

            if (cell.IsEmpty())
                return null;

            if (cell.TryGetValue<DateTime>(out var date))
                return date.Date;

            var text = cell.GetString().Trim();

            string[] formats =
            {
                "dd-MM-yyyy",
                "d-M-yyyy",
                "dd/MM/yyyy",
                "d/M/yyyy",
                "yyyy-MM-dd"
            };

            if (DateTime.TryParseExact(
                text,
                formats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out date))
            {
                return date.Date;
            }

            return null;
        }

        private static decimal? GetDecimal(
            IXLRow row,
            Dictionary<string, int> headers,
            string columnName)
        {
            var cell = row.Cell(headers[columnName]);

            if (cell.IsEmpty())
                return null;

            if (cell.TryGetValue<decimal>(out var amount))
                return amount;

            var text = cell.GetString().Trim();

            if (decimal.TryParse(
                text,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out amount))
            {
                return amount;
            }

            return null;
        }
    }

    public sealed class ExcelPolicyRowResult
    {
        public int RowNumber { get; set; }

        public PolicyExtractedData Policy { get; set; } = new();
    }
}