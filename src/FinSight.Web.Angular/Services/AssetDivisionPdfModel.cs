namespace FinSight.Web.Services;

/// <summary>Flattened, presentation-ready data for the Asset Division PDF.</summary>
public sealed record AssetDivisionPdfModel(
    decimal TotalAssetValue,
    decimal DivisionValue,
    decimal OutrightValue,
    string? EstimatedDivorceDate,
    string? StockValuation,
    IReadOnlyList<AssetDivisionPdfUserRow> Users,
    IReadOnlyList<AssetDivisionPdfSlice> DivisionSlices,
    IReadOnlyList<AssetDivisionPdfCategoryColumn> CategoryColumns,
    IReadOnlyList<AssetDivisionPdfPersonBreakdown> PersonBreakdowns,
    string? ScenarioLabel);

public sealed record AssetDivisionPdfUserRow(
    string UserName, string Color, decimal SharedValue, decimal PctOfDivision,
    decimal OutrightValue, decimal TotalValue);

/// <summary>One person's holdings: two by-type pies (liquid/semi/stock and physical) plus the assets they receive.</summary>
public sealed record AssetDivisionPdfPersonBreakdown(
    string UserName, string Color, decimal Total,
    IReadOnlyList<AssetDivisionPdfSlice> LiquidSlices,
    IReadOnlyList<AssetDivisionPdfSlice> PhysicalSlices,
    decimal LiquidTotal,
    decimal PhysicalTotal,
    IReadOnlyList<AssetDivisionPdfPersonAssetRow> Assets,
    IReadOnlyList<AssetDivisionPdfAssetGroup> AssetGroups);

public sealed record AssetDivisionPdfAssetGroup(
    string Label,
    bool IsStock,
    IReadOnlyList<AssetDivisionPdfCashAssetRow> CashAssets,
    IReadOnlyList<AssetDivisionPdfStockAssetRow> StockAssets);

public sealed record AssetDivisionPdfPersonAssetRow(
    string AssetName,
    string AssetType,
    decimal AssetTotal,
    decimal Percent,
    decimal Amount,
    bool Excluded,
    string LiquidityCategory,
    bool IsShareBased,
    decimal? TotalUnvestedShares,
    decimal? MaritalShares,
    decimal? PersonShares);

public sealed record AssetDivisionPdfCashAssetRow(
    string AssetName,
    decimal AssetTotal,
    decimal Percent,
    decimal Amount,
    bool Excluded,
    string? AssignedToUserName);

public sealed record AssetDivisionPdfStockAssetRow(
    string AssetName,
    decimal SharePrice,
    DateTime? SharePriceAsOf,
    decimal MaritalShares,
    decimal Percent,
    decimal PersonShares,
    decimal Amount,
    bool Excluded,
    bool IsUnvestedStock,
    string? AssignedToUserName);

public sealed record AssetDivisionPdfSlice(string Label, string Color, decimal Percent, decimal Value, string SvgPath);

public sealed record AssetDivisionPdfCategoryColumn(
    string Label,
    string? SubLabel,
    decimal TotalValue,
    decimal HalfValue,
    IReadOnlyList<AssetDivisionPdfCategoryUserPortion> UserPortions,
    IReadOnlyList<AssetDivisionPdfCategorySubValue> SubValues);

public sealed record AssetDivisionPdfCategoryUserPortion(
    string UserName,
    string Color,
    decimal Value);

public sealed record AssetDivisionPdfCategorySubValue(
    string Label,
    decimal Value);
