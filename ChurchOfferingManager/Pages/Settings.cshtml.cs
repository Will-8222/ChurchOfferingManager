
using ChurchOfferingManager.Data;
using ChurchOfferingManager.Models;
using ChurchOfferingManager.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Pages;

public class SettingsModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _environment;
    private readonly AutoBackupSettingsService _backupSettingsService;
    private readonly IMemoryCache _memoryCache;

    public SettingsModel(
        ApplicationDbContext db,
        IWebHostEnvironment environment,
        AutoBackupSettingsService backupSettingsService,
        IMemoryCache memoryCache)
    {
        _db = db;
        _environment = environment;
        _backupSettingsService = backupSettingsService;
        _memoryCache = memoryCache;
    }

    [BindProperty]
    public string? ChurchName { get; set; } = "";

    [BindProperty]
    public bool ShowNavigationLogo { get; set; } = true;

    [BindProperty]
    public bool ShowNavigationChurchName { get; set; } = true;

    [BindProperty]
    public bool ShowReportLogo { get; set; } = true;

    [BindProperty]
    public bool ShowReportChurchName { get; set; } = true;

    [BindProperty]
    public bool EnableLoanOffering { get; set; } = true;

    [BindProperty]
    public bool EnableSchoolOffering { get; set; } = true;

    [BindProperty]
    public IFormFile? LogoFile { get; set; }

    public string? LogoFileName { get; set; }

    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }

    [BindProperty]
    public AutoBackupSettings BackupSettings { get; set; } = new();

    public List<ExcelOfferingImportRow> ImportPreviewRows { get; set; } = new();
    public string? ImportPreviewKey { get; set; }
    public string? ImportErrorMessage { get; set; }
    public string? ImportSuccessMessage { get; set; }
    public int ImportSelectedYear { get; set; } = DateTime.Now.Year;
    public string? RestoreMessage { get; set; }
    public string? RestoreErrorMessage { get; set; }
    public bool HasPendingRestore { get; private set; }
    public string? BackupSuccessMessage { get; set; }
    public string? BackupErrorMessage { get; set; }
    public string? WipeSuccessMessage { get; set; }
    public string? WipeErrorMessage { get; set; }

    public async Task OnGetAsync()
    {
        await LoadSettingsAsync();
        LoadDataManagementState();
        SuccessMessage = TempData["ChurchSettingsSuccessMessage"]?.ToString();
    }

    private void LoadDataManagementState()
    {
        try
        {
            BackupSettings = _backupSettingsService.Load();
        }
        catch (InvalidOperationException exception)
        {
            ErrorMessage = exception.Message;
        }

        var previewKey = TempData["ImportPreviewRowsKey"]?.ToString();
        if (!string.IsNullOrWhiteSpace(previewKey) &&
            _memoryCache.TryGetValue<List<ExcelOfferingImportRow>>(
                $"ImportPreview:{previewKey}",
                out var previewRows))
        {
            ImportPreviewRows = previewRows ?? new List<ExcelOfferingImportRow>();
            ImportPreviewKey = previewKey;
        }

        ImportErrorMessage = TempData["ImportErrorMessage"]?.ToString();
        ImportSuccessMessage = TempData["ImportSuccessMessage"]?.ToString();
        if (int.TryParse(TempData["ImportYear"]?.ToString(), out var importYear))
        {
            ImportSelectedYear = importYear;
        }
        BackupErrorMessage = TempData["BackupErrorMessage"]?.ToString();
        BackupSuccessMessage = TempData["BackupMessage"]?.ToString();
        RestoreMessage = TempData["RestoreMessage"]?.ToString();
        RestoreErrorMessage = TempData["RestoreErrorMessage"]?.ToString();
        WipeSuccessMessage = TempData["WipeSuccessMessage"]?.ToString();
        WipeErrorMessage = TempData["WipeErrorMessage"]?.ToString();
        HasPendingRestore = System.IO.File.Exists(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ChurchOfferingManager", "Backups", "restore.pending"));
    }

    public async Task<IActionResult> OnPostSaveAsync()
    {
        var settings = await _db.ChurchSettings.FirstOrDefaultAsync();

        if (settings == null)
        {
            settings = new ChurchSettings();
            _db.ChurchSettings.Add(settings);
        }

        settings.ChurchName = ChurchName?.Trim() ?? "";

        settings.ShowNavigationLogo = ShowNavigationLogo;
        settings.ShowNavigationChurchName = ShowNavigationChurchName;
        settings.ShowReportLogo = ShowReportLogo;
        settings.ShowReportChurchName = ShowReportChurchName;
        settings.EnableLoanOffering = EnableLoanOffering;
        settings.EnableSchoolOffering = EnableSchoolOffering;

        if (LogoFile != null && LogoFile.Length > 0)
        {
            string extension = Path.GetExtension(LogoFile.FileName)
                .ToLowerInvariant();

            string[] allowedExtensions =
                { ".png", ".jpg", ".jpeg", ".webp" };

            if (!allowedExtensions.Contains(extension))
            {
                ErrorMessage = "Please upload a PNG, JPG, or WEBP image.";
                await LoadSettingsAsync();
                LoadDataManagementState();
                return Page();
            }

            if (LogoFile.Length > 5 * 1024 * 1024)
            {
                ErrorMessage = "The logo must be smaller than 5 MB.";
                await LoadSettingsAsync();
                LoadDataManagementState();
                return Page();
            }

            string uploadsFolder = Path.Combine(
                _environment.WebRootPath,
                "uploads");

            Directory.CreateDirectory(uploadsFolder);

            string newFileName = $"{Guid.NewGuid()}{extension}";

            string filePath = Path.Combine(uploadsFolder, newFileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await LogoFile.CopyToAsync(stream);
            }

            if (!string.IsNullOrEmpty(settings.LogoFileName))
            {
                string oldFilePath = Path.Combine(
                    uploadsFolder,
                    settings.LogoFileName);

                if (System.IO.File.Exists(oldFilePath))
                    System.IO.File.Delete(oldFilePath);
            }

            settings.LogoFileName = newFileName;
        }

        await _db.SaveChangesAsync();

        TempData["ChurchSettingsSuccessMessage"] =
            "Church settings saved successfully.";

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRemoveLogoAsync()
    {
        var settings = await _db.ChurchSettings.FirstOrDefaultAsync();

        if (settings != null && !string.IsNullOrEmpty(settings.LogoFileName))
        {
            string uploadsFolder = Path.Combine(
                _environment.WebRootPath,
                "uploads");

            string filePath = Path.Combine(
                uploadsFolder,
                settings.LogoFileName);

            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }

            settings.LogoFileName = null;

            await _db.SaveChangesAsync();
        }

        TempData["ChurchSettingsSuccessMessage"] =
            "Church logo removed successfully.";

        return RedirectToPage();
    }

    private async Task LoadSettingsAsync()
    {
        var settings = await _db.ChurchSettings.FirstOrDefaultAsync();

        if (settings != null)
        {
            ChurchName = settings.ChurchName;
            LogoFileName = settings.LogoFileName;
            ShowNavigationLogo = settings.ShowNavigationLogo;
            ShowNavigationChurchName = settings.ShowNavigationChurchName;
            ShowReportLogo = settings.ShowReportLogo;
            ShowReportChurchName = settings.ShowReportChurchName;
            EnableLoanOffering = settings.EnableLoanOffering;
            EnableSchoolOffering = settings.EnableSchoolOffering;
        }
    }
}
