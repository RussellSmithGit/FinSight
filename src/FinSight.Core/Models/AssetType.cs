namespace FinSight.Core.Models;

/// <summary>A dynamic, owner-scoped asset classification (e.g. High Yield Savings, 401k, Stock, Physical).</summary>
public sealed class AssetType
{
    public int AssetTypeId { get; set; }
    public int OwnerUserId { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>Default liquid/physical flag applied to new assets of this type.</summary>
    public bool IsLiquidDefault { get; set; } = true;
}
