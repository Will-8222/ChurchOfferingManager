
using ChurchOfferingManager.Data;
using ChurchOfferingManager.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Pages;

public class EditOfferingModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public EditOfferingModel(ApplicationDbContext db)
    {
        _db = db;
    }

    [BindProperty]
    public OfferingEntry Entry { get; set; } = new();

    public ChurchSettings? Settings { get; private set; }
    public string? OriginalOfferingType { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var entry = await _db.OfferingEntries.FindAsync(id);

        if (entry == null)
        {
            return NotFound();
        }

        Entry = entry;
        OriginalOfferingType = entry.OfferingType;
        Settings = await _db.ChurchSettings.AsNoTracking().FirstOrDefaultAsync();

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Settings = await _db.ChurchSettings.AsNoTracking().FirstOrDefaultAsync();
        OriginalOfferingType = await _db.OfferingEntries.AsNoTracking()
            .Where(e => e.Id == Entry.Id).Select(e => e.OfferingType).FirstOrDefaultAsync();
        if (OriginalOfferingType == null)
            return NotFound();

        if (Entry.OfferingType != OriginalOfferingType &&
            ((Entry.OfferingType == "Loan" && Settings?.EnableLoanOffering == false) ||
             (Entry.OfferingType == "School" && Settings?.EnableSchoolOffering == false)))
        {
            ModelState.AddModelError("Entry.OfferingType", "This offering type is disabled in Settings.");
        }

        if (Entry.Amount <= 0)
        {
            ModelState.AddModelError(
                "Entry.Amount",
                "Please enter an amount greater than zero.");
        }

        if (!IsSupportedOfferingType(Entry.OfferingType))
        {
            ModelState.AddModelError(
                "Entry.OfferingType",
                "Please select a valid offering type.");
        }

        bool isSunday =
            Entry.OfferingType == "SundayMorning" ||
            Entry.OfferingType == "SundayNight";

        if (isSunday && Entry.OfferingDate.DayOfWeek != DayOfWeek.Sunday)
        {
            ModelState.AddModelError(
                "Entry.OfferingDate",
                "Sunday offerings must use a Sunday date.");
        }

        if (Entry.OfferingType == "Wednesday" &&
            Entry.OfferingDate.DayOfWeek != DayOfWeek.Wednesday)
        {
            ModelState.AddModelError(
                "Entry.OfferingDate",
                "Wednesday Missions must use a Wednesday date.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var duplicateExists = Entry.OfferingType != "Special" && await _db.OfferingEntries.AnyAsync(e =>
    e.Id != Entry.Id &&
    e.OfferingType == Entry.OfferingType &&
    (
        (Entry.OfferingType == "Loan" || Entry.OfferingType == "School")
            ? e.OfferingDate.Year == Entry.OfferingDate.Year &&
              e.OfferingDate.Month == Entry.OfferingDate.Month
            : e.OfferingDate.Date == Entry.OfferingDate.Date
    ));

        if (duplicateExists)
        {
            ModelState.AddModelError(
                "Entry.OfferingType",
                "Another offering of this type has already been recorded for this date.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var existingEntry = await _db.OfferingEntries
            .FirstOrDefaultAsync(e => e.Id == Entry.Id);

        if (existingEntry == null)
        {
            return NotFound();
        }

        existingEntry.OfferingDate = Entry.OfferingDate;
        existingEntry.OfferingType = Entry.OfferingType;
        existingEntry.Amount = Entry.Amount;
        existingEntry.Notes = Entry.Notes;

        if (isSunday || Entry.OfferingType == "Wednesday")
        {
            existingEntry.WeekNumber = CalculateWeekNumber(Entry.OfferingDate);
        }
        else
        {
            existingEntry.WeekNumber = null;
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = "Offering updated successfully!";

        return RedirectToPage("/OfferingHistory");
    }

    private static bool IsSupportedOfferingType(string offeringType) =>
        offeringType is "SundayMorning" or "SundayNight" or
            "Wednesday" or "Loan" or "School" or "Special";

    private int CalculateWeekNumber(DateTime date)
    {
        DateTime firstDay = new DateTime(date.Year, date.Month, 1);

        int daysUntilSunday =
            ((int)DayOfWeek.Sunday - (int)firstDay.DayOfWeek + 7) % 7;

        int daysUntilWednesday =
            ((int)DayOfWeek.Wednesday - (int)firstDay.DayOfWeek + 7) % 7;

        DateTime firstSunday = firstDay.AddDays(daysUntilSunday);
        DateTime firstWednesday = firstDay.AddDays(daysUntilWednesday);

        DateTime firstService =
            firstSunday < firstWednesday ? firstSunday : firstWednesday;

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
