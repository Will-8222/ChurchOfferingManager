
using ChurchOfferingManager.Data;
using ChurchOfferingManager.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Pages;

public class MonthlyReportsModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public MonthlyReportsModel(ApplicationDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public int Year { get; set; } = DateTime.Today.Year;

    [BindProperty(SupportsGet = true)]
    public int Month { get; set; } = DateTime.Today.Month;

    public string MonthName { get; set; } = "";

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
        if (Month < 1 || Month > 12 || Year < 2000 || Year > 2100)
        {
            return BadRequest();
        }

        MonthName = new DateTime(Year, Month, 1).ToString("MMMM yyyy");

        var startDate = new DateTime(Year, Month, 1);
        var endDate = startDate.AddMonths(1);

        var entries = await _db.OfferingEntries
            .AsNoTracking()
            .Where(e => e.OfferingDate >= startDate &&
                        e.OfferingDate < endDate)
            .ToListAsync();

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
}

public class WeeklyOfferingRow
{
    public int WeekNumber { get; set; }
    public decimal SundayMorning { get; set; }
    public decimal SundayNight { get; set; }
    public decimal Wednesday { get; set; }

    public decimal SundayTotal => SundayMorning + SundayNight;
}
