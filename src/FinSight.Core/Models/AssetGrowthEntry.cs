namespace FinSight.Core.Models;

/// <summary>
/// One asset-growth data point for a specific asset and year.
/// Ending balance is computed in the UI/service from the input components.
/// </summary>
public sealed class AssetGrowthEntry
{
    public int AssetGrowthEntryId { get; set; }
    public int AssetId { get; set; }
    public int OwnerUserId { get; set; }
    public int Year { get; set; }
    public decimal StartingBalance { get; set; }
    public decimal MyContribution { get; set; }
    public decimal EmployerContribution { get; set; }
    public decimal ChangeInValue { get; set; }
    public decimal Dividends { get; set; }
}
