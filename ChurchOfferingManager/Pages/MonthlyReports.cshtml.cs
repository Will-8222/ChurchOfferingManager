
using ChurchOfferingManager.Data;
using ChurchOfferingManager.Models;
using ChurchOfferingManager.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ClosedXML.Excel;

namespace ChurchOfferingManager.Pages;

public class MonthlyReportsModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _environment;

    public MonthlyReportsModel(
        ApplicationDbContext db,
        IWebHostEnvironment environment)
    {
        _db = db;
        _environment = environment;
    }

    [BindProperty(SupportsGet = true)]

    public List<int> AvailableYears { get; set; } = new();

    [BindProperty(Name = "Year", SupportsGet = true)]
    public int Year { get; set; } = DateTime.Today.Year;

    [BindProperty(SupportsGet = true)]
    public int Month { get; set; } = DateTime.Today.Month;

    [BindProperty(SupportsGet = true)]
    public string Category { get; set; } = "All";

    public string MonthName { get; set; } = "";

    public ReportBranding Branding { get; private set; } = new(null, null, null);
    private ChurchSettings? Settings { get; set; }
    public bool EnableLoanOffering => Settings?.EnableLoanOffering != false;
    public bool EnableSchoolOffering => Settings?.EnableSchoolOffering != false;
    private bool ShowLoan => EnableLoanOffering && (Category is "All" or "Loan");
    private bool ShowSchool => EnableSchoolOffering && (Category is "All" or "School");
    private bool ShowSpecial => Category is "All" or "Special";
    private bool ShowWeekly => Category is "All" or "SundayMorning" or "SundayNight" or "Wednesday";

    public List<WeeklyOfferingRow> WeeklyRows { get; set; } = new();

    public decimal SundayMorningTotal { get; set; }
    public decimal SundayNightTotal { get; set; }
    public decimal SundayTotal { get; set; }
    public decimal WednesdayTotal { get; set; }
    public decimal LoanTotal { get; set; }
    public decimal SchoolTotal { get; set; }
    public decimal SpecialTotal { get; set; }
    public decimal MonthlyGrandTotal { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        AvailableYears = await _db.OfferingEntries
    .AsNoTracking()
    .Select(e => e.OfferingDate.Year)
    .Distinct()
    .OrderByDescending(year => year)
    .ToListAsync();

        if (Month < 1 || Month > 12 || Year < 2000 || Year > 2100)
        {
            return BadRequest();
        }

        var supportedCategories = new[]
        {
            "All", "SundayMorning", "SundayNight", "Wednesday", "Loan", "School", "Special"
        };
        if (!supportedCategories.Contains(Category, StringComparer.Ordinal))
        {
            return BadRequest();
        }

        Settings = await _db.ChurchSettings.AsNoTracking().FirstOrDefaultAsync();
        if ((Category == "Loan" && !EnableLoanOffering) ||
            (Category == "School" && !EnableSchoolOffering))
        {
            Category = "All";
        }

        MonthName = new DateTime(Year, Month, 1).ToString("MMMM yyyy");
        Branding = await ReportBranding.LoadAsync(_db, _environment);

        var startDate = new DateTime(Year, Month, 1);
        var endDate = startDate.AddMonths(1);

        var entriesQuery = _db.OfferingEntries
            .AsNoTracking()
            .Where(e => e.OfferingDate >= startDate &&
                        e.OfferingDate < endDate);

        if (!EnableLoanOffering)
            entriesQuery = entriesQuery.Where(e => e.OfferingType != "Loan");
        if (!EnableSchoolOffering)
            entriesQuery = entriesQuery.Where(e => e.OfferingType != "School");
        if (Category != "All")
        {
            entriesQuery = entriesQuery.Where(e => e.OfferingType == Category);
        }

        var entries = await entriesQuery.ToListAsync();

        WeeklyRows = Enumerable.Range(1, 5)
            .Select(week => new WeeklyOfferingRow
            {
                WeekNumber = week,
                SundayMorning = entries
                    .Where(e => e.WeekNumber == week &&
                                e.OfferingType == "SundayMorning")
                    .Sum(e => e.Amount),
                SundayNight = entries
                    .Where(e => e.WeekNumber == week &&
                                e.OfferingType == "SundayNight")
                    .Sum(e => e.Amount),
                Wednesday = entries
                    .Where(e => e.WeekNumber == week &&
                                e.OfferingType == "Wednesday")
                    .Sum(e => e.Amount)
            })
            .ToList();

        SundayMorningTotal = WeeklyRows.Sum(r => r.SundayMorning);
        SundayNightTotal = WeeklyRows.Sum(r => r.SundayNight);
        SundayTotal = SundayMorningTotal + SundayNightTotal;
        WednesdayTotal = WeeklyRows.Sum(r => r.Wednesday);

        LoanTotal = entries
            .Where(e => e.OfferingType == "Loan")
            .Sum(e => e.Amount);

        SchoolTotal = entries
            .Where(e => e.OfferingType == "School")
            .Sum(e => e.Amount);

        SpecialTotal = entries
            .Where(e => e.OfferingType == "Special")
            .Sum(e => e.Amount);

        MonthlyGrandTotal =
            SundayTotal + WednesdayTotal + LoanTotal + SchoolTotal + SpecialTotal;

        return Page();
    }


    private List<(string Heading, Func<WeeklyOfferingRow, decimal> Value, decimal Total)> GetWeeklyColumns()
    {
        var columns = new List<(string, Func<WeeklyOfferingRow, decimal>, decimal)>();
        if (Category is "All" or "SundayMorning")
            columns.Add(("Sunday AM", row => row.SundayMorning, SundayMorningTotal));
        if (Category is "All" or "SundayNight")
            columns.Add(("Sunday PM", row => row.SundayNight, SundayNightTotal));
        if (Category is "All" or "SundayMorning" or "SundayNight")
            columns.Add(("Sunday Total", row => row.SundayTotal, SundayTotal));
        if (Category is "All" or "Wednesday")
            columns.Add(("Wednesday", row => row.Wednesday, WednesdayTotal));
        return columns;
    }

    public async Task<IActionResult> OnGetExportPdfAsync()
    {
        var result = await OnGetAsync();

        if (result is not PageResult)
            return result;

        var weeklyColumns = GetWeeklyColumns();
        QuestPDF.Settings.License = LicenseType.Community;

        byte[]? logoBytes = Branding.LogoPath != null
            ? await System.IO.File.ReadAllBytesAsync(Branding.LogoPath)
            : null;

        var pdf = Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(header =>
                {
                    if (logoBytes != null)
                    {
                        header.Item()
                            .AlignCenter()
                            .Height(65)
                            .Image(logoBytes)
                            .FitArea();
                    }

                    if (Branding.ChurchName != null)
                    {
                        header.Item().AlignCenter().Text(Branding.ChurchName)
                            .FontSize(16)
                            .Bold();
                    }

                    header.Item()
                        .Text($"Monthly Offering Report - {MonthName} - {Category}")
                        .FontSize(20)
                        .Bold();

                    header.Item()
                        .PaddingBottom(10)
                        .LineHorizontal(1);
                });

                page.Content().Column(column =>
                {
                    if (ShowWeekly)
                    {
                        column.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(2);
                                foreach (var _ in weeklyColumns)
                                    columns.RelativeColumn();
                            });

                            table.Header(header =>
                            {
                                header.Cell().Text("Week").Bold();
                                foreach (var item in weeklyColumns)
                                    header.Cell().AlignRight().Text(item.Heading).Bold();
                            });

                            foreach (var row in WeeklyRows)
                            {
                                table.Cell().Text($"Week {row.WeekNumber}");
                                foreach (var item in weeklyColumns)
                                    table.Cell().AlignRight().Text(item.Value(row).ToString("C"));
                            }

                            table.Cell().Text("Monthly Total").Bold();
                            foreach (var item in weeklyColumns)
                                table.Cell().AlignRight().Text(item.Total.ToString("C")).Bold();
                        });
                    }

                    if (ShowLoan || ShowSchool || ShowSpecial)
                    {
                        column.Item().PaddingTop(25).Text("Additional Offerings").FontSize(14).Bold();
                        if (ShowLoan)
                            column.Item().PaddingTop(8).Text($"Loan / Principal: {LoanTotal:C}");
                        if (ShowSchool)
                            column.Item().PaddingTop(8).Text($"School Offering: {SchoolTotal:C}");
                        if (ShowSpecial)
                            column.Item().PaddingTop(8).Text($"Special / Other: {SpecialTotal:C}");
                    }

                    column.Item()
                        .PaddingTop(15)
                        .BorderTop(1)
                        .PaddingTop(10)
                        .Text($"MONTHLY GRAND TOTAL: {MonthlyGrandTotal:C}")
                        .FontSize(16)
                        .Bold();
                });

                page.Footer().AlignCenter().Text(
                    $"Generated {DateTime.Now:g} - Church Offering Manager");
            });
        }).GeneratePdf();

        return File(
            pdf,
            "application/pdf",
            $"Monthly_Report_{Year}_{Month:00}.pdf");
    }


    public async Task<IActionResult> OnGetExportExcelAsync()
    {
        var result = await OnGetAsync();

        if (result is not PageResult)
            return result;

        var weeklyColumns = GetWeeklyColumns();
        string churchName = string.IsNullOrWhiteSpace(Settings?.ChurchName)
            ? "Church"
            : Settings.ChurchName.Trim();

        using var workbook = new XLWorkbook();

        var worksheet = workbook.Worksheets.Add("Monthly Report");

        // Report heading
        if (Settings?.ShowBranding != false)
        {
            worksheet.Cell("A1").Value = $"{churchName} Offering Manager";
            worksheet.Range("A1:E1").Merge();
            worksheet.Cell("A1").Style.Font.Bold = true;
            worksheet.Cell("A1").Style.Font.FontSize = 16;
        }

        worksheet.Cell("A2").Value = $"Monthly Offering Report - {MonthName}";
        worksheet.Range("A2:E2").Merge();
        worksheet.Cell("A2").Style.Font.Bold = true;
        worksheet.Cell("A2").Style.Font.FontSize = 14;

        int rowNumber = 4;
        if (ShowWeekly)
        {
            worksheet.Cell(rowNumber, 1).Value = "Week";
            for (int i = 0; i < weeklyColumns.Count; i++)
                worksheet.Cell(rowNumber, i + 2).Value = weeklyColumns[i].Heading;

            var headingRange = worksheet.Range(rowNumber, 1, rowNumber, weeklyColumns.Count + 1);
            headingRange.Style.Font.Bold = true;
            headingRange.Style.Fill.BackgroundColor = XLColor.LightGray;
            rowNumber++;

            foreach (var row in WeeklyRows)
            {
                worksheet.Cell(rowNumber, 1).Value = $"Week {row.WeekNumber}";
                for (int i = 0; i < weeklyColumns.Count; i++)
                    worksheet.Cell(rowNumber, i + 2).Value = weeklyColumns[i].Value(row);
                rowNumber++;
            }

            worksheet.Cell(rowNumber, 1).Value = "Monthly Total";
            for (int i = 0; i < weeklyColumns.Count; i++)
                worksheet.Cell(rowNumber, i + 2).Value = weeklyColumns[i].Total;

            var totalsRange = worksheet.Range(rowNumber, 1, rowNumber, weeklyColumns.Count + 1);
            totalsRange.Style.Font.Bold = true;
            totalsRange.Style.Fill.BackgroundColor = XLColor.LightGray;
            worksheet.Range(5, 2, rowNumber, weeklyColumns.Count + 1).Style.NumberFormat.Format = "$#,##0.00";
            rowNumber += 2;
        }

        if (ShowLoan || ShowSchool || ShowSpecial)
        {
            worksheet.Cell(rowNumber, 1).Value = "Additional Offerings";
            worksheet.Cell(rowNumber, 1).Style.Font.Bold = true;
            rowNumber++;
            if (ShowLoan)
            {
                worksheet.Cell(rowNumber, 1).Value = "Loan / Principal";
                worksheet.Cell(rowNumber, 2).Value = LoanTotal;
                worksheet.Cell(rowNumber, 2).Style.NumberFormat.Format = "$#,##0.00";
                rowNumber++;
            }
            if (ShowSchool)
            {
                worksheet.Cell(rowNumber, 1).Value = "School Offering";
                worksheet.Cell(rowNumber, 2).Value = SchoolTotal;
                worksheet.Cell(rowNumber, 2).Style.NumberFormat.Format = "$#,##0.00";
                rowNumber++;
            }
            if (ShowSpecial)
            {
                worksheet.Cell(rowNumber, 1).Value = "Special / Other";
                worksheet.Cell(rowNumber, 2).Value = SpecialTotal;
                worksheet.Cell(rowNumber, 2).Style.NumberFormat.Format = "$#,##0.00";
                rowNumber++;
            }
        }

        worksheet.Cell(rowNumber, 1).Value = "Monthly Grand Total";
        worksheet.Cell(rowNumber, 2).Value = MonthlyGrandTotal;
        worksheet.Cell(rowNumber, 1).Style.Font.Bold = true;
        worksheet.Cell(rowNumber, 2).Style.Font.Bold = true;
        worksheet.Cell(rowNumber, 2).Style.NumberFormat.Format = "$#,##0.00";

        // Final formatting
        worksheet.Columns().AdjustToContents();
        worksheet.Column(1).Width = Math.Max(worksheet.Column(1).Width, 22);
        worksheet.SheetView.FreezeRows(ShowWeekly ? 4 : 3);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        return File(
            stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Monthly_Report_{Year}_{Month:00}.xlsx");
    }



}

public class WeeklyOfferingRow
{
    public int WeekNumber { get; set; }
    public decimal SundayMorning { get; set; }
    public decimal SundayNight { get; set; }
    public decimal Wednesday { get; set; }

    public decimal SundayTotal => SundayMorning + SundayNight;
}
