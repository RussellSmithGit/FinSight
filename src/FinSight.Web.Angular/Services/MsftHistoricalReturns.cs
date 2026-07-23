namespace FinSight.Web.Services;

/// <summary>
/// A bundled, static dataset of Microsoft (MSFT) approximate calendar-year total
/// returns. Bundling the figures keeps the 401k what-if page deterministic and
/// available offline (no external market-data dependency).
/// </summary>
public static class MsftHistoricalReturns
{
    /// <summary>Approximate MSFT calendar-year total return, keyed by year (percent).</summary>
    public static readonly IReadOnlyList<(int Year, decimal ReturnPct)> AnnualReturns = new List<(int, decimal)>
    {
        (2000, -62.8m), (2001, 52.7m), (2002, -22.0m), (2003, 6.8m),
        (2004, 8.9m),  (2005, -0.9m), (2006, 15.8m),  (2007, 20.8m),
        (2008, -44.4m),(2009, 60.5m), (2010, -6.5m),  (2011, -4.5m),
        (2012, 5.8m),  (2013, 44.3m), (2014, 27.6m),  (2015, 22.7m),
        (2016, 15.1m), (2017, 40.2m), (2018, 20.8m),  (2019, 57.6m),
        (2020, 42.5m), (2021, 52.5m), (2022, -28.0m), (2023, 58.2m),
    };

    /// <summary>The arithmetic mean of the bundled annual returns (percent).</summary>
    public static decimal AverageReturnPct =>
        AnnualReturns.Count == 0 ? 0m : Math.Round(AnnualReturns.Average(r => r.ReturnPct), 2);

    /// <summary>The lowest annual return in the dataset (percent).</summary>
    public static decimal MinReturnPct => AnnualReturns.Count == 0 ? 0m : AnnualReturns.Min(r => r.ReturnPct);

    /// <summary>The highest annual return in the dataset (percent).</summary>
    public static decimal MaxReturnPct => AnnualReturns.Count == 0 ? 0m : AnnualReturns.Max(r => r.ReturnPct);

    /// <summary>The earliest and latest years covered by the dataset.</summary>
    public static (int First, int Last) YearRange =>
        AnnualReturns.Count == 0 ? (0, 0) : (AnnualReturns.Min(r => r.Year), AnnualReturns.Max(r => r.Year));
}
