
using ChurchOfferingManager.Data;
using ChurchOfferingManager.Models;
using ChurchOfferingManager.Services;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ChurchOfferingManager.Pages;

public class AnnualSummaryModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _environment;

    public AnnualSummaryModel(
    ApplicationDbContext db,
    IWebHostEnvironment environment)
    {
        _db = db;
        _environment = environment;
    }

    [BindProperty(SupportsGet = true)]
    public int Year { get; set; } = DateTime.Today.Year;

    [BindProperty(SupportsGet = true)]
    public string Category { get; set; } = "All";

    public List<int> AvailableYears { get; set; } = new();

    public ReportBranding Branding { get; private set; } = new(null, null, null);
    public ChurchSettings? Settings { get; private set; }
    public bool ShowSchool => Settings?.EnableSchoolOffering != false;
    public bool ShowLoan => Settings?.EnableLoanOffering != false;

    public List<MonthlySummaryRow> MonthlyRows { get; set; } = new();

    public decimal MissionTotal { get; set; }
    public decimal NormalOfferingTotal { get; set; }
    public decimal SchoolTotal { get; set; }
    public decimal PrincipalTotal { get; set; }
    public decimal SpecialTotal { get; set; }
    public decimal AllOfferingsTotal { get; set; }

    public string CategoryDisplayName => Category switch
    {
        "Sunday" => "Normal Offerings (Sunday)",
        "Wednesday" => "Missions (Wednesday)",
        "School" => "School",
        "Loan" => "Principal / Loan",
        "Special" => "Special / Other",
        _ => "All Categories"
    };

    public async Task<IActionResult> OnGetExportPdfAsync()
    {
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
                page.Size(PageSizes.A4.Landscape());
                page.Margin(30);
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
                        header.Item()
                            .AlignCenter()
                            .Text(Branding.ChurchName)
                            .FontSize(16)
                            .Bold();
                    }

                    header.Item()
                        .AlignCenter()
                        .Text($"YEARLY OFFERING REPORT - {CategoryDisplayName}")
                        .FontSize(20)
                        .Bold();

                    header.Item()
                        .AlignCenter()
                        .Text(Year.ToString())
                        .FontSize(14);

                    header.Item()
                        .PaddingBottom(15)
                        .LineHorizontal(1);
                });

                page.Content().Column(column =>
                {
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(1.5f);
                            if (Category is "All" or "Sunday") columns.RelativeColumn();
                            if (Category is "All" or "Wednesday") columns.RelativeColumn();
                            if (ShowSchool && (Category is "All" or "School")) columns.RelativeColumn();
                            if (ShowLoan && (Category is "All" or "Loan")) columns.RelativeColumn();
                            if (Category is "All" or "Special") columns.RelativeColumn();
                            columns.RelativeColumn();
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderStyle).Text("Month");
                            if (Category is "All" or "Sunday") header.Cell().Element(HeaderStyle).AlignRight().Text("Normal Offerings");
                            if (Category is "All" or "Wednesday") header.Cell().Element(HeaderStyle).AlignRight().Text("Missions");
                            if (ShowSchool && (Category is "All" or "School")) header.Cell().Element(HeaderStyle).AlignRight().Text("School");
                            if (ShowLoan && (Category is "All" or "Loan")) header.Cell().Element(HeaderStyle).AlignRight().Text("Principal");
                            if (Category is "All" or "Special") header.Cell().Element(HeaderStyle).AlignRight().Text("Special / Other");
                            header.Cell().Element(HeaderStyle).AlignRight().Text("Monthly Total");
                        });

                        foreach (var row in MonthlyRows)
                        {
                            table.Cell().Element(CellStyle).Text(row.MonthName);
                            if (Category is "All" or "Sunday") table.Cell().Element(CellStyle).AlignRight().Text(row.NormalOfferings.ToString("C"));
                            if (Category is "All" or "Wednesday") table.Cell().Element(CellStyle).AlignRight().Text(row.Missions.ToString("C"));
                            if (ShowSchool && (Category is "All" or "School")) table.Cell().Element(CellStyle).AlignRight().Text(row.School.ToString("C"));
                            if (ShowLoan && (Category is "All" or "Loan")) table.Cell().Element(CellStyle).AlignRight().Text(row.Principal.ToString("C"));
                            if (Category is "All" or "Special") table.Cell().Element(CellStyle).AlignRight().Text(row.Special.ToString("C"));
                            table.Cell().Element(CellStyle).AlignRight().Text(row.MonthlyTotal.ToString("C"));
                        }

                        table.Cell().Element(TotalStyle).Text("YEARLY TOTAL");
                        if (Category is "All" or "Sunday") table.Cell().Element(TotalStyle).AlignRight().Text(NormalOfferingTotal.ToString("C"));
                        if (Category is "All" or "Wednesday") table.Cell().Element(TotalStyle).AlignRight().Text(MissionTotal.ToString("C"));
                        if (ShowSchool && (Category is "All" or "School")) table.Cell().Element(TotalStyle).AlignRight().Text(SchoolTotal.ToString("C"));
                        if (ShowLoan && (Category is "All" or "Loan")) table.Cell().Element(TotalStyle).AlignRight().Text(PrincipalTotal.ToString("C"));
                        if (Category is "All" or "Special") table.Cell().Element(TotalStyle).AlignRight().Text(SpecialTotal.ToString("C"));
                        table.Cell().Element(TotalStyle).AlignRight().Text(AllOfferingsTotal.ToString("C"));
                    });
                });

                page.Footer()
                    .AlignCenter()
                    .Text($"Yearly Report - {Year}")
                    .FontSize(9);
            });
        })
        .GeneratePdf();

        return File(
            pdf,
            "application/pdf",
            $"Yearly_Report_{Year}.pdf");
    }

    static QuestPDF.Infrastructure.IContainer HeaderStyle(
        QuestPDF.Infrastructure.IContainer container)
    {
        return container
            .Background(Colors.Grey.Lighten2)
            .Padding(6)
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Medium)
            .DefaultTextStyle(x => x.Bold());
    }

    static QuestPDF.Infrastructure.IContainer CellStyle(
        QuestPDF.Infrastructure.IContainer container)
    {
        return container
            .BorderBottom(0.5f)
            .BorderColor(Colors.Grey.Lighten2)
            .Padding(6);
    }

    static QuestPDF.Infrastructure.IContainer TotalStyle(
        QuestPDF.Infrastructure.IContainer container)
    {
        return container
            .Background(Colors.Grey.Lighten3)
            .Padding(6)
            .DefaultTextStyle(x => x.Bold());
    }

    public async Task<IActionResult> OnGetExportExcelAsync()
    {
        var result = await OnGetAsync();

        if (result is not PageResult)
            return result;

        string churchName = string.IsNullOrWhiteSpace(Settings?.ChurchName)
            ? "Church"
            : Settings.ChurchName.Trim();

        using var workbook = new XLWorkbook();

        var worksheet = workbook.Worksheets.Add("Yearly Report");
        int lastColumn = 2;
        if (Category is "All" or "Sunday") lastColumn++;
        if (Category is "All" or "Wednesday") lastColumn++;
        if (ShowSchool && (Category is "All" or "School")) lastColumn++;
        if (ShowLoan && (Category is "All" or "Loan")) lastColumn++;
        if (Category is "All" or "Special") lastColumn++;

        // Church branding
        if (Settings?.ShowBranding != false)
        {
            worksheet.Cell("A1").Value = $"{churchName} Offering Manager";
            worksheet.Range(1, 1, 1, lastColumn).Merge();

            worksheet.Cell("A1").Style.Font.Bold = true;
            worksheet.Cell("A1").Style.Font.FontSize = 16;
            worksheet.Cell("A1").Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;
        }

        // Report heading
        worksheet.Cell("A2").Value = $"YEARLY OFFERING REPORT - {CategoryDisplayName}";
        worksheet.Range(2, 1, 2, lastColumn).Merge();

        worksheet.Cell("A2").Style.Font.Bold = true;
        worksheet.Cell("A2").Style.Font.FontSize = 18;
        worksheet.Cell("A2").Style.Alignment.Horizontal =
            XLAlignmentHorizontalValues.Center;

        worksheet.Cell("A3").Value = Year;
        worksheet.Range(3, 1, 3, lastColumn).Merge();

        worksheet.Cell("A3").Style.Font.Bold = true;
        worksheet.Cell("A3").Style.Alignment.Horizontal =
            XLAlignmentHorizontalValues.Center;

        int columnNumber = 1;
        worksheet.Cell(4, columnNumber++).Value = "Month";
        if (Category is "All" or "Sunday") worksheet.Cell(4, columnNumber++).Value = "Normal Offerings";
        if (Category is "All" or "Wednesday") worksheet.Cell(4, columnNumber++).Value = "Missions";
        if (ShowSchool && (Category is "All" or "School")) worksheet.Cell(4, columnNumber++).Value = "School";
        if (ShowLoan && (Category is "All" or "Loan")) worksheet.Cell(4, columnNumber++).Value = "Principal";
        if (Category is "All" or "Special") worksheet.Cell(4, columnNumber++).Value = "Special / Other";
        worksheet.Cell(4, columnNumber).Value = "Monthly Total";

        var header = worksheet.Range(4, 1, 4, lastColumn);

        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.LightGray;
        header.Style.Alignment.Horizontal =
            XLAlignmentHorizontalValues.Center;

        int rowNumber = 5;

        foreach (var row in MonthlyRows)
        {
            columnNumber = 1;
            worksheet.Cell(rowNumber, columnNumber++).Value = row.MonthName;
            if (Category is "All" or "Sunday") worksheet.Cell(rowNumber, columnNumber++).Value = row.NormalOfferings;
            if (Category is "All" or "Wednesday") worksheet.Cell(rowNumber, columnNumber++).Value = row.Missions;
            if (ShowSchool && (Category is "All" or "School")) worksheet.Cell(rowNumber, columnNumber++).Value = row.School;
            if (ShowLoan && (Category is "All" or "Loan")) worksheet.Cell(rowNumber, columnNumber++).Value = row.Principal;
            if (Category is "All" or "Special") worksheet.Cell(rowNumber, columnNumber++).Value = row.Special;
            worksheet.Cell(rowNumber, columnNumber).Value = row.MonthlyTotal;

            rowNumber++;
        }

        columnNumber = 1;
        worksheet.Cell(rowNumber, columnNumber++).Value = "YEARLY TOTAL";
        if (Category is "All" or "Sunday") worksheet.Cell(rowNumber, columnNumber++).Value = NormalOfferingTotal;
        if (Category is "All" or "Wednesday") worksheet.Cell(rowNumber, columnNumber++).Value = MissionTotal;
        if (ShowSchool && (Category is "All" or "School")) worksheet.Cell(rowNumber, columnNumber++).Value = SchoolTotal;
        if (ShowLoan && (Category is "All" or "Loan")) worksheet.Cell(rowNumber, columnNumber++).Value = PrincipalTotal;
        if (Category is "All" or "Special") worksheet.Cell(rowNumber, columnNumber++).Value = SpecialTotal;
        worksheet.Cell(rowNumber, columnNumber).Value = AllOfferingsTotal;

        var totals = worksheet.Range(rowNumber, 1, rowNumber, lastColumn);

        totals.Style.Font.Bold = true;
        totals.Style.Fill.BackgroundColor = XLColor.LightGray;

        worksheet.Range(5, 2, rowNumber, lastColumn)
            .Style.NumberFormat.Format = "$#,##0.00";

        worksheet.Columns().AdjustToContents();

        worksheet.SheetView.FreezeRows(4);

        using var stream = new MemoryStream();

        workbook.SaveAs(stream);

        return File(
            stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Yearly_Report_{Year}.xlsx");
    }

    public async Task<IActionResult> OnGetAsync()
    {
        Settings = await _db.ChurchSettings.AsNoTracking().FirstOrDefaultAsync();
        Branding = await ReportBranding.LoadAsync(_db, _environment);

        if ((Category == "School" && !ShowSchool) || (Category == "Loan" && !ShowLoan))
        {
            Category = "All";
        }

        AvailableYears = await _db.OfferingEntries
            .AsNoTracking()
            .Select(e => e.OfferingDate.Year)
            .Distinct()
            .OrderByDescending(year => year)
            .ToListAsync();

        if (AvailableYears.Count == 0)
        {
            return Page();
        }

        if (!AvailableYears.Contains(Year))
        {
            Year = AvailableYears.Contains(DateTime.Today.Year)
                ? DateTime.Today.Year
                : AvailableYears[0];
        }

        var supportedCategories = new[]
        {
            "All", "Sunday", "Wednesday", "School", "Loan", "Special"
        };
        if (!supportedCategories.Contains(Category, StringComparer.Ordinal))
        {
            return BadRequest();
        }

        var entriesQuery = _db.OfferingEntries
            .AsNoTracking()
            .Where(e => e.OfferingDate.Year == Year);

        if (!ShowSchool)
            entriesQuery = entriesQuery.Where(e => e.OfferingType != "School");
        if (!ShowLoan)
            entriesQuery = entriesQuery.Where(e => e.OfferingType != "Loan");

        if (Category == "Sunday")
        {
            entriesQuery = entriesQuery.Where(e =>
                e.OfferingType == "SundayMorning" ||
                e.OfferingType == "SundayNight");
        }
        else if (Category != "All")
        {
            entriesQuery = entriesQuery.Where(e => e.OfferingType == Category);
        }

        var entries = await entriesQuery.ToListAsync();

        MonthlyRows = Enumerable.Range(1, 12)
            .Select(month =>
            {
                var monthEntries = entries
                    .Where(e => e.OfferingDate.Month == month);

                return new MonthlySummaryRow
                {
                    MonthName = new DateTime(Year, month, 1)
                        .ToString("MMMM"),

                    Missions = monthEntries
                        .Where(e => e.OfferingType == "Wednesday")
                        .Sum(e => e.Amount),

                    NormalOfferings = monthEntries
                        .Where(e =>
                            e.OfferingType == "SundayMorning" ||
                            e.OfferingType == "SundayNight")
                        .Sum(e => e.Amount),

                    School = monthEntries
                        .Where(e => e.OfferingType == "School")
                        .Sum(e => e.Amount),

                    Principal = monthEntries
                        .Where(e => e.OfferingType == "Loan")
                        .Sum(e => e.Amount),

                    Special = monthEntries
                        .Where(e => e.OfferingType == "Special")
                        .Sum(e => e.Amount)
                };
            })
            .ToList();

        MissionTotal = MonthlyRows.Sum(r => r.Missions);
        NormalOfferingTotal = MonthlyRows.Sum(r => r.NormalOfferings);
        SchoolTotal = MonthlyRows.Sum(r => r.School);
        PrincipalTotal = MonthlyRows.Sum(r => r.Principal);
        SpecialTotal = MonthlyRows.Sum(r => r.Special);

        AllOfferingsTotal =
            MissionTotal +
            NormalOfferingTotal +
            SchoolTotal +
            PrincipalTotal +
            SpecialTotal;

        return Page();
    }
}

public class MonthlySummaryRow
{
    public string MonthName { get; set; } = "";
    public decimal Missions { get; set; }
    public decimal NormalOfferings { get; set; }
    public decimal School { get; set; }
    public decimal Principal { get; set; }
    public decimal Special { get; set; }

    public decimal MonthlyTotal =>
        Missions + NormalOfferings + School + Principal + Special;
}
