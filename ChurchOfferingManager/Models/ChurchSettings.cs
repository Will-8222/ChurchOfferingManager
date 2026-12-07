
namespace ChurchOfferingManager.Models;

public class ChurchSettings
{
    public int Id { get; set; }

    public string ChurchName { get; set; } = "";

    public string? LogoFileName { get; set; }

    public bool ShowBranding { get; set; } = true;

    public bool ShowNavigationLogo { get; set; } = true;

    public bool ShowNavigationChurchName { get; set; } = true;

    public bool ShowReportLogo { get; set; } = true;

    public bool ShowReportChurchName { get; set; } = true;

    public bool EnableLoanOffering { get; set; } = true;

    public bool EnableSchoolOffering { get; set; } = true;
}
