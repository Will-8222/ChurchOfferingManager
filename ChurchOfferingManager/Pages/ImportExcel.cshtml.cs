using System.Globalization;
using ChurchOfferingManager.Data;
using ChurchOfferingManager.Models;
using ChurchOfferingManager.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ChurchOfferingManager.Pages;

public class ImportExcelModel : PageModel
{
    private static readonly object PreviewClaimLock = new();
    private readonly ApplicationDbContext _db;
    private readonly ExcelImportService _excelImportService;
    private readonly WordOfferingImportService _wordImportService;
    private readonly IMemoryCache _memoryCache;

    public ImportExcelModel(
    ApplicationDbContext db,
    ExcelImportService excelImportService,
    WordOfferingImportService wordImportService,
    IMemoryCache memoryCache)
    {
        _db = db;
        _excelImportService = excelImportService;
        _wordImportService = wordImportService;
        _memoryCache = memoryCache;
    }

    [BindProperty]
    public IFormFile? ExcelFile { get; set; }

    [BindProperty]
    public IFormFile? CsvFile { get; set; }

    [BindProperty]
    public List<IFormFile> MonthlyExcelFiles { get; set; } = new();

    [BindProperty]
    public List<IFormFile> WordFiles { get; set; } = new();

    [BindProperty]
    public int ImportYear { get; set; } = DateTime.Today.Year;

    [BindProperty]
    public string? ImportPreviewKey { get; set; }

    public List<ExcelOfferingImportRow> PreviewRows { get; set; } = new();

    public string? ErrorMessage { get; set; }
    public List<int> AvailableYears { get; set; } = new();

    public Task<IActionResult> OnGetAsync()
    {
        return Task.FromResult<IActionResult>(RedirectToPage("/Settings"));
    }

    private IActionResult RedirectToSettings()
    {
        var previewKey = Guid.NewGuid().ToString("N");
        _memoryCache.Set(
            $"ImportPreview:{previewKey}",
            PreviewRows,
            TimeSpan.FromMinutes(15));
        TempData["ImportPreviewRowsKey"] = previewKey;
        TempData["ImportYear"] = ImportYear;
        if (!string.IsNullOrWhiteSpace(ErrorMessage))
        {
            TempData["ImportErrorMessage"] = ErrorMessage;
        }

        return Redirect("/Settings#import-old-offerings");
    }

    public IActionResult OnGetCsvTemplate()
    {
        return File(System.Text.Encoding.UTF8.GetBytes(CsvOfferingImportService.Template), "text/csv; charset=utf-8", "offering-import-template.csv");
    }

