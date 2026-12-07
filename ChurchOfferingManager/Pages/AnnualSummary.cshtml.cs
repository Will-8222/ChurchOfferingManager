
using ChurchOfferingManager.Data;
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
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderStyle).Text("Month");
                            header.Cell().Element(HeaderStyle).AlignRight().Text("Missions");
                            header.Cell().Element(HeaderStyle).AlignRight().Text("Normal Offerings");
                            header.Cell().Element(HeaderStyle).AlignRight().Text("School");
                            header.Cell().Element(HeaderStyle).AlignRight().Text("Principal");
                            header.Cell().Element(HeaderStyle).AlignRight().Text("Monthly Total");
                        });

                        foreach (var row in MonthlyRows)
                        {
                            table.Cell().Element(CellStyle).Text(row.MonthName);
                            table.Cell().Element(CellStyle).AlignRight().Text(row.Missions.ToString("C"));
                            table.Cell().Element(CellStyle).AlignRight().Text(row.NormalOfferings.ToString("C"));
                            table.Cell().Element(CellStyle).AlignRight().Text(row.School.ToString("C"));
                            table.Cell().Element(CellStyle).AlignRight().Text(row.Principal.ToString("C"));
                            table.Cell().Element(CellStyle).AlignRight().Text(row.MonthlyTotal.ToString("C"));
                        }

                        table.Cell().Element(TotalStyle).Text("YEARLY TOTAL");
                        table.Cell().Element(TotalStyle).AlignRight().Text(MissionTotal.ToString("C"));
                        table.Cell().Element(TotalStyle).AlignRight().Text(NormalOfferingTotal.ToString("C"));
                        table.Cell().Element(TotalStyle).AlignRight().Text(SchoolTotal.ToString("C"));
                        table.Cell().Element(TotalStyle).AlignRight().Text(PrincipalTotal.ToString("C"));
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

        var churchSettings = await _db.ChurchSettings
    .AsNoTracking()
    .FirstOrDefaultAsync();

        string churchName = string.IsNullOrWhiteSpace(churchSettings?.ChurchName)
            ? "Church"
            : churchSettings.ChurchName.Trim();

        using var workbook = new XLWorkbook();

        var worksheet = workbook.Worksheets.Add("Yearly Report");

        // Church branding
        if (churchSettings?.ShowBranding != false)
        {
            worksheet.Cell("A1").Value = $"{churchName} Offering Manager";
            worksheet.Range("A1:F1").Merge();

            worksheet.Cell("A1").Style.Font.Bold = true;
            worksheet.Cell("A1").Style.Font.FontSize = 16;
            worksheet.Cell("A1").Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;
        }

        // Report heading
        worksheet.Cell("A2").Value = "YEARLY OFFERING REPORT";
        worksheet.Range("A2:F2").Merge();

        worksheet.Cell("A2").Style.Font.Bold = true;
        worksheet.Cell("A2").Style.Font.FontSize = 18;
        worksheet.Cell("A2").Style.Alignment.Horizontal =
            XLAlignmentHorizontalValues.Center;

        worksheet.Cell("A3").Value = Year;
        worksheet.Range("A3:F3").Merge();

        worksheet.Cell("A3").Style.Font.Bold = true;
        worksheet.Cell("A3").Style.Alignment.Horizontal =
            XLAlignmentHorizontalValues.Center;

        worksheet.Cell("A4").Value = "Month";
        worksheet.Cell("B4").Value = "Missions";
        worksheet.Cell("C4").Value = "Normal Offerings";
        worksheet.Cell("D4").Value = "School";
        worksheet.Cell("E4").Value = "Principal";
        worksheet.Cell("F4").Value = "Monthly Total";

        var header = worksheet.Range("A4:F4");

        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.LightGray;
        header.Style.Alignment.Horizontal =
            XLAlignmentHorizontalValues.Center;

        int rowNumber = 5;

        foreach (var row in MonthlyRows)
        {
            worksheet.Cell(rowNumber, 1).Value = row.MonthName;
            worksheet.Cell(rowNumber, 2).Value = row.Missions;
            worksheet.Cell(rowNumber, 3).Value = row.NormalOfferings;
            worksheet.Cell(rowNumber, 4).Value = row.School;
            worksheet.Cell(rowNumber, 5).Value = row.Principal;
            worksheet.Cell(rowNumber, 6).Value = row.MonthlyTotal;

            rowNumber++;
        }

        worksheet.Cell(rowNumber, 1).Value = "YEARLY TOTAL";
        worksheet.Cell(rowNumber, 2).Value = MissionTotal;
        worksheet.Cell(rowNumber, 3).Value = NormalOfferingTotal;
        worksheet.Cell(rowNumber, 4).Value = SchoolTotal;
        worksheet.Cell(rowNumber, 5).Value = PrincipalTotal;
        worksheet.Cell(rowNumber, 6).Value = AllOfferingsTotal;

        var totals = worksheet.Range(rowNumber, 1, rowNumber, 6);

        totals.Style.Font.Bold = true;
        totals.Style.Fill.BackgroundColor = XLColor.LightGray;

        worksheet.Range(5, 2, rowNumber, 6)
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
        Branding = await ReportBranding.LoadAsync(_db, _environment);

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
