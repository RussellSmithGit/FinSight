namespace FinSight.Core.Models;

/// <summary>
/// Owner-scoped Microsoft stock price snapshot for a specific year.
/// Intended for year-over-year tracking using a common as-of date.
/// </summary>
public sealed class MicrosoftStockPrice
{
    public int MicrosoftStockPriceId { get; set; }
    public int OwnerUserId { get; set; }
    public int Year { get; set; }
    public DateTime AsOfDate { get; set; }
    public decimal Price { get; set; }
}
