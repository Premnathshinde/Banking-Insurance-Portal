
using ClosedXML.Excel;

namespace BankingInsurance.Api.Services;

public sealed class PolicyExcelExtractor
{
    public string ExtractText(string filePath)
    {
        using var workbook = new XLWorkbook(filePath);

        var builder = new System.Text.StringBuilder();

        foreach (var worksheet in workbook.Worksheets)
        {
            builder.AppendLine($"WORKSHEET: {worksheet.Name}");

            var usedRange = worksheet.RangeUsed();

            if (usedRange is null)
                continue;

            foreach (var row in usedRange.Rows())
            {
                var values = row.Cells()
                    .Select(cell => cell.GetFormattedString().Trim())
                    .ToArray();

                builder.AppendLine(string.Join(" | ", values));
            }
        }

        return builder.ToString();
    }
}