    public async Task<IActionResult> OnPostPreviewCsvAsync()
    {
        if (CsvFile == null || CsvFile.Length == 0 || !Path.GetExtension(CsvFile.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            ErrorMessage = "Please select a non-empty CSV file.";
            return RedirectToSettings();
        }
        if (CsvFile.Length > CsvOfferingImportService.MaximumFileBytes)
        {
            ErrorMessage = "The CSV file must be 1 MB or smaller.";
            return RedirectToSettings();
        }

        try
        {
            using var stream = CsvFile.OpenReadStream();
            PreviewRows = CsvOfferingImportService.ReadOfferings(stream);
        }
        catch (InvalidDataException exception)
        {
            ErrorMessage = exception.Message;
            return RedirectToSettings();
        }

        var years = PreviewRows.Select(row => row.OfferingDate.Year).Distinct().ToList();
        var existingEntries = await _db.OfferingEntries.AsNoTracking()
            .Where(entry => years.Contains(entry.OfferingDate.Year))
            .ToListAsync();
        var keys = existingEntries.Select(entry => GetImportDuplicateKey(entry.OfferingDate, entry.OfferingType)).ToHashSet();
        foreach (var row in PreviewRows)
        {
            row.IsDuplicate = row.OfferingType != "Special" && !keys.Add(GetImportDuplicateKey(row.OfferingDate, row.OfferingType));
            row.WeekNumber = row.OfferingType is "SundayMorning" or "SundayNight" or "Wednesday" ? CalculateWeekNumber(row.OfferingDate) : null;
            row.Status = row.IsDuplicate ? "Already exists or duplicated — will be skipped" : "Ready to import";
        }
        await MarkDisabledImportRowsAsync();
        return RedirectToSettings();
    }

    public async Task<IActionResult> OnPostPreviewAsync()
    {
        if (ExcelFile == null || ExcelFile.Length == 0)
        {
            ErrorMessage = "Please select an Excel workbook.";
            return RedirectToSettings();
        }

        if (ImportYear < 2000 || ImportYear > 2100)
        {
            ErrorMessage = "Please enter a valid year.";
            return RedirectToSettings();
        }

        string extension = Path.GetExtension(ExcelFile.FileName);

        if (!extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            ErrorMessage = "Please upload an Excel .xlsx file.";
            return RedirectToSettings();
        }

        try
        {
            using var stream = ExcelFile.OpenReadStream();

            PreviewRows = _excelImportService.ReadOfferings(
                stream, ImportYear);

            var existingEntries = await _db.OfferingEntries
                .AsNoTracking()
                .Where(e => e.OfferingDate.Year == ImportYear)
                .ToListAsync();

            foreach (var row in PreviewRows)
            {
                row.IsDuplicate = existingEntries.Any(e =>
                    e.OfferingType == row.OfferingType &&
                    (
                        row.OfferingType == "Loan" ||
                        row.OfferingType == "School"
                            ? e.OfferingDate.Year == row.OfferingDate.Year &&
                              e.OfferingDate.Month == row.OfferingDate.Month
                            : e.OfferingDate.Date == row.OfferingDate.Date
                    ));

                row.Status = row.IsDuplicate
                    ? "Already exists — will be skipped"
                    : "Ready to import";
            }

            if (PreviewRows.Count == 0)
            {
                ErrorMessage =
                    "No offering amounts were found in the workbook.";
            }
        }
        catch (Exception)
        {
            ErrorMessage =
                "The workbook could not be read. Please check that it is a valid Excel file.";
        }

        await MarkDisabledImportRowsAsync();
        return RedirectToSettings();
    }


    public async Task<IActionResult> OnPostPreviewMonthlyAsync()
    {
        PreviewRows = new List<ExcelOfferingImportRow>();

        if (MonthlyExcelFiles == null || MonthlyExcelFiles.Count == 0)
        {
            ErrorMessage = "Please select at least one monthly Excel workbook.";
            return RedirectToSettings();
        }

        if (MonthlyExcelFiles.Count > 12)
        {
            ErrorMessage = "Please upload no more than 12 monthly workbooks at a time.";
            return RedirectToSettings();
        }

        if (ImportYear < 2000 || ImportYear > 2100)
        {
            ErrorMessage = "Please enter a valid year.";
            return RedirectToSettings();
        }

        var monthsUploaded = new HashSet<int>();

        try
        {
            foreach (var file in MonthlyExcelFiles)
            {
                if (file == null || file.Length == 0)
                    continue;

                if (!Path.GetExtension(file.FileName)
                    .Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
                {
                    ErrorMessage = $"'{file.FileName}' is not an Excel .xlsx file.";
                    return RedirectToSettings();
                }

                int month = GetMonthFromFileName(file.FileName);

                if (month == 0)
                {
                    ErrorMessage =
                        $"Could not identify the month from '{file.FileName}'. " +
                        "Please include the month name in the filename.";
                    return RedirectToSettings();
                }

                if (!monthsUploaded.Add(month))
                {
                    ErrorMessage =
                        $"More than one workbook was selected for " +
                        $"{CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month)}.";
                    return RedirectToSettings();
                }

                using var stream = file.OpenReadStream();

                var rows = _excelImportService.ReadMonthlyOfferings(
                    stream, ImportYear, month);

                PreviewRows.AddRange(rows);
            }

            if (PreviewRows.Count == 0)
            {
                ErrorMessage =
                    "No offering amounts were found in the selected workbooks.";
                return RedirectToSettings();
            }

            var existingEntries = await _db.OfferingEntries
                .AsNoTracking()
                .Where(e => e.OfferingDate.Year == ImportYear)
                .ToListAsync();

            var existingKeys = new HashSet<string>();

            foreach (var entry in existingEntries)
            {
                string key = GetImportDuplicateKey(
                    entry.OfferingDate,
                    entry.OfferingType);

                existingKeys.Add(key);
            }

            foreach (var row in PreviewRows)
            {
                string key = GetImportDuplicateKey(
                    row.OfferingDate,
                    row.OfferingType);

                row.IsDuplicate = !existingKeys.Add(key);

                row.Status = row.IsDuplicate
                    ? "Already exists or duplicated — will be skipped"
                    : "Ready to import";
            }
        }
        catch (Exception)
        {
            PreviewRows.Clear();

            ErrorMessage =
                "One or more workbooks could not be read. " +
                "Please check that they are valid Excel files.";
        }

        await MarkDisabledImportRowsAsync();
        return RedirectToSettings();

    }

    public async Task<IActionResult> OnPostPreviewWordAsync()
    {

        if (ImportYear < 2000 || ImportYear > 2100)
        {
            ErrorMessage = "Please select a valid year.";
            return RedirectToSettings();
        }

        if (WordFiles == null || WordFiles.Count == 0)
        {
            ErrorMessage = "Please select at least one Word document.";
            return RedirectToSettings();
        }

        var wordRows = new List<ExcelOfferingImportRow>();

        try
        {
            foreach (var file in WordFiles)
            {
                if (file.Length == 0)
                    continue;

                if (!Path.GetExtension(file.FileName)
                    .Equals(".docx", StringComparison.OrdinalIgnoreCase))
                {
                    ErrorMessage = "Please upload Word .docx files only.";
                    return RedirectToSettings();
                }

                using var stream = file.OpenReadStream();

                wordRows.AddRange(
                    _wordImportService.ReadOfferings(stream));
            }

            wordRows = wordRows
    .Where(r => r.OfferingDate.Year == ImportYear)
    .ToList();

            if (wordRows.Count > 500)
            {
                ErrorMessage = "The documents contain too many records. Please split them into smaller batches.";
                return RedirectToSettings();
            }

            var existingEntries = await _db.OfferingEntries
                .AsNoTracking()
                .ToListAsync();

            var importedKeys = new HashSet<string>();

            PreviewRows = wordRows
                .OrderBy(r => r.OfferingDate)
                .ThenBy(r => r.OfferingType)
                .ToList();

            foreach (var row in PreviewRows)
            {
                bool correctDay =
                    row.OfferingType == "Wednesday"
                        ? row.OfferingDate.DayOfWeek == DayOfWeek.Wednesday
                        : row.OfferingDate.DayOfWeek == DayOfWeek.Sunday;

                string duplicateKey =
                    $"{row.OfferingType}-{row.OfferingDate:yyyy-MM-dd}";

                bool alreadyExists = existingEntries.Any(e =>
                    e.OfferingType == row.OfferingType &&
                    e.OfferingDate.Date == row.OfferingDate.Date);

                bool repeatedInDocuments =
                    !importedKeys.Add(duplicateKey);

                row.IsDuplicate = alreadyExists || repeatedInDocuments;

                row.Status = !correctDay
                    ? "Invalid service date — will be skipped"
                    : row.IsDuplicate
                        ? "Already exists — will be skipped"
                        : "Ready to import";
            }

            if (PreviewRows.Count == 0)
            {
                ErrorMessage = "No offering amounts were found in the Word documents.";
            }
        }
        catch (Exception)
        {
            ErrorMessage = "The Word documents could not be read. Please check that they are valid .docx files.";
        }

        return RedirectToSettings();
    }


    private int GetMonthFromFileName(string fileName)
    {
        string name = Path.GetFileNameWithoutExtension(fileName);

        string[] words = name.Split(
            new[] { ' ', '-', '_', '.', '(', ')' },
            StringSplitOptions.RemoveEmptyEntries);

        for (int month = 1; month <= 12; month++)
        {
            string fullName =
                CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month);

            string abbreviatedName =
                CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(month);

            if (words.Any(word =>
                word.Equals(fullName, StringComparison.OrdinalIgnoreCase) ||
                word.Equals(abbreviatedName, StringComparison.OrdinalIgnoreCase) ||
                (month == 2 && word.Equals("Febuary", StringComparison.OrdinalIgnoreCase))))
            {
                return month;
            }
        }

        return 0;
    }

    private async Task MarkDisabledImportRowsAsync()
    {
        if (!PreviewRows.Any(row => row.OfferingType is "Loan" or "School"))
            return;

        var settings = await _db.ChurchSettings.AsNoTracking().FirstOrDefaultAsync();
        foreach (var row in PreviewRows)
        {
            if ((row.OfferingType == "Loan" && settings?.EnableLoanOffering == false) ||
                (row.OfferingType == "School" && settings?.EnableSchoolOffering == false))
            {
                row.Status = "Disabled in Settings — enable or remove from import";
                ErrorMessage = "The import contains a disabled offering type. Enable it or remove those rows and preview again.";
            }
        }
    }

    private string GetImportDuplicateKey(DateTime date, string offeringType)
    {
        bool isMonthly =
            offeringType == "Loan" ||
            offeringType == "School";

        return isMonthly
            ? $"{offeringType}-{date.Year}-{date.Month}"
            : $"{offeringType}-{date:yyyy-MM-dd}";
    }


    public async Task<IActionResult> OnPostImportAsync()
    {
        List<ExcelOfferingImportRow>? importRows = null;
        if (ModelState.IsValid && Guid.TryParseExact(ImportPreviewKey, "N", out _))
        {
            lock (PreviewClaimLock)
            {
                var cacheKey = $"ImportPreview:{ImportPreviewKey}";
                if (_memoryCache.TryGetValue(cacheKey, out importRows))
                    _memoryCache.Remove(cacheKey);
            }
        }

        if (importRows == null || importRows.Count == 0)
        {
            ErrorMessage = "The import preview is invalid, expired, or already used. Please preview the file again.";
            return RedirectToSettings();
        }

        if (importRows.Count > 500)
        {
            ErrorMessage = "The import contains too many records.";
            return RedirectToSettings();
        }

        var settings = await _db.ChurchSettings.AsNoTracking().FirstOrDefaultAsync();
        if (importRows.Any(row => (row.OfferingType == "Loan" && settings?.EnableLoanOffering == false) ||
                                  (row.OfferingType == "School" && settings?.EnableSchoolOffering == false)))
        {
            PreviewRows.Clear();
            ErrorMessage = "The import contains an offering type disabled in Settings. Enable it or remove those rows and preview again.";
            return RedirectToSettings();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var existingEntries = await _db.OfferingEntries
            .Where(e => e.OfferingDate.Year >= 2000 &&
                        e.OfferingDate.Year <= 2100)
            .ToListAsync();

        var importedKeys = new HashSet<string>();
        int importedCount = 0;
        int skippedCount = 0;

        foreach (var row in importRows)
        {
            if (row.Amount <= 0 ||
                row.OfferingDate.Year < 2000 ||
                row.OfferingDate.Year > 2100)
            {
                skippedCount++;
                continue;
            }

            bool isSunday =
                row.OfferingType == "SundayMorning" ||
                row.OfferingType == "SundayNight";

            bool isWednesday =
                row.OfferingType == "Wednesday";

            bool isMonthly =
                row.OfferingType == "Loan" ||
                row.OfferingType == "School";

            bool isSpecial = row.OfferingType == "Special";

            if (!isSunday && !isWednesday && !isMonthly && !isSpecial)
            {
                skippedCount++;
                continue;
            }

            if (isSunday &&
                row.OfferingDate.DayOfWeek != DayOfWeek.Sunday)
            {
                skippedCount++;
                continue;
            }

            if (isWednesday &&
                row.OfferingDate.DayOfWeek != DayOfWeek.Wednesday)
            {
                skippedCount++;
                continue;
            }

            string duplicateKey = isMonthly
                ? $"{row.OfferingType}-{row.OfferingDate.Year}-{row.OfferingDate.Month}"
                : $"{row.OfferingType}-{row.OfferingDate:yyyy-MM-dd}";

            bool alreadyExists = existingEntries.Any(e =>
            {
                if (e.OfferingType != row.OfferingType)
                    return false;

                return isMonthly
                    ? e.OfferingDate.Year == row.OfferingDate.Year &&
                      e.OfferingDate.Month == row.OfferingDate.Month
                    : e.OfferingDate.Date == row.OfferingDate.Date;
            });

            if (!isSpecial && (alreadyExists || !importedKeys.Add(duplicateKey)))
            {
                skippedCount++;
                continue;
            }

            int? weekNumber = isSunday || isWednesday
                ? CalculateWeekNumber(row.OfferingDate)
                : null;

            _db.OfferingEntries.Add(new OfferingEntry
            {
                OfferingDate = row.OfferingDate,
                OfferingType = row.OfferingType,
                WeekNumber = weekNumber,
                Amount = row.Amount,
                Notes = row.Notes ?? "Imported from external source"
            });

            importedCount++;
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["ImportSuccessMessage"] =
            $"Import completed! {importedCount} entries imported and {skippedCount} skipped.";

        return Redirect("/Settings#import-old-offerings");
    }

    private int CalculateWeekNumber(DateTime date)
    {
        DateTime firstDay = new DateTime(
            date.Year, date.Month, 1);

        int daysUntilSunday =
            ((int)DayOfWeek.Sunday -
             (int)firstDay.DayOfWeek + 7) % 7;

        DateTime firstSunday =
            firstDay.AddDays(daysUntilSunday);

        int daysUntilWednesday =
            ((int)DayOfWeek.Wednesday -
             (int)firstDay.DayOfWeek + 7) % 7;

        DateTime firstWednesday =
            firstDay.AddDays(daysUntilWednesday);

        DateTime firstService =
            firstSunday < firstWednesday
                ? firstSunday
                : firstWednesday;

        int calculatedWeek = 1;

        for (DateTime day = firstService.AddDays(1);
             day <= date.Date;
             day = day.AddDays(1))
        {
            if (day.DayOfWeek == DayOfWeek.Sunday)
            {
                calculatedWeek++;
            }
        }

        return calculatedWeek;
    }
}
