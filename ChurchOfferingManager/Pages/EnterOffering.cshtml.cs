
using ChurchOfferingManager.Data;
using ChurchOfferingManager.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Pages;

public class EnterOfferingModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public EnterOfferingModel(ApplicationDbContext db)
    {
        _db = db;
    }


    [BindProperty]
    public DateTime OfferingDate { get; set; } = DateTime.Today;

    [BindProperty]
    public string OfferingType { get; set; } = "SundayMorning";

    [BindProperty]
    public decimal Amount { get; set; }

    [BindProperty]
    public string? Notes { get; set; }

    public int? ExistingEntryId { get; set; }
    public ChurchSettings? Settings { get; private set; }

    public async Task OnGetAsync()
    {
        OfferingDate = DateTime.Today;
        Settings = await _db.ChurchSettings.AsNoTracking().FirstOrDefaultAsync();
    }

    public async Task<IActionResult> OnPostQuickAsync()
    {
        OfferingDate = DateTime.Today;
        ModelState.Remove(nameof(OfferingDate));
        if (OfferingType != "Special")
        {
            Notes = null;
            ModelState.Remove(nameof(Notes));
        }

        var result = await OnPostAsync();
        if (result is PageResult)
        {
            TempData["QuickOfferingErrors"] = string.Join(" ", ModelState.Values
                .SelectMany(value => value.Errors)
                .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                    ? "Please enter a valid value."
                    : error.ErrorMessage));
            TempData["QuickOfferingType"] = OfferingType;
            TempData["QuickOfferingAmount"] = ModelState[nameof(Amount)]?.AttemptedValue;
            TempData["QuickOfferingNotes"] = Notes;
            TempData["QuickOfferingExistingId"] = ExistingEntryId;
        }
        else
        {
            TempData["QuickOfferingSuccess"] = TempData["SuccessMessage"];
            TempData.Remove("SuccessMessage");
        }

        return Redirect("/#quick-offering");
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Settings = await _db.ChurchSettings.AsNoTracking().FirstOrDefaultAsync();
        if ((OfferingType == "Loan" && Settings?.EnableLoanOffering == false) ||
            (OfferingType == "School" && Settings?.EnableSchoolOffering == false))
        {
            ModelState.AddModelError(nameof(OfferingType), "This offering type is disabled in Settings.");
        }

        if (Amount <= 0)
        {
            ModelState.AddModelError(nameof(Amount),
                "Please enter an amount greater than zero.");
        }

        if (!IsSupportedOfferingType(OfferingType))
        {
            ModelState.AddModelError(
                nameof(OfferingType),
                "Please select a valid offering type.");
        }

        bool isSundayOffering =
            OfferingType == "SundayMorning" ||
            OfferingType == "SundayNight";

        if (isSundayOffering &&
            OfferingDate.DayOfWeek != DayOfWeek.Sunday)
        {
            ModelState.AddModelError(nameof(OfferingDate),
                "Sunday offerings must use a Sunday date.");
        }

        if (OfferingType == "Wednesday" &&
            OfferingDate.DayOfWeek != DayOfWeek.Wednesday)
        {
            ModelState.AddModelError(nameof(OfferingDate),
                "Wednesday Missions must use a Wednesday date.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        if (IsSupportedOfferingType(OfferingType) && OfferingType != "Special")
        {
            var existingEntry = await _db.OfferingEntries
    .FirstOrDefaultAsync(e =>
        e.OfferingType == OfferingType &&
        (
            (OfferingType == "Loan" || OfferingType == "School")
                ? e.OfferingDate.Year == OfferingDate.Year &&
                  e.OfferingDate.Month == OfferingDate.Month
                : e.OfferingDate.Date == OfferingDate.Date
        ));

            if (existingEntry != null)
            {
                ExistingEntryId = existingEntry.Id;

                ModelState.AddModelError(string.Empty,
                    "An offering of this type has already been recorded for this date.");
            }
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        int? weekNumber = null;

        if (isSundayOffering || OfferingType == "Wednesday")
        {
            weekNumber = CalculateWeekNumber(OfferingDate);
        }

        var entry = new OfferingEntry
        {
            OfferingDate = OfferingDate,
            OfferingType = OfferingType,
            WeekNumber = weekNumber,
            Amount = Amount,
            Notes = Notes
        };

        _db.OfferingEntries.Add(entry);

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = "Offering saved successfully!";

        return RedirectToPage("/EnterOffering");
    }

    private static bool IsSupportedOfferingType(string offeringType) =>
        offeringType is "SundayMorning" or "SundayNight" or
            "Wednesday" or "Loan" or "School" or "Special";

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

        int week = 1;

        for (DateTime day = firstService.AddDays(1);
             day <= date.Date;
             day = day.AddDays(1))
        {
            if (day.DayOfWeek == DayOfWeek.Sunday)
            {
                week++;
            }
        }

        return week;
    }
}
