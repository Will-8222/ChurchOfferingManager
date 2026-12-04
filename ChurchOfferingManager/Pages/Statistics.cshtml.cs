
using ChurchOfferingManager.Data;
using ChurchOfferingManager.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Pages;

public class StatisticsModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public StatisticsModel(ApplicationDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public int? Year { get; set; }

    public int SelectedYear { get; set; }

    public List<int> AvailableYears { get; set; } = new();

    public decimal SundayTotal { get; set; }
    public decimal WednesdayTotal { get; set; }
    public decimal LoanTotal { get; set; }
    public decimal SchoolTotal { get; set; }
    public decimal GrandTotal { get; set; }

    public List<MonthlyStatistic> MonthlyTotals { get; set; } = new();

    public List<OfferingEntry> RecentEntries { get; set; } = new();

    public async Task OnGetAsync()
    {
        AvailableYears = await _db.OfferingEntries
            .Select(e => e.OfferingDate.Year)
            .Distinct()
            .OrderByDescending(y => y)
            .ToListAsync();

        SelectedYear = Year ?? DateTime.Now.Year;

        var entries = await _db.OfferingEntries
            .Where(e => e.OfferingDate.Year == SelectedYear)
            .ToListAsync();

        SundayTotal = entries
            .Where(e => e.OfferingType == "SundayMorning" ||
                        e.OfferingType == "SundayNight")
            .Sum(e => e.Amount);

        WednesdayTotal = entries
            .Where(e => e.OfferingType == "Wednesday")
            .Sum(e => e.Amount);

        LoanTotal = entries
            .Where(e => e.OfferingType == "Loan")
            .Sum(e => e.Amount);

        SchoolTotal = entries
            .Where(e => e.OfferingType == "School")
            .Sum(e => e.Amount);

        GrandTotal = SundayTotal + WednesdayTotal +
                     LoanTotal + SchoolTotal;

        MonthlyTotals = Enumerable.Range(1, 12)
            .Select(month => new MonthlyStatistic
            {
                Month = new DateTime(SelectedYear, month, 1)
                    .ToString("MMMM"),

                Sunday = entries
                    .Where(e => e.OfferingDate.Month == month &&
                        (e.OfferingType == "SundayMorning" ||
                         e.OfferingType == "SundayNight"))
                    .Sum(e => e.Amount),

                Wednesday = entries
                    .Where(e => e.OfferingDate.Month == month &&
                        e.OfferingType == "Wednesday")
                    .Sum(e => e.Amount),

                Loan = entries
                    .Where(e => e.OfferingDate.Month == month &&
                        e.OfferingType == "Loan")
                    .Sum(e => e.Amount),

                School = entries
                    .Where(e => e.OfferingDate.Month == month &&
                        e.OfferingType == "School")
                    .Sum(e => e.Amount)
            })
            .ToList();

        RecentEntries = await _db.OfferingEntries
            .OrderByDescending(e => e.OfferingDate)
            .ThenByDescending(e => e.Id)
            .Take(10)
            .ToListAsync();
    }

    public class MonthlyStatistic
    {
        public string Month { get; set; } = string.Empty;
        public decimal Sunday { get; set; }
        public decimal Wednesday { get; set; }
        public decimal Loan { get; set; }
        public decimal School { get; set; }

        public decimal Total =>
            Sunday + Wednesday + Loan + School;
    }
}
