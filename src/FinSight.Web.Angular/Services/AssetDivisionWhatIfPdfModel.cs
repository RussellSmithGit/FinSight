namespace FinSight.Web.Services;

public sealed record AssetDivisionWhatIfPdfModel(
    string PersonName,
    string OtherPersonName,
    decimal TotalAssetValue,
    decimal BaselineTotal,
    decimal Scenario1Total,
    decimal Scenario2Total,
    decimal Scenario3Total,
    IReadOnlyList<AssetDivisionWhatIfPdfGroup> Groups);

public sealed record AssetDivisionWhatIfPdfGroup(
    string Label,
    decimal GroupTotalValue,
    decimal BaselineAmount,
    decimal Scenario1Amount,
    decimal Scenario2Amount,
    decimal Scenario3Amount,
    IReadOnlyList<AssetDivisionWhatIfPdfRow> Rows);

public sealed record AssetDivisionWhatIfPdfRow(
    string AssetName,
    string AssetTypeName,
    decimal AssetValue,
    decimal BaselinePercent,
    decimal Scenario1Percent,
    decimal Scenario2Percent,
    decimal Scenario3Percent);
