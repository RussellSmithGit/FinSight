namespace FinSight.Core.Models;

/// <summary>
/// Controls which application pages are visible to a given security level.
/// </summary>
public class PagePermission
{
    public int PagePermissionId { get; set; }
    public int SecurityLevelId { get; set; }
    /// <summary>Logical page key, e.g. "import", "reports", "admin.security".</summary>
    public string PageKey { get; set; } = string.Empty;
    public bool CanView { get; set; }
}
