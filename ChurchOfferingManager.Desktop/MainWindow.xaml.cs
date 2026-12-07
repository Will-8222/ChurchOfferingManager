
using ChurchOfferingManager.Models;
using ChurchOfferingManager.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Forms = System.Windows.Forms;
using System.ComponentModel;

namespace ChurchOfferingManager.Desktop;

public partial class MainWindow : Window
{
    private WebApplication? _webHost;

    private bool _isClosing;
    private bool _shutdownComplete;
    public MainWindow()
    {
        InitializeComponent();

        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            WaitForPreviousInstance();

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
            builder.Services.AddMemoryCache();

            // Register automatic backup services.
            builder.Services.AddSingleton<AutoBackupSettingsService>();
            builder.Services.AddSingleton<AutoBackupService>();

            // Register import services.
            builder.Services.AddScoped<ExcelImportService>();
            builder.Services.AddScoped<WordOfferingImportService>();

            // Store the database in the user's local AppData folder.
            var appDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ChurchOfferingManager");

            Directory.CreateDirectory(appDataFolder);

            var databasePath = Path.Combine(
                appDataFolder,
                "churchofferings.db");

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
                if (IsVisible)
                {
                    Dispatcher.BeginInvoke(new Action(Close));
                }
            });

            _webHost.UseStaticFiles();
            _webHost.UseRouting();
            _webHost.MapRazorPages();

            using (var scope = _webHost.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<
                    ChurchOfferingManager.Data.ApplicationDbContext>();

                await ChurchOfferingManager.Data.DatabaseInitializer
                    .InitializeAsync(db);
            }

            // Create an automatic backup after the database is ready.
            RunAutomaticBackup(onStartup: true);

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

            // Listen for folder-picker requests from the Backup page.
            DesktopBrowser.CoreWebView2.WebMessageReceived += (webSender, webArgs) =>
            {
                if (webArgs.TryGetWebMessageAsString() != "browseBackupFolder")
                    return;

                using var dialog = new Forms.FolderBrowserDialog
                {
                    Description = "Select your automatic backup folder",
                    UseDescriptionForTitle = true,
                    ShowNewFolderButton = true
                };

                if (dialog.ShowDialog() == Forms.DialogResult.OK)
                {
                    DesktopBrowser.CoreWebView2.PostWebMessageAsString(
                        dialog.SelectedPath);
                }
            };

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

    private static void WaitForPreviousInstance()
    {
        var arguments = Environment.GetCommandLineArgs();
        var restartArgumentIndex = Array.FindIndex(
            arguments,
            argument => argument.Equals(
                "--restart-after",
                StringComparison.OrdinalIgnoreCase));

        if (restartArgumentIndex < 0 ||
            restartArgumentIndex + 1 >= arguments.Length ||
            !int.TryParse(arguments[restartArgumentIndex + 1], out var processId))
        {
            return;
        }

        try
        {
            using var previousProcess = Process.GetProcessById(processId);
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

    private void RunAutomaticBackup(bool onStartup)
    {
        try
        {
            if (_webHost == null)
                return;

            var settingsService = _webHost.Services
                .GetRequiredService<AutoBackupSettingsService>();

            var settings = settingsService.Load();

            if (!settings.Enabled)
                return;

            if (onStartup && !settings.BackupOnStartup)
                return;

            if (!onStartup && !settings.BackupOnClose)
                return;

            var backupService = _webHost.Services
                .GetRequiredService<AutoBackupService>();

            backupService.CreateBackup(settings);

            settings.LastBackup = DateTime.Now;
            settings.LastBackupStatus =
                $"Last backup completed successfully: {DateTime.Now:g}";

            settingsService.Save(settings);
        }
        catch (Exception ex)
        {
            try
            {
                var settingsService = _webHost!.Services
                    .GetRequiredService<AutoBackupSettingsService>();

                var settings = settingsService.Load();

                settings.LastBackupStatus =
                    $"Automatic backup failed: {ex.Message}";

                settingsService.Save(settings);
            }
            catch
            {
                // Do not let a backup-status error interrupt the application.
            }

            if (onStartup)
            {
                MessageBox.Show(
                    $"The automatic startup backup failed:\n\n{ex.Message}",
                    "Automatic Backup Warning",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }

    private async void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (_shutdownComplete)
            return;

        e.Cancel = true;

        if (_isClosing)
            return;

        _isClosing = true;

        try
        {
            // Create the automatic backup before shutting down the web host.
            RunAutomaticBackup(onStartup: false);

            if (_webHost != null)
            {
                await _webHost.StopAsync();
                await _webHost.DisposeAsync();
                _webHost = null;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"There was a problem shutting down the application:\n\n{ex.Message}",
                "Shutdown Warning",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _shutdownComplete = true;
            Close();
        }
    }
}
