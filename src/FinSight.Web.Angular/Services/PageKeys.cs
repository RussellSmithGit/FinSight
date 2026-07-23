namespace FinSight.Web.Services;

/// <summary>
/// Logical page keys used for security-level page-visibility configuration.
/// </summary>
public static class PageKeys
{
    public const string Home = "home";
    public const string Import = "import";
    public const string Transactions = "transactions";
    public const string Categories = "categories";
    public const string Links = "links";
    public const string Assets = "assets";
    public const string AssetsDivision = "assets.division";
    public const string AssetsDivisionWhatIf = "assets.division-whatif";
    public const string AssetsGrowth = "assets.growth";
    public const string AssetsMsftPrices = "assets.msft-prices";
    public const string Reports = "reports";
    public const string ReportsAnnual = "reports.annual";
    public const string ReportsSpousalSupport = "reports.spousal";
    public const string Reports401k = "reports.401k";
    public const string AdminSecurity = "admin.security";
    public const string AdminUsers = "admin.users";
    public const string Profile = "profile";

    public static readonly IReadOnlyDictionary<string, string> DisplayNames = new Dictionary<string, string>
    {
        [Home] = "Dashboard",
        [Import] = "Import",
        [Transactions] = "Transactions",
        [Categories] = "Categories",
        [Links] = "Payment Links",
        [Assets] = "Assets",
        [AssetsDivision] = "Asset Division",
        [AssetsDivisionWhatIf] = "Asset Division What-If",
        [AssetsGrowth] = "Asset Growth",
        [AssetsMsftPrices] = "Microsoft Stock Prices",
        [Reports] = "Reports",
        [ReportsAnnual] = "Annual Estimate",
        [ReportsSpousalSupport] = "Spousal Support",
        [Reports401k] = "Retirement What-If",
        [AdminSecurity] = "Security Admin",
        [AdminUsers] = "User Admin",
        [Profile] = "Profile",
    };
}
