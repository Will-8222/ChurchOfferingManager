namespace ChurchOfferingManager.Models;

public class AutoBackupSettings
{
    public bool Enabled { get; set; } = false;

    public string BackupFolder { get; set; } = string.Empty;

    public bool BackupOnStartup { get; set; } = true;

    public bool BackupOnClose { get; set; } = true;

    public int RetentionCount { get; set; } = 30;

    public DateTime? LastBackup { get; set; }

    public string LastBackupStatus { get; set; } = "No automatic backup has run yet.";
}