
using ChurchOfferingManager.Data;
using ChurchOfferingManager.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Pages;

public class OfferingHistoryModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public OfferingHistoryModel(ApplicationDbContext db)
    {
        _db = db;
    }

    public List<OfferingEntry> Entries { get; set; } = new();

    public async Task OnGetAsync()
    {
        var settings = await _db.ChurchSettings.AsNoTracking().FirstOrDefaultAsync();
        var showLoan = settings?.EnableLoanOffering != false;
        var showSchool = settings?.EnableSchoolOffering != false;

        Entries = await _db.OfferingEntries
            .Where(e => (showLoan || e.OfferingType != "Loan") &&
                        (showSchool || e.OfferingType != "School"))
            .OrderByDescending(e => e.OfferingDate)
            .ThenByDescending(e => e.Id)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var entry = await _db.OfferingEntries.FindAsync(id);

        if (entry == null)
        {
            TempData["ErrorMessage"] = "Offering record could not be found.";
            return RedirectToPage();
        }

        _db.OfferingEntries.Remove(entry);
        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Offering deleted successfully!";

        return RedirectToPage();
    }
}
