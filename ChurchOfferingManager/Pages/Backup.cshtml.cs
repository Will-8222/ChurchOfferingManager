using ChurchOfferingManager.Models;
using ChurchOfferingManager.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;

namespace ChurchOfferingManager.Pages;

public class BackupModel : PageModel
{
    private readonly AutoBackupSettingsService _settingsService;

    public BackupModel(AutoBackupSettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    [BindProperty]
    public AutoBackupSettings Settings { get; set; } = new();

    public string? StatusMessage { get; set; }
    public string? ErrorMessage { get; set; }

    public IActionResult OnGet()
    {
        return RedirectToPage("/Settings");
    }

    public IActionResult OnPostSaveSettings()
    {
        Settings.BackupFolder = Settings.BackupFolder?.Trim() ?? string.Empty;

        if (Settings.Enabled && string.IsNullOrWhiteSpace(Settings.BackupFolder))
        {
            TempData["BackupErrorMessage"] =
                "Select a backup folder before enabling automatic backups.";
            return Redirect("/Settings#backup-database");
        }

        if (Settings.Enabled)
        {
            try
            {
                Directory.CreateDirectory(Settings.BackupFolder);
                var probePath = Path.Combine(
                    Settings.BackupFolder,
                    $".backup-write-test-{Guid.NewGuid():N}");

                using (System.IO.File.Create(probePath))
                {
                }

                System.IO.File.Delete(probePath);
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                TempData["BackupErrorMessage"] =
                    $"The backup folder cannot be written to: {exception.Message}";
                return Redirect("/Settings#backup-database");
            }
        }

        Settings.RetentionCount = Math.Clamp(
            Settings.RetentionCount, 1, 365);

        try
        {
            var previousSettings = _settingsService.Load();
            Settings.LastBackup = previousSettings.LastBackup;
            Settings.LastBackupStatus = previousSettings.LastBackupStatus;
            _settingsService.Save(Settings);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            TempData["BackupErrorMessage"] = $"Automatic backup settings could not be saved: {exception.Message}";
            return Redirect("/Settings#backup-database");
        }

        TempData["BackupMessage"] = "Automatic backup settings saved successfully.";

        return Redirect("/Settings#backup-database");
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