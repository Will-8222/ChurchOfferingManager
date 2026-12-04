
using ChurchOfferingManager.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Pages;

public class AnnualSummaryModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public AnnualSummaryModel(ApplicationDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public int Year { get; set; } = DateTime.Today.Year;

    public List<int> AvailableYears { get; set; } = new();

    public List<MonthlySummaryRow> MonthlyRows { get; set; } = new();

    public decimal MissionTotal { get; set; }
    public decimal NormalOfferingTotal { get; set; }
    public decimal SchoolTotal { get; set; }
    public decimal PrincipalTotal { get; set; }
    public decimal AllOfferingsTotal { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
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

        var entries = await _db.OfferingEntries
            .AsNoTracking()
            .Where(e => e.OfferingDate.Year == Year)
            .ToListAsync();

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
