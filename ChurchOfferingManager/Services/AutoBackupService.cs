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
        if (!settings.Enabled || string.IsNullOrWhiteSpace(settings.BackupFolder))
            return;

        if (!File.Exists(_databasePath))
            throw new FileNotFoundException("The offering database was not found.");

        Directory.CreateDirectory(settings.BackupFolder);

        var backupFileName =
            $"ChurchOfferingManager_AutoBackup_{DateTime.Now:yyyy-MM-dd_HHmmss}.db";

        var backupPath = Path.Combine(settings.BackupFolder, backupFileName);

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
                    DataSource = backupPath,
                    Pooling = false
                }.ToString());

            destination.Open();
            source.BackupDatabase(destination);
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