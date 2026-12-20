using ChurchOfferingManager.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Pages;

public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public IndexModel(ApplicationDbContext db)
    {
        _db = db;
    }

    public int CurrentYear { get; set; } = DateTime.Now.Year;
    public int CurrentMonth { get; set; } = DateTime.Now.Month;
    public string CurrentMonthName { get; set; } = DateTime.Now.ToString("MMMM");
    public bool EnableLoanOffering { get; private set; } = true;
    public bool EnableSchoolOffering { get; private set; } = true;

    // Existing annual totals
    public decimal SundayTotal { get; set; }
    public decimal WednesdayTotal { get; set; }
    public decimal LoanTotal { get; set; }
    public decimal SchoolTotal { get; set; }
    public decimal SpecialTotal { get; set; }

    // Church sign board
    public DateTime SignSundayDate { get; set; }
    public decimal SundayThisSundayTotal { get; set; }
    public decimal SundayMonthlyTotal { get; set; }
    public decimal LoanMonthlyTotal { get; set; }
    public decimal LoanYearlyTotal { get; set; }

    // Additional totals displayed below the sign
    public decimal WednesdayMonthlyTotal { get; set; }
    public decimal WednesdayYearlyTotal { get; set; }
    public decimal SchoolMonthlyTotal { get; set; }
    public decimal SchoolYearlyTotal { get; set; }

    public async Task OnGetAsync()
    {
        var today = DateTime.Today;

        // Use the upcoming Sunday, or today if today is Sunday.
        var daysUntilSunday =
            ((int)DayOfWeek.Sunday - (int)today.DayOfWeek + 7) % 7;

        SignSundayDate = today.AddDays(daysUntilSunday);

        var settings = await _db.ChurchSettings.AsNoTracking().FirstOrDefaultAsync();
        EnableLoanOffering = settings?.EnableLoanOffering ?? true;
        EnableSchoolOffering = settings?.EnableSchoolOffering ?? true;

        var entries = await _db.OfferingEntries.AsNoTracking()
            .Where(e => (EnableLoanOffering || e.OfferingType != "Loan") &&
                        (EnableSchoolOffering || e.OfferingType != "School"))
            .ToListAsync();

        var yearEntries = entries
            .Where(e => e.OfferingDate.Year == CurrentYear)
            .ToList();

        var monthEntries = entries
            .Where(e => e.OfferingDate.Year == CurrentYear &&
                        e.OfferingDate.Month == CurrentMonth)
            .ToList();

        // Existing annual dashboard totals
        SundayTotal = yearEntries
            .Where(e => e.OfferingType == "SundayMorning" ||
                        e.OfferingType == "SundayNight")
            .Sum(e => e.Amount);

        WednesdayTotal = yearEntries
            .Where(e => e.OfferingType == "Wednesday")
            .Sum(e => e.Amount);

        LoanTotal = yearEntries
            .Where(e => e.OfferingType == "Loan")
            .Sum(e => e.Amount);

        SchoolTotal = yearEntries
            .Where(e => e.OfferingType == "School")
            .Sum(e => e.Amount);

        SpecialTotal = yearEntries
            .Where(e => e.OfferingType == "Special")
            .Sum(e => e.Amount);

        // Sign: Sunday offerings for the current/upcoming Sunday
        SundayThisSundayTotal = entries
            .Where(e => e.OfferingDate.Date == SignSundayDate.Date &&
                        (e.OfferingType == "SundayMorning" ||
                         e.OfferingType == "SundayNight"))
            .Sum(e => e.Amount);

        // Sign: Sunday offerings for the current month
        SundayMonthlyTotal = monthEntries
            .Where(e => e.OfferingType == "SundayMorning" ||
                        e.OfferingType == "SundayNight")
            .Sum(e => e.Amount);

        // Sign: Church Principal
        LoanMonthlyTotal = monthEntries
            .Where(e => e.OfferingType == "Loan")
            .Sum(e => e.Amount);

        LoanYearlyTotal = LoanTotal;

        // Additional totals: Wednesday Missions
        WednesdayMonthlyTotal = monthEntries
            .Where(e => e.OfferingType == "Wednesday")
            .Sum(e => e.Amount);

        WednesdayYearlyTotal = WednesdayTotal;

        // Additional totals: School Offering
        SchoolMonthlyTotal = monthEntries
            .Where(e => e.OfferingType == "School")
            .Sum(e => e.Amount);

        SchoolYearlyTotal = SchoolTotal;
    }
}