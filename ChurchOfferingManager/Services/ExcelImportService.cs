using ClosedXML.Excel;
using ChurchOfferingManager.Models;
using System.Globalization;

namespace ChurchOfferingManager.Services;

public class ExcelImportService
{
    private static readonly string[] MonthNames =
    {
        "January", "February", "March", "April",
        "May", "June", "July", "August",
        "September", "October", "November", "December"
    };

    public List<string> GetWorksheetNames(Stream excelFile)
    {
        using var workbook = new XLWorkbook(excelFile);

        return workbook.Worksheets
            .Select(sheet => sheet.Name)
            .ToList();
    }

    public List<ExcelOfferingImportRow> ReadOfferings(
        Stream excelFile, int year)
    {
        var results = new List<ExcelOfferingImportRow>();

        using var workbook = new XLWorkbook(excelFile);

        foreach (var sheet in workbook.Worksheets)
        {
            string sheetName = sheet.Name;

            int month = Array.FindIndex(
                MonthNames,
                name => name.Equals(
                    sheetName,
                    StringComparison.OrdinalIgnoreCase)) + 1;

            // The workbook spells February as "Febuary".
            if (sheetName.Equals(
                "Febuary",
                StringComparison.OrdinalIgnoreCase))
            {
                month = 2;
            }

            // Ignore the Totals sheet and any unrelated sheets.
            if (month == 0)
                continue;

            // Read weekly offerings.
            for (int row = 3; row <= 7; row++)
            {
                int week = row - 2;

                AddOffering(
                    results, year, month, week,
                    "SundayMorning", sheet.Cell(row, 2));

                AddOffering(
                    results, year, month, week,
                    "SundayNight", sheet.Cell(row, 3));

                AddOffering(
                    results, year, month, week,
                    "Wednesday", sheet.Cell(row, 4));
            }

            // Monthly Loan Offering.
            AddMonthlyOffering(
                results, year, month,
                "Loan", sheet.Cell(10, 5));

            // School Offering.
            AddMonthlyOffering(
                results, year, month,
                "School", sheet.Cell(12, 5));
        }

        return results;
    }


    public List<ExcelOfferingImportRow> ReadMonthlyOfferings(
        Stream excelFile, int year, int month)
    {
        var results = new List<ExcelOfferingImportRow>();

        using var workbook = new XLWorkbook(excelFile);

        var sheet = workbook.Worksheet(1);

        // Weekly offerings are in rows 2 through 6.
        for (int row = 2; row <= 6; row++)
        {
            int week = row - 1;

            AddOffering(
                results, year, month, week,
                "SundayMorning", sheet.Cell(row, 2));

            AddOffering(
                results, year, month, week,
                "SundayNight", sheet.Cell(row, 3));

            AddOffering(
                results, year, month, week,
                "Wednesday", sheet.Cell(row, 4));
        }

        // Older spreadsheets use Mortgage or Loan offering in E9.
        AddMonthlyOffering(
            results, year, month,
            "Loan", sheet.Cell(9, 5));

        return results;
    }


    private void AddOffering(
        List<ExcelOfferingImportRow> results,
        int year,
        int month,
        int week,
        string offeringType,
        IXLCell cell)
    {
        if (!TryGetAmount(cell, out decimal amount))
            return;

        DateTime? offeringDate =
            FindServiceDate(year, month, week, offeringType);

        if (offeringDate == null)
            return;

        results.Add(new ExcelOfferingImportRow
        {
            OfferingDate = offeringDate.Value,
            OfferingType = offeringType,
            Amount = amount,
            WeekNumber = week
        });
    }

    private void AddMonthlyOffering(
        List<ExcelOfferingImportRow> results,
        int year,
        int month,
        string offeringType,
        IXLCell cell)
    {
        if (!TryGetAmount(cell, out decimal amount))
            return;

        results.Add(new ExcelOfferingImportRow
        {
            OfferingDate = new DateTime(year, month, 1),
            OfferingType = offeringType,
            Amount = amount,
            WeekNumber = null
        });
    }

    private bool TryGetAmount(
        IXLCell cell, out decimal amount)
    {
        amount = 0;

        if (cell.IsEmpty())
            return false;

        if (!decimal.TryParse(
            cell.GetFormattedString(),
            NumberStyles.Currency | NumberStyles.Number,
            CultureInfo.CurrentCulture,
            out amount))
        {
            return false;
        }

        // Ignore blank and zero amounts.
        return amount > 0;
    }

    private DateTime? FindServiceDate(
        int year,
        int month,
        int week,
        string offeringType)
    {
        DayOfWeek requiredDay =
            offeringType == "Wednesday"
                ? DayOfWeek.Wednesday
                : DayOfWeek.Sunday;

        int daysInMonth =
            DateTime.DaysInMonth(year, month);

        for (int day = 1; day <= daysInMonth; day++)
        {
            DateTime date = new DateTime(year, month, day);

            if (date.DayOfWeek != requiredDay)
                continue;

            if (CalculateWeekNumber(date) == week)
                return date;
        }

        return null;
    }

    private int CalculateWeekNumber(DateTime date)
    {
        DateTime firstDay = new DateTime(
            date.Year, date.Month, 1);

        int daysUntilSunday =
            ((int)DayOfWeek.Sunday -
             (int)firstDay.DayOfWeek + 7) % 7;

        DateTime firstSunday =
            firstDay.AddDays(daysUntilSunday);

        int daysUntilWednesday =
            ((int)DayOfWeek.Wednesday -
             (int)firstDay.DayOfWeek + 7) % 7;

        DateTime firstWednesday =
            firstDay.AddDays(daysUntilWednesday);

        DateTime firstService =
            firstSunday < firstWednesday
                ? firstSunday
                : firstWednesday;

        int calculatedWeek = 1;

        for (DateTime day = firstService.AddDays(1);
             day <= date.Date;
             day = day.AddDays(1))
        {
            if (day.DayOfWeek == DayOfWeek.Sunday)
            {
                calculatedWeek++;
            }
        }

        return calculatedWeek;
    }
}