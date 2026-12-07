using ChurchOfferingManager.Data;
using ChurchOfferingManager.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Pages;

public class WipeDatabaseModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<WipeDatabaseModel> _logger;

    public WipeDatabaseModel(ApplicationDbContext db, ILogger<WipeDatabaseModel> logger)
    {
        _db = db;
        _logger = logger;
    }

    [BindProperty]
    public string? Confirmation { get; set; }

    public IActionResult OnGet() => Redirect("/Settings#wipe-database");

    public async Task<IActionResult> OnPostAsync()
    {
        if (Confirmation != "WIPE DATABASE")
        {
            TempData["WipeErrorMessage"] = "Type WIPE DATABASE exactly to confirm. Nothing was deleted.";
            return Redirect("/Settings#wipe-database");
        }

        var backupFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ChurchOfferingManager", "Backups");
        if (System.IO.File.Exists(Path.Combine(backupFolder, "restore.pending")))
        {
            TempData["WipeErrorMessage"] = "A restore is pending. Restart the application to complete it before wiping the database.";
            return Redirect("/Settings#wipe-database");
        }

        try
        {
            var backupPath = await DatabaseWipeService.WipeAsync(_db, backupFolder);
            TempData["WipeSuccessMessage"] = $"Database wiped. A safety backup was saved to: {backupPath}";
        }
        catch (Exception exception) when (exception is SqliteException or DbUpdateException or IOException or UnauthorizedAccessException)
        {
            _logger.LogError(exception, "Database wipe failed.");
            TempData["WipeErrorMessage"] = "The database wipe failed. Check the application log and the Backups folder before trying again.";
        }

        return Redirect("/Settings#wipe-database");
    }
}
