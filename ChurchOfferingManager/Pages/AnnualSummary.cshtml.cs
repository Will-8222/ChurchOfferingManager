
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
    public decimal AllOfferingsTotal { get; set; }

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
                        .Text($"YEARLY OFFERING REPORT - {Category}")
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
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            if (ShowSchool) columns.RelativeColumn();
                            if (ShowLoan) columns.RelativeColumn();
                            columns.RelativeColumn();
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderStyle).Text("Month");
                            header.Cell().Element(HeaderStyle).AlignRight().Text("Missions");
                            header.Cell().Element(HeaderStyle).AlignRight().Text("Normal Offerings");
                            if (ShowSchool) header.Cell().Element(HeaderStyle).AlignRight().Text("School");
                            if (ShowLoan) header.Cell().Element(HeaderStyle).AlignRight().Text("Principal");
                            header.Cell().Element(HeaderStyle).AlignRight().Text("Monthly Total");
                        });

                        foreach (var row in MonthlyRows)
                        {
                            table.Cell().Element(CellStyle).Text(row.MonthName);
                            table.Cell().Element(CellStyle).AlignRight().Text(row.Missions.ToString("C"));
                            table.Cell().Element(CellStyle).AlignRight().Text(row.NormalOfferings.ToString("C"));
                            if (ShowSchool) table.Cell().Element(CellStyle).AlignRight().Text(row.School.ToString("C"));
                            if (ShowLoan) table.Cell().Element(CellStyle).AlignRight().Text(row.Principal.ToString("C"));
                            table.Cell().Element(CellStyle).AlignRight().Text(row.MonthlyTotal.ToString("C"));
                        }

                        table.Cell().Element(TotalStyle).Text("YEARLY TOTAL");
                        table.Cell().Element(TotalStyle).AlignRight().Text(MissionTotal.ToString("C"));
                        table.Cell().Element(TotalStyle).AlignRight().Text(NormalOfferingTotal.ToString("C"));
                        if (ShowSchool) table.Cell().Element(TotalStyle).AlignRight().Text(SchoolTotal.ToString("C"));
                        if (ShowLoan) table.Cell().Element(TotalStyle).AlignRight().Text(PrincipalTotal.ToString("C"));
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
        int lastColumn = 4 + (ShowSchool ? 1 : 0) + (ShowLoan ? 1 : 0);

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
        worksheet.Cell("A2").Value = "YEARLY OFFERING REPORT";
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
        worksheet.Cell(4, columnNumber++).Value = "Missions";
        worksheet.Cell(4, columnNumber++).Value = "Normal Offerings";
        if (ShowSchool) worksheet.Cell(4, columnNumber++).Value = "School";
        if (ShowLoan) worksheet.Cell(4, columnNumber++).Value = "Principal";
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
            worksheet.Cell(rowNumber, columnNumber++).Value = row.Missions;
            worksheet.Cell(rowNumber, columnNumber++).Value = row.NormalOfferings;
            if (ShowSchool) worksheet.Cell(rowNumber, columnNumber++).Value = row.School;
            if (ShowLoan) worksheet.Cell(rowNumber, columnNumber++).Value = row.Principal;
            worksheet.Cell(rowNumber, columnNumber).Value = row.MonthlyTotal;

            rowNumber++;
        }

        columnNumber = 1;
        worksheet.Cell(rowNumber, columnNumber++).Value = "YEARLY TOTAL";
        worksheet.Cell(rowNumber, columnNumber++).Value = MissionTotal;
        worksheet.Cell(rowNumber, columnNumber++).Value = NormalOfferingTotal;
        if (ShowSchool) worksheet.Cell(rowNumber, columnNumber++).Value = SchoolTotal;
        if (ShowLoan) worksheet.Cell(rowNumber, columnNumber++).Value = PrincipalTotal;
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
            "All", "Sunday", "Wednesday", "School", "Loan"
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
                        .Sum(e => e.Amount)
                };
            })
            .ToList();

        MissionTotal = MonthlyRows.Sum(r => r.Missions);
        NormalOfferingTotal = MonthlyRows.Sum(r => r.NormalOfferings);
        SchoolTotal = MonthlyRows.Sum(r => r.School);
        PrincipalTotal = MonthlyRows.Sum(r => r.Principal);

        AllOfferingsTotal =
            MissionTotal +
            NormalOfferingTotal +
            SchoolTotal +
            PrincipalTotal;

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

    public decimal MonthlyTotal =>
        Missions + NormalOfferings + School + Principal;
}
