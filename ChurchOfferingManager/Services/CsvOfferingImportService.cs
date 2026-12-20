using System.Globalization;
using System.Text;
using ChurchOfferingManager.Models;
using Microsoft.VisualBasic.FileIO;

namespace ChurchOfferingManager.Services;

public static class CsvOfferingImportService
{
    public const int MaximumRows = 200;
    public const int MaximumFileBytes = 1024 * 1024;
    public const string Template = "Date,OfferingType,Amount,Notes\r\n";

    public static List<ExcelOfferingImportRow> ReadOfferings(Stream stream)
    {
        using var parser = new TextFieldParser(stream, new UTF8Encoding(false, true))
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = true
        };
        parser.SetDelimiters(",");

        try
        {
            var header = parser.ReadFields();
            if (header == null || (header.Length != 3 && header.Length != 4) ||
                !header[0].Equals("Date", StringComparison.OrdinalIgnoreCase) ||
                !header[1].Equals("OfferingType", StringComparison.OrdinalIgnoreCase) ||
                !header[2].Equals("Amount", StringComparison.OrdinalIgnoreCase) ||
                (header.Length == 4 && !header[3].Equals("Notes", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("The CSV header must be Date,OfferingType,Amount with an optional Notes column, in that order. Download the template for an example.");

            var rows = new List<ExcelOfferingImportRow>();
            while (!parser.EndOfData)
            {
                long line = parser.LineNumber;
                var fields = parser.ReadFields();
                if (fields == null || fields.Length != header.Length)
                    throw new InvalidDataException($"Line {line}: expected {header.Length} fields to match the header.");
                if (!DateTime.TryParseExact(fields[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) || date.Year < 2000 || date.Year > 2100)
                    throw new InvalidDataException($"Line {line}: date must use YYYY-MM-DD and be between 2000 and 2100.");

                var type = fields[1] switch
                {
                    var value when value.Equals("SundayMorning", StringComparison.OrdinalIgnoreCase) => "SundayMorning",
                    var value when value.Equals("SundayNight", StringComparison.OrdinalIgnoreCase) => "SundayNight",
                    var value when value.Equals("Wednesday", StringComparison.OrdinalIgnoreCase) => "Wednesday",
                    var value when value.Equals("Loan", StringComparison.OrdinalIgnoreCase) => "Loan",
                    var value when value.Equals("School", StringComparison.OrdinalIgnoreCase) => "School",
                    var value when value.Equals("Special", StringComparison.OrdinalIgnoreCase) => "Special",
                    _ => throw new InvalidDataException($"Line {line}: unrecognized offering type.")
                };
                if ((type is "SundayMorning" or "SundayNight") && date.DayOfWeek != DayOfWeek.Sunday)
                    throw new InvalidDataException($"Line {line}: Sunday offerings require a Sunday date.");
                if (type == "Wednesday" && date.DayOfWeek != DayOfWeek.Wednesday)
                    throw new InvalidDataException($"Line {line}: Wednesday offerings require a Wednesday date.");
                var decimalPoint = fields[2].IndexOf('.');
                if (!decimal.TryParse(fields[2], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) || amount <= 0 ||
                    (decimalPoint >= 0 && fields[2].Length - decimalPoint - 1 > 2))
                    throw new InvalidDataException($"Line {line}: amount must be positive, use a decimal point, and have at most two decimal places.");
                if (rows.Count == MaximumRows)
                    throw new InvalidDataException($"The CSV may contain at most {MaximumRows} offerings. Split larger files into batches.");

                rows.Add(new ExcelOfferingImportRow
                {
                    OfferingDate = date,
                    OfferingType = type,
                    Amount = amount,
                    Notes = fields.Length == 4 && !string.IsNullOrWhiteSpace(fields[3]) ? fields[3] : null
                });
            }

            if (rows.Count == 0)
                throw new InvalidDataException("The CSV contains no offering rows.");
            return rows;
        }
        catch (MalformedLineException exception)
        {
            throw new InvalidDataException($"The CSV has invalid quoting near line {exception.LineNumber}.", exception);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException("The CSV must be encoded as UTF-8.", exception);
        }
    }
}
