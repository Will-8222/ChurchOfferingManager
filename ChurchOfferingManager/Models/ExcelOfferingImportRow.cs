namespace ChurchOfferingManager.Models;

public class ExcelOfferingImportRow
{
    public DateTime OfferingDate { get; set; }

    public string OfferingType { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public string? Notes { get; set; }

    public int? WeekNumber { get; set; }

    public bool IsDuplicate { get; set; }

    public string? Status { get; set; }
}