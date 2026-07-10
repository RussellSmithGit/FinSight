namespace FinSight.Core.Models;

/// <summary>
/// Aggregate bounds for the transactions available under a given account/owner scope.
/// Used to initialise the amount-range slider and constrain the From/To date pickers so the
/// user can only pick values that actually exist in the data.
/// </summary>
public sealed class TransactionFilterStats
{
    public decimal? MinAmount { get; init; }
    public decimal? MaxAmount { get; init; }
    public DateTime? MinDate { get; init; }
    public DateTime? MaxDate { get; init; }
    public int TransactionCount { get; init; }
}
