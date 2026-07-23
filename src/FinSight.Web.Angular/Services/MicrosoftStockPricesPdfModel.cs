namespace FinSight.Web.Services;

public sealed record MicrosoftStockPricesPdfModel(
    IReadOnlyList<MicrosoftStockPricePdfRow> Rows,
    decimal? AnnualizedReturnPct,
    DateTime GeneratedAtUtc);

public sealed record MicrosoftStockPricePdfRow(
    int Year,
    DateTime AsOfDate,
    decimal? Price,
    decimal? AnnualReturnPct);
