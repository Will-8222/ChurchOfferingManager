using ChurchOfferingManager.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Services;

public static class DatabaseWipeService
{
    public static async Task<string> WipeAsync(ApplicationDbContext db, string backupFolder)
    {
        Directory.CreateDirectory(backupFolder);
        var safetyBackupPath = Path.Combine(
            backupFolder,
            $"BeforeWipe_{DateTime.Now:yyyy-MM-dd_HHmmss}_{Guid.NewGuid():N}.db");

        await using var transaction = await db.Database.BeginTransactionAsync();

        var sourceConnectionString = new SqliteConnectionStringBuilder(db.Database.GetConnectionString())
        {
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        };
        using (var source = new SqliteConnection(sourceConnectionString.ToString()))
        using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = safetyBackupPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString()))
        {
            source.Open();
            destination.Open();
            source.BackupDatabase(destination);
        }

        await db.OfferingEntries.ExecuteDeleteAsync();
        await db.ChurchSettings.ExecuteDeleteAsync();
        await transaction.CommitAsync();
        return safetyBackupPath;
    }
}
