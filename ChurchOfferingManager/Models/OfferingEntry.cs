namespace ChurchOfferingManager.Models;

public class OfferingEntry
{
    public int Id { get; set; }

    // Date the offering was collected
    public DateTime OfferingDate { get; set; }

    // SundayMorning, SundayNight, Wednesday, Loan, School, or Special
    public string OfferingType { get; set; } = string.Empty;

    // Automatically assigned for weekly services
    public int? WeekNumber { get; set; }

    // Combined offering amount for that service
    public decimal Amount { get; set; }

    // Optional notes
    public string? Notes { get; set; }
}