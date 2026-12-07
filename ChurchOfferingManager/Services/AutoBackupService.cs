using ChurchOfferingManager.Models;
using Microsoft.Data.Sqlite;

namespace ChurchOfferingManager.Services;

public class AutoBackupService
{
    private readonly string _databasePath;

    public AutoBackupService()
    {
        var appDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ChurchOfferingManager");

        _databasePath = Path.Combine(appDataFolder, "churchofferings.db");
    }

    public void CreateBackup(AutoBackupSettings settings)
    {
        if (!settings.Enabled)
            throw new InvalidOperationException("Automatic backups are not enabled.");
        if (string.IsNullOrWhiteSpace(settings.BackupFolder))
            throw new InvalidOperationException("No automatic backup folder is configured.");

        if (!File.Exists(_databasePath))
            throw new FileNotFoundException("The offering database was not found.");

        Directory.CreateDirectory(settings.BackupFolder);

        var backupFileName =
            $"ChurchOfferingManager_AutoBackup_{DateTime.Now:yyyy-MM-dd_HHmmss}_{Guid.NewGuid():N}.db";

        var backupPath = Path.Combine(settings.BackupFolder, backupFileName);
        var temporaryPath = backupPath + ".tmp";

        try
        {
            using (var source = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = _databasePath,
                    Mode = SqliteOpenMode.ReadOnly,
                    Pooling = false
                }.ToString()))
            {
                source.Open();

                using var destination = new SqliteConnection(
                    new SqliteConnectionStringBuilder
                    {
                        DataSource = temporaryPath,
                        Pooling = false
                    }.ToString());

                destination.Open();
                source.BackupDatabase(destination);
            }

            File.Move(temporaryPath, backupPath);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }

        RemoveOldBackups(settings);
    }

    private void RemoveOldBackups(AutoBackupSettings settings)
    {
        var backupFiles = Directory.GetFiles(
                settings.BackupFolder,
                "ChurchOfferingManager_AutoBackup_*.db")
            .OrderByDescending(File.GetLastWriteTime)
            .ToList();

        var retentionCount = Math.Max(1, settings.RetentionCount);

        foreach (var oldBackup in backupFiles.Skip(retentionCount))
        {
            File.Delete(oldBackup);
        }
    }
}