using System.Text.Json;
using ChurchOfferingManager.Models;
using Microsoft.Extensions.Logging;

namespace ChurchOfferingManager.Services;

public class AutoBackupSettingsService
{
    private readonly string _settingsPath;
    private readonly ILogger<AutoBackupSettingsService> _logger;

    public AutoBackupSettingsService(ILogger<AutoBackupSettingsService> logger)
    {
        var appDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ChurchOfferingManager");

        Directory.CreateDirectory(appDataFolder);

        _settingsPath = Path.Combine(
            appDataFolder,
            "auto-backup-settings.json");
        _logger = logger;
    }

    public AutoBackupSettings Load()
    {
        if (!File.Exists(_settingsPath))
            return new AutoBackupSettings();

        try
        {
            var json = File.ReadAllText(_settingsPath);

            return JsonSerializer.Deserialize<AutoBackupSettings>(json)
                   ?? throw new InvalidDataException(
                       "The automatic backup settings file contains no settings.");
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            _logger.LogError(
                exception,
                "Could not load automatic backup settings from {SettingsPath}.",
                _settingsPath);

            throw new InvalidOperationException(
                "Automatic backup settings could not be loaded. Check the settings file and application log.",
                exception);
        }
    }

    public void Save(AutoBackupSettings settings)
    {
        var json = JsonSerializer.Serialize(
            settings,
            new JsonSerializerOptions { WriteIndented = true });

        File.WriteAllText(_settingsPath, json);
    }
}