namespace FinSight.Web.Services;

public sealed record AssetGrowthPdfModel(
    string AssetName,
    IReadOnlyList<AssetGrowthPdfYearRow> Rows,
    decimal? AnnualizedReturnPct,
    DateTime GeneratedAtUtc);

public sealed record AssetGrowthPdfYearRow(
    int Year,
    decimal StartingBalance,
    decimal MyContribution,
    decimal EmployerContribution,
    decimal ChangeInValue,
    decimal EndingBalance,
    decimal? AnnualReturnPct);
