using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Data;

public static class DatabaseInitializer
{
    private const string InitialMigrationId = "20261206000000_InitialOfferingEntries";
    private const string ChurchSettingsMigrationId = "20261207000946_AddChurchSettings";
    private const string ShowBrandingMigrationId = "20261207005821_AddShowBranding";
    private const string ProductVersion = "10.0.15";

    public static async Task InitializeAsync(
        ApplicationDbContext db,
        CancellationToken cancellationToken = default)
    {
        var connection = db.Database.GetDbConnection();
        var shouldCloseConnection = connection.State != ConnectionState.Open;

        if (shouldCloseConnection)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            if (await TableExistsAsync(
                connection,
                "OfferingEntries",
                cancellationToken))
            {
                await RequireColumnsAsync(
                    connection,
                    "OfferingEntries",
                    new[] { "Id", "OfferingDate", "OfferingType", "WeekNumber", "Amount", "Notes" },
                    cancellationToken);

                await using (var command = connection.CreateCommand())
                {
                    command.CommandText = """
                        CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
                            "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                            "ProductVersion" TEXT NOT NULL
                        );
                        """;
                    await command.ExecuteNonQueryAsync(cancellationToken);
                }

                await RecordMigrationAsync(
                    connection,
                    InitialMigrationId,
                    cancellationToken);

                var settingsTableExists = await TableExistsAsync(
                    connection,
                    "ChurchSettings",
                    cancellationToken);
                var settingsMigrationApplied = await MigrationAppliedAsync(
                    connection,
                    ChurchSettingsMigrationId,
                    cancellationToken);

                if (settingsTableExists)
                {
                    await RequireColumnsAsync(
                        connection,
                        "ChurchSettings",
                        new[] { "Id", "ChurchName", "LogoFileName" },
                        cancellationToken);

                    await RecordMigrationAsync(
                        connection,
                        ChurchSettingsMigrationId,
                        cancellationToken);
                }
                else if (settingsMigrationApplied)
                {
                    throw new InvalidOperationException(
                        "The database records the ChurchSettings migration as applied, but the ChurchSettings table is missing.");
                }

                if (settingsTableExists)
                {
                    var brandingColumnExists = await ColumnExistsAsync(
                        connection,
                        "ChurchSettings",
                        "ShowBranding",
                        cancellationToken);
                    var brandingMigrationApplied = await MigrationAppliedAsync(
                        connection,
                        ShowBrandingMigrationId,
                        cancellationToken);

                    if (brandingColumnExists)
                    {
                        await RecordMigrationAsync(
                            connection,
                            ShowBrandingMigrationId,
                            cancellationToken);
                    }
                    else if (brandingMigrationApplied)
                    {
                        throw new InvalidOperationException(
                            "The database records the ShowBranding migration as applied, but its column is missing.");
                    }
                }
            }
        }
        finally
        {
            if (shouldCloseConnection)
            {
                await connection.CloseAsync();
            }
        }

        await db.Database.MigrateAsync(cancellationToken);
    }

    private static async Task<bool> TableExistsAsync(
        DbConnection connection,
        string tableName,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name;";

        var parameter = command.CreateParameter();
        parameter.ParameterName = "$name";
        parameter.Value = tableName;
        command.Parameters.Add(parameter);

        return Convert.ToInt32(
            await command.ExecuteScalarAsync(cancellationToken)) > 0;
    }

    private static async Task<bool> MigrationAppliedAsync(
        DbConnection connection,
        string migrationId,
        CancellationToken cancellationToken)
    {
        if (!await TableExistsAsync(
            connection,
            "__EFMigrationsHistory",
            cancellationToken))
        {
            return false;
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT COUNT(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\" = $id;";

        var parameter = command.CreateParameter();
        parameter.ParameterName = "$id";
        parameter.Value = migrationId;
        command.Parameters.Add(parameter);

        return Convert.ToInt32(
            await command.ExecuteScalarAsync(cancellationToken)) > 0;
    }

    private static async Task RecordMigrationAsync(
        DbConnection connection,
        string migrationId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT OR IGNORE INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
            VALUES ($id, $version);
            """;

        var migrationParameter = command.CreateParameter();
        migrationParameter.ParameterName = "$id";
        migrationParameter.Value = migrationId;
        command.Parameters.Add(migrationParameter);

        var versionParameter = command.CreateParameter();
        versionParameter.ParameterName = "$version";
        versionParameter.Value = ProductVersion;
        command.Parameters.Add(versionParameter);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task RequireColumnsAsync(
        DbConnection connection,
        string tableName,
        IReadOnlyCollection<string> requiredColumns,
        CancellationToken cancellationToken)
    {
        var missingColumns = new List<string>();
        foreach (var column in requiredColumns)
        {
            if (!await ColumnExistsAsync(
                connection,
                tableName,
                column,
                cancellationToken))
            {
                missingColumns.Add(column);
            }
        }

        if (missingColumns.Count > 0)
        {
            throw new InvalidOperationException(
                $"The existing {tableName} table is missing required columns: {string.Join(", ", missingColumns)}.");
        }
    }

    private static async Task<bool> ColumnExistsAsync(
        DbConnection connection,
        string tableName,
        string columnName,
        CancellationToken cancellationToken)
    {
        if (tableName is not ("OfferingEntries" or "ChurchSettings"))
        {
            throw new ArgumentOutOfRangeException(nameof(tableName));
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            $"SELECT COUNT(*) FROM pragma_table_info('{tableName}') WHERE name = $name;";

        var parameter = command.CreateParameter();
        parameter.ParameterName = "$name";
        parameter.Value = columnName;
        command.Parameters.Add(parameter);

        return Convert.ToInt32(
            await command.ExecuteScalarAsync(cancellationToken)) > 0;
    }
}
