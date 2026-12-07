
using ChurchOfferingManager.Data;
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

    public List<WeeklyOfferingRow> WeeklyRows { get; set; } = new();

    public decimal SundayMorningTotal { get; set; }
    public decimal SundayNightTotal { get; set; }
    public decimal SundayTotal { get; set; }
    public decimal WednesdayTotal { get; set; }
    public decimal LoanTotal { get; set; }
    public decimal SchoolTotal { get; set; }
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
            "All", "SundayMorning", "SundayNight", "Wednesday", "Loan", "School"
        };
        if (!supportedCategories.Contains(Category, StringComparer.Ordinal))
        {
            return BadRequest();
        }

        MonthName = new DateTime(Year, Month, 1).ToString("MMMM yyyy");
        Branding = await ReportBranding.LoadAsync(_db, _environment);

        var startDate = new DateTime(Year, Month, 1);
        var endDate = startDate.AddMonths(1);

        var entriesQuery = _db.OfferingEntries
            .AsNoTracking()
            .Where(e => e.OfferingDate >= startDate &&
                        e.OfferingDate < endDate);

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

        MonthlyGrandTotal =
            SundayTotal + WednesdayTotal + LoanTotal + SchoolTotal;

        return Page();
    }


    public async Task<IActionResult> OnGetExportPdfAsync()
    {
        // Load the same report data used by the Monthly Reports page.
        var result = await OnGetAsync();

        if (result is not PageResult)
            return result;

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
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(2);
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });

                        table.Header(header =>
                        {
                            header.Cell().Text("Week").Bold();
                            header.Cell().AlignRight().Text("Sunday AM").Bold();
                            header.Cell().AlignRight().Text("Sunday PM").Bold();
                            header.Cell().AlignRight().Text("Sunday Total").Bold();
                            header.Cell().AlignRight().Text("Wednesday").Bold();
                        });

                        foreach (var row in WeeklyRows)
                        {
                            table.Cell().Text($"Week {row.WeekNumber}");
                            table.Cell().AlignRight().Text(row.SundayMorning.ToString("C"));
                            table.Cell().AlignRight().Text(row.SundayNight.ToString("C"));
                            table.Cell().AlignRight().Text(row.SundayTotal.ToString("C"));
                            table.Cell().AlignRight().Text(row.Wednesday.ToString("C"));
                        }

                        table.Cell().Text("Monthly Total").Bold();
                        table.Cell().AlignRight().Text(SundayMorningTotal.ToString("C")).Bold();
                        table.Cell().AlignRight().Text(SundayNightTotal.ToString("C")).Bold();
                        table.Cell().AlignRight().Text(SundayTotal.ToString("C")).Bold();
                        table.Cell().AlignRight().Text(WednesdayTotal.ToString("C")).Bold();
                    });

                    column.Item().PaddingTop(25).Text("Additional Offerings").FontSize(14).Bold();

                    column.Item().PaddingTop(8).Text($"Loan / Principal: {LoanTotal:C}");
                    column.Item().Text($"School Offering: {SchoolTotal:C}");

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

        var churchSettings = await _db.ChurchSettings
            .AsNoTracking()
            .FirstOrDefaultAsync();

        string churchName = string.IsNullOrWhiteSpace(churchSettings?.ChurchName)
            ? "Church"
            : churchSettings.ChurchName.Trim();

        using var workbook = new XLWorkbook();

        var worksheet = workbook.Worksheets.Add("Monthly Report");

        // Report heading
        if (churchSettings?.ShowBranding != false)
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

        // Column headings
        worksheet.Cell("A4").Value = "Week";
        worksheet.Cell("B4").Value = "Sunday AM";
        worksheet.Cell("C4").Value = "Sunday PM";
        worksheet.Cell("D4").Value = "Sunday Total";
        worksheet.Cell("E4").Value = "Wednesday";

        worksheet.Range("A4:E4").Style.Font.Bold = true;
        worksheet.Range("A4:E4").Style.Fill.BackgroundColor = XLColor.LightGray;

        // Weekly data
        int rowNumber = 5;

        foreach (var row in WeeklyRows)
        {
            worksheet.Cell(rowNumber, 1).Value = $"Week {row.WeekNumber}";
            worksheet.Cell(rowNumber, 2).Value = row.SundayMorning;
            worksheet.Cell(rowNumber, 3).Value = row.SundayNight;
            worksheet.Cell(rowNumber, 4).Value = row.SundayTotal;
            worksheet.Cell(rowNumber, 5).Value = row.Wednesday;

            rowNumber++;
        }

        // Monthly totals
        worksheet.Cell(rowNumber, 1).Value = "Monthly Total";
        worksheet.Cell(rowNumber, 2).Value = SundayMorningTotal;
        worksheet.Cell(rowNumber, 3).Value = SundayNightTotal;
        worksheet.Cell(rowNumber, 4).Value = SundayTotal;
        worksheet.Cell(rowNumber, 5).Value = WednesdayTotal;

        worksheet.Range(rowNumber, 1, rowNumber, 5).Style.Font.Bold = true;
        worksheet.Range(rowNumber, 1, rowNumber, 5).Style.Fill.BackgroundColor = XLColor.LightGray;

        // Additional offerings
        int additionalRow = rowNumber + 2;

        worksheet.Cell(additionalRow, 1).Value = "Additional Offerings";
        worksheet.Cell(additionalRow, 1).Style.Font.Bold = true;

        worksheet.Cell(additionalRow + 1, 1).Value = "Loan / Principal";
        worksheet.Cell(additionalRow + 1, 2).Value = LoanTotal;

        worksheet.Cell(additionalRow + 2, 1).Value = "School Offering";
        worksheet.Cell(additionalRow + 2, 2).Value = SchoolTotal;

        worksheet.Cell(additionalRow + 3, 1).Value = "Monthly Grand Total";
        worksheet.Cell(additionalRow + 3, 2).Value = MonthlyGrandTotal;

        worksheet.Cell(additionalRow + 3, 1).Style.Font.Bold = true;
        worksheet.Cell(additionalRow + 3, 2).Style.Font.Bold = true;

        // Currency formatting
        worksheet.Range(5, 2, rowNumber, 5).Style.NumberFormat.Format = "$#,##0.00";

        worksheet.Range(
            additionalRow + 1, 2,
            additionalRow + 3, 2).Style.NumberFormat.Format = "$#,##0.00";

        // Final formatting
        worksheet.Columns().AdjustToContents();
        worksheet.Column(1).Width = Math.Max(worksheet.Column(1).Width, 22);
        worksheet.SheetView.FreezeRows(4);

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
