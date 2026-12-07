using ChurchOfferingManager.Data;
using Microsoft.EntityFrameworkCore;

namespace ChurchOfferingManager.Services;

public sealed record ReportBranding(string? LogoFileName, string? LogoPath, string? ChurchName)
{
    public static async Task<ReportBranding> LoadAsync(ApplicationDbContext db, IWebHostEnvironment environment)
    {
        var settings = await db.ChurchSettings.AsNoTracking().FirstOrDefaultAsync();
        var fileName = settings?.LogoFileName;
        if (settings?.ShowReportLogo != false && !string.IsNullOrWhiteSpace(fileName))
        {
            var path = Path.Combine(environment.WebRootPath, "uploads", fileName);
            if (File.Exists(path))
                return new ReportBranding(fileName, path, null);
        }

        var churchName = settings?.ShowReportChurchName != false
            ? (string.IsNullOrWhiteSpace(settings?.ChurchName) ? "Church" : settings.ChurchName.Trim())
            : null;
        return new ReportBranding(null, null, churchName);
    }
}
