namespace FinSight.Core.Models;

/// <summary>Divides a portion of an asset's value to a user (by percentage).</summary>
public sealed class AssetAssignment
{
    public int AssetAssignmentId { get; set; }
    public int AssetId { get; set; }
    public int UserId { get; set; }

    /// <summary>Display name of the assigned user (read-only; populated by queries).</summary>
    public string? UserName { get; set; }

    /// <summary>Percentage of the asset's value assigned to the user (0–100).</summary>
    public decimal Percent { get; set; }

    /// <summary>Share count assigned to the user for share-based assets.</summary>
    public decimal? ShareQuantity { get; set; }
}
