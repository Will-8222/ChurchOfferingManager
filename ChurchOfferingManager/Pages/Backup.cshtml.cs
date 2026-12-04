using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;

namespace ChurchOfferingManager.Pages;

public class BackupModel : PageModel
{
    private readonly IWebHostEnvironment _environment;

    public BackupModel(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    public IActionResult OnGetDownload()
    {
        var appDataFolder = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "ChurchOfferingManager");

        var databasePath = Path.Combine(
            appDataFolder,
            "churchofferings.db");

        if (!System.IO.File.Exists(databasePath))
        {
            return NotFound("Database file was not found.");
        }

        var backupPath = Path.Combine(
            Path.GetTempPath(),
            $"ChurchOfferings_{Guid.NewGuid()}.db");

        try
        {
            using (var source = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = databasePath,
                    Mode = SqliteOpenMode.ReadOnly,
                    Pooling = false
                }.ToString()))
            {
                source.Open();

                using (var destination = new SqliteConnection(
                    new SqliteConnectionStringBuilder
                    {
                        DataSource = backupPath,
                        Pooling = false
                    }.ToString()))
                {
                    destination.Open();
                    source.BackupDatabase(destination);
                }
            }

            var fileBytes = System.IO.File.ReadAllBytes(backupPath);

            var fileName =
                $"ChurchOfferings_Backup_{DateTime.Now:yyyy-MM-dd_HHmmss}.db";

            return File(fileBytes, "application/octet-stream", fileName);
        }
        finally
        {
            if (System.IO.File.Exists(backupPath))
            {
                System.IO.File.Delete(backupPath);
            }
        }
    }
}