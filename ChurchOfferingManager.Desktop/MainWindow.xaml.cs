
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Web.WebView2.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using System.IO;
using System.Windows;

namespace ChurchOfferingManager.Desktop;

public partial class MainWindow : Window
{
    private WebApplication? _webHost;

    public MainWindow()
    {
        InitializeComponent();

        Loaded += MainWindow_Loaded;
        Closed += MainWindow_Closed;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            // Use the folder containing the published application files.
            var contentRoot = AppContext.BaseDirectory;

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                ContentRootPath = contentRoot,
                WebRootPath = Path.Combine(contentRoot, "wwwroot")
            });

            builder.WebHost.UseUrls("http://127.0.0.1:0");

            // Load the existing Razor Pages application.
            var appAssembly = typeof(
                ChurchOfferingManager.Pages.IndexModel).Assembly;

            builder.Services
                .AddRazorPages()
                .AddApplicationPart(appAssembly);

            // Store the database in the user's local AppData folder.
            var appDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ChurchOfferingManager");

            Directory.CreateDirectory(appDataFolder);

            var databasePath = Path.Combine(
                appDataFolder,
                "churchofferings.db");

            // Copy the existing database into AppData on first launch.
            var existingDatabase = Path.Combine(
                contentRoot,
                "churchofferings.db");

            if (!File.Exists(databasePath) && File.Exists(existingDatabase))
            {
                File.Copy(existingDatabase, databasePath);
            }

            // Process a pending database restore before starting the application.
            var backupFolder = Path.Combine(appDataFolder, "Backups");

            var stagedPath = Path.Combine(
                backupFolder,
                "PendingRestore.db");

            var pendingMarkerPath = Path.Combine(
                backupFolder,
                "restore.pending");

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

                    File.Delete(pendingMarkerPath);

                    MessageBox.Show(
                        "The database restore completed successfully.",
                        "Church Offering Manager",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
                catch (Exception restoreException)
                {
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

                        File.Delete(pendingMarkerPath);

                        MessageBox.Show(
                            $"The restore failed, but your original database was recovered.\n\n{restoreException.Message}",
                            "Restore Failed",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                    }
                    catch (Exception recoveryException)
                    {
                        MessageBox.Show(
                            $"The restore and automatic recovery both failed.\n\n" +
                            $"Do not continue using the application.\n\n" +
                            $"{recoveryException.Message}\n\n" +
                            $"Preserve the files in:\n{backupFolder}",
                            "Critical Database Error",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error);

                        Close();
                        return;
                    }
                }
            }

            builder.Services.AddDbContext<
                ChurchOfferingManager.Data.ApplicationDbContext>(options =>
                {
                    options.UseSqlite($"Data Source={databasePath}");
                });

            _webHost = builder.Build();
            // Close the desktop window when the web host is asked to stop.
            _webHost.Lifetime.ApplicationStopping.Register(() =>
            {
                Dispatcher.BeginInvoke(new Action(Close));
            });

            _webHost.UseStaticFiles();
            _webHost.UseRouting();
            _webHost.MapRazorPages();

            using (var scope = _webHost.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<
                    ChurchOfferingManager.Data.ApplicationDbContext>();

                db.Database.EnsureCreated();
            }

            await _webHost.StartAsync();

            var server = _webHost.Services.GetRequiredService<IServer>();

            var address = server.Features
                .Get<IServerAddressesFeature>()?
                .Addresses
                .FirstOrDefault();

            if (string.IsNullOrWhiteSpace(address))
            {
                throw new InvalidOperationException(
                    "Could not determine the local application address.");
            }

            // Store WebView2 browser data in the user's writable AppData folder.
            var webViewDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ChurchOfferingManager",
                "WebView2");

            Directory.CreateDirectory(webViewDataFolder);

            var environment = await CoreWebView2Environment.CreateAsync(
                userDataFolder: webViewDataFolder);

            await DesktopBrowser.EnsureCoreWebView2Async(environment);

            DesktopBrowser.Source = new Uri(address);
            LoadingMessage.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"The application could not start:\n\n{ex.Message}",
                "Church Offering Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Close();
        }
    }

    private async void MainWindow_Closed(object? sender, EventArgs e)
    {
        if (_webHost != null)
        {
            await _webHost.StopAsync();
            await _webHost.DisposeAsync();
        }
    }
}
