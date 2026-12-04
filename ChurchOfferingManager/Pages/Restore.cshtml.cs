
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using System.Diagnostics;
using Microsoft.Extensions.Hosting;

namespace ChurchOfferingManager.Pages;

public class RestoreModel : PageModel
{
    private readonly IWebHostEnvironment _environment;

    private readonly IHostApplicationLifetime _applicationLifetime;

    public RestoreModel(
    IWebHostEnvironment environment,
    IHostApplicationLifetime applicationLifetime)
    {
        _environment = environment;
        _applicationLifetime = applicationLifetime;
    }

    [BindProperty]
    public IFormFile? BackupFile { get; set; }

    [BindProperty]
    public bool ConfirmRestore { get; set; }

    public string? Message { get; set; }

    public IActionResult OnPostRestart()
    {
        var executablePath = Environment.ProcessPath;

        if (string.IsNullOrWhiteSpace(executablePath) ||
            !System.IO.File.Exists(executablePath))
        {
            ModelState.AddModelError(
                "",
                "Automatic restart is only available when running the published executable.");

            return Page();
        }

        var processId = Environment.ProcessId;

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = true,
            WorkingDirectory = _environment.ContentRootPath
        };

        startInfo.ArgumentList.Add("--restart-after");
        startInfo.ArgumentList.Add(processId.ToString());

        Process.Start(startInfo);

        Response.OnCompleted(() =>
        {
            _applicationLifetime.StopApplication();
            return Task.CompletedTask;
        });

        return Content("""
    <!DOCTYPE html>
    <html>
    <head>
        <title>Restarting Application</title>
    </head>
    <body style="font-family: Arial; text-align: center; margin-top: 100px;">
        <h2>Restarting Church Offering Manager...</h2>
        <p>Please wait. You will automatically return to the dashboard.</p>

        <script>
            async function checkApplication() {
                try {
                    const response = await fetch("/", {
                        method: "GET",
                        cache: "no-store"
                    });

                    if (response.ok) {
                        window.location.href = "/";
                        return;
                    }
                } catch (error) {
                    // The application is still restarting.
                }

                setTimeout(checkApplication, 1000);
            }

            setTimeout(checkApplication, 2000);
        </script>
    </body>
    </html>
    """, "text/html");
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (BackupFile == null || BackupFile.Length == 0)
        {
            ModelState.AddModelError("", "Please select a backup file.");
            return Page();
        }

        if (!Path.GetExtension(BackupFile.FileName)
            .Equals(".db", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("", "Only .db files are accepted.");
            return Page();
        }

        if (!ConfirmRestore)
        {
            ModelState.AddModelError(
                "",
                "Please confirm that you want to replace the current database.");

            return Page();
        }

        // Store the database and restore files in the user's local AppData folder.
        var appDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ChurchOfferingManager");

        var databasePath = Path.Combine(
            appDataFolder,
            "churchofferings.db");

        var backupFolder = Path.Combine(
            appDataFolder,
            "Backups");

        var tempPath = Path.Combine(
            Path.GetTempPath(),
            $"Restore_{Guid.NewGuid()}.db");

        var stagedPath = Path.Combine(
            backupFolder,
            "PendingRestore.db");

        var pendingMarkerPath = Path.Combine(
            backupFolder,
            "restore.pending");

        Directory.CreateDirectory(backupFolder);

        if (System.IO.File.Exists(pendingMarkerPath))
        {
            ModelState.AddModelError(
                "",
                "A database restore is already pending. Restart the application before preparing another restore.");

            return Page();
        }

        var safetyBackupPath = Path.Combine(
            backupFolder,
            $"BeforeRestore_{DateTime.Now:yyyy-MM-dd_HHmmss}.db");

        try
        {
            // Save the uploaded database temporarily.
            using (var stream = new FileStream(
                tempPath,
                FileMode.Create,
                FileAccess.Write))
            {
                await BackupFile.CopyToAsync(stream);
            }

            // Validate the uploaded SQLite database.
            using (var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = tempPath,
                    Mode = SqliteOpenMode.ReadOnly,
                    Pooling = false
                }.ToString()))
            {
                connection.Open();

                using var command = connection.CreateCommand();

                command.CommandText = "PRAGMA integrity_check;";

                var result = await command.ExecuteScalarAsync();

                if (!string.Equals(
                    result?.ToString(),
                    "ok",
                    StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError(
                        "",
                        "The selected database failed its integrity check.");

                    return Page();
                }

                command.CommandText =
                    "SELECT COUNT(*) FROM sqlite_master " +
                    "WHERE type = 'table' AND name = 'OfferingEntries';";

                var tableExists = Convert.ToInt32(
                    await command.ExecuteScalarAsync());

                if (tableExists != 1)
                {
                    ModelState.AddModelError(
                        "",
                        "This is not a valid Church Offering Manager database.");

                    return Page();
                }
            }

            // Confirm that the current database exists.
            if (!System.IO.File.Exists(databasePath))
            {
                ModelState.AddModelError(
                    "",
                    "The current database could not be found. No restore was prepared.");

                return Page();
            }

            // Create a safety backup of the current database.
            using (var source = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = databasePath,
                    Mode = SqliteOpenMode.ReadOnly,
                    Pooling = false
                }.ToString()))
            using (var destination = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = safetyBackupPath,
                    Pooling = false
                }.ToString()))
            {
                source.Open();
                destination.Open();
                source.BackupDatabase(destination);
            }

            // Prepare the replacement database without touching the live database.
            using (var source = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = tempPath,
                    Mode = SqliteOpenMode.ReadOnly,
                    Pooling = false
                }.ToString()))
            using (var destination = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = stagedPath,
                    Pooling = false
                }.ToString()))
            {
                source.Open();
                destination.Open();
                source.BackupDatabase(destination);
            }

            // Mark the staged database for restoration at next startup.
            System.IO.File.WriteAllText(
                pendingMarkerPath,
                DateTime.Now.ToString("O"));

            Message =
                "The backup was validated and prepared successfully. " +
                "The current database has not been changed. " +
                "Restart the application to complete the restore.";

            return Page();
        }
        catch (Exception)
        {
            ModelState.AddModelError(
                "",
                "The restore could not be prepared. Your active database has not been intentionally changed. Check the Backups folder before trying again.");

            return Page();
        }
        finally
        {
            if (System.IO.File.Exists(tempPath))
            {
                System.IO.File.Delete(tempPath);
            }
        }
    }
}
