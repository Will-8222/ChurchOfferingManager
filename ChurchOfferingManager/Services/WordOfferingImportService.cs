
using ChurchOfferingManager.Models;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ChurchOfferingManager.Services;

public class WordOfferingImportService
{
    private static readonly XNamespace WordNamespace =
        "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    private static readonly Regex DatePattern = new(
        @"\b(?<date>\d{1,2}[-/]\d{1,2}[-/]\d{2,4})\b",
        RegexOptions.Compiled);

    private static readonly Regex OfferingPattern = new(
        @"Sunday\s+Morning|Sunday\s+Night|Sunday\s+Afternoon|Wednesday\s+Night|2\s+O['’]?\s*C?LOCK\s+SERVICE|2\s+O['’]CLOCK\s+SERVICE",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex AmountPattern = new(
        @"\$\s*(?<amount>[\d,]+(?:\.\d{1,2})?)",
        RegexOptions.Compiled);

    public List<ExcelOfferingImportRow> ReadOfferings(Stream wordFile)
    {
        var results = new List<ExcelOfferingImportRow>();

        using var archive = new ZipArchive(
            wordFile, ZipArchiveMode.Read, leaveOpen: true);

        var documentEntry = archive.GetEntry("word/document.xml");

        if (documentEntry == null)
            throw new InvalidDataException(
                "The Word document does not contain document.xml.");

        using var documentStream = documentEntry.Open();

        var document = XDocument.Load(documentStream);

        var body = document.Root?
            .Element(WordNamespace + "body");

        if (body == null)
            throw new InvalidDataException(
                "The Word document has no readable body.");

        foreach (var paragraph in body.Descendants(WordNamespace + "p"))
        {
            string text = string.Concat(
                paragraph.Descendants(WordNamespace + "t")
                    .Select(t => t.Value));

            var dateMatch = DatePattern.Match(text);

            if (!dateMatch.Success)
                continue;

            if (!TryParseOfferingDate(
                dateMatch.Groups["date"].Value,
                out DateTime offeringDate))
            {
                continue;
            }

            string offeringText = text.Substring(dateMatch.Index + dateMatch.Length);

            var offeringMatches = OfferingPattern.Matches(offeringText);

            for (int i = 0; i < offeringMatches.Count; i++)
            {
                var offeringMatch = offeringMatches[i];

                int start = offeringMatch.Index + offeringMatch.Length;

                int end = i + 1 < offeringMatches.Count
                    ? offeringMatches[i + 1].Index
                    : offeringText.Length;

                string offeringDetails =
                    offeringText.Substring(start, end - start);

                var amountMatch = AmountPattern.Match(offeringDetails);

                // Ignore zero, blank, and unknown amounts such as $?
                if (!amountMatch.Success)
                    continue;

                if (!decimal.TryParse(
                    amountMatch.Groups["amount"].Value,
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out decimal amount) || amount <= 0)
                {
                    continue;
                }

                string label = offeringMatch.Value;

                string offeringType;

                if (label.Contains("Wednesday",
                    StringComparison.OrdinalIgnoreCase))
                {
                    offeringType = "Wednesday";
                }
                else if (label.Contains("Morning",
                    StringComparison.OrdinalIgnoreCase))
                {
                    offeringType = "SundayMorning";
                }
                else
                {
                    // Sunday Night, Sunday Afternoon,
                    // and 2 O'CLOCK SERVICE.
                    offeringType = "SundayNight";
                }

                results.Add(new ExcelOfferingImportRow
                {
                    OfferingDate = offeringDate,
                    OfferingType = offeringType,
                    Amount = amount,
                    WeekNumber = null
                });
            }
        }

        return results
            .OrderBy(r => r.OfferingDate)
            .ThenBy(r => r.OfferingType)
            .ToList();
    }

    private bool TryParseOfferingDate(
        string value, out DateTime offeringDate)
    {
        string[] formats =
        {
            "M-d-yy",
            "M-d-yyyy",
            "M/d/yy",
            "M/d/yyyy"
        };

        return DateTime.TryParseExact(
            value,
            formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out offeringDate)
            && offeringDate.Year >= 2000
            && offeringDate.Year <= 2100;
    }
}
