using ChurchOfferingManager.Data;
using ChurchOfferingManager.Services;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;


// Detect whether this instance is being started by the Restore page.
// Restarted instances reuse the existing browser window, so they must not
// open another one.
var isRestarting =
    args.Length == 2 &&
    args[0].Equals("--restart-after", StringComparison.OrdinalIgnoreCase) &&
    int.TryParse(args[1], out _);

// Wait for the previous application instance to close before restarting.
if (isRestarting)
{
    int.TryParse(args[1], out var previousProcessId);
    try
    {
        using var previousProcess =
            Process.GetProcessById(previousProcessId);

        if (!previousProcess.WaitForExit(30000))
        {
            throw new InvalidOperationException(
                "The previous application instance did not close within 30 seconds.");
        }
    }
    catch (ArgumentException)
    {
        // The previous process has already exited.
    }
}

var builder = WebApplication.CreateBuilder(args);

// Database and restore file locations
var appDataFolder = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "ChurchOfferingManager");

Directory.CreateDirectory(appDataFolder);



var databasePath = Path.Combine(
    appDataFolder,
    "churchofferings.db");

var backupFolder = Path.Combine(
    appDataFolder,
    "Backups");

var stagedPath = Path.Combine(
    backupFolder,
    "PendingRestore.db");

var pendingMarkerPath = Path.Combine(
    backupFolder,
    "restore.pending");

// Complete a pending restore before the application starts.
if (File.Exists(pendingMarkerPath))
{
    var safetyBackupPath = Directory.Exists(backupFolder)
        ? Directory.GetFiles(backupFolder, "BeforeRestore_*.db")
            .OrderByDescending(File.GetLastWriteTime)
            .FirstOrDefault()
        : null;

    try
    {
        if (!File.Exists(stagedPath))
        {
            throw new FileNotFoundException(
                "The staged restore database could not be found.");
        }

        if (string.IsNullOrEmpty(safetyBackupPath))
        {
            throw new FileNotFoundException(
                "The pre-restore safety backup could not be found.");
        }

        // Install the staged database.
        using (var source = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = stagedPath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            }.ToString()))
        using (var destination = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Pooling = false
            }.ToString()))
        {
            source.Open();
            destination.Open();

            source.BackupDatabase(destination);
        }

        // The restore completed. Remove the pending marker.
        File.Delete(pendingMarkerPath);

        Console.WriteLine("Database restore completed successfully.");
    }
    catch (Exception restoreException)
    {
        Console.Error.WriteLine(
            $"Database restore failed: {restoreException.Message}");

        // Attempt to recover the original database.
        try
        {
            if (string.IsNullOrEmpty(safetyBackupPath))
            {
                throw new FileNotFoundException(
                    "Safety backup is unavailable.");
            }

            using (var source = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = safetyBackupPath,
                    Mode = SqliteOpenMode.ReadOnly,
                    Pooling = false
                }.ToString()))
            using (var destination = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = databasePath,
                    Pooling = false
                }.ToString()))
            {
                source.Open();
                destination.Open();

                source.BackupDatabase(destination);
            }

            // Recovery succeeded. Cancel the pending restore.
            File.Delete(pendingMarkerPath);

            Console.WriteLine(
                "The original database was recovered. The restore was cancelled.");
        }
        catch (Exception recoveryException)
        {
            throw new InvalidOperationException(
                "Database restoration and automatic recovery both failed. " +
                "Do not continue using the application. Preserve the files " +
                "in the Backups folder.",
                recoveryException);
        }
    }
}

// Add Razor Pages and short-lived in-memory import preview storage.
builder.Services.AddRazorPages();
builder.Services.AddMemoryCache();

// Register automatic backup services
builder.Services.AddSingleton<AutoBackupSettingsService>();
builder.Services.AddSingleton<AutoBackupService>();

// Register import services
builder.Services.AddScoped<ExcelImportService>();
builder.Services.AddScoped<WordOfferingImportService>();

// Configure SQLite database
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath}"));

var app = builder.Build();

// Configure the HTTP request pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

// Create a new database or apply pending schema migrations. Existing databases
// created by EnsureCreated are baselined before pending migrations are applied.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<ApplicationDbContext>();

    await DatabaseInitializer.InitializeAsync(db);
}

// Open the dashboard automatically for a normal application launch.
// During a Restore-page restart, leave the existing browser window alone;
// its restart page will reconnect to the replacement server.
if (!isRestarting)
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        try
        {
            var server = app.Services.GetRequiredService<IServer>();
            var addresses = server.Features
                .Get<IServerAddressesFeature>()?
                .Addresses;

            var browserUrl = addresses?
                .Select(address =>
                    Uri.TryCreate(address, UriKind.Absolute, out var uri)
                        ? uri
                        : null)
                .Where(uri => uri is not null)
                .OrderByDescending(uri =>
                    uri!.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
                .Select(uri =>
                {
                    var urlBuilder = new UriBuilder(uri!);

                    // Wildcard listening addresses are not valid browser
                    // destinations. Use localhost for this local app.
                    if (urlBuilder.Host is "0.0.0.0" or "::" or "[::]" or "*" or "+")
                    {
                        urlBuilder.Host = "localhost";
                    }

                    return urlBuilder.Uri.ToString();
                })
                .FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(browserUrl))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "msedge",
                    Arguments = $"--new-window \"{browserUrl}\"",
                    UseShellExecute = true
                });
            }
            else
            {
                Console.Error.WriteLine(
                    "The dashboard could not be opened automatically because no server address was found.");
            }
        }
        catch (Exception exception)
        {
            // Browser launching is optional; the web server should continue
            // running even if the default browser cannot be opened.
            Console.Error.WriteLine(
                $"The dashboard could not be opened automatically: {exception.Message}");
        }
    });
}

app.Run();
