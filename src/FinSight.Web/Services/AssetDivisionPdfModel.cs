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
    IReadOnlyList<AssetDivisionPdfPersonBreakdown> PersonBreakdowns);

public sealed record AssetDivisionPdfUserRow(
    string UserName, string Color, decimal SharedValue, decimal PctOfDivision,
    decimal OutrightValue, decimal TotalValue);

/// <summary>One person's holdings: two by-type pies (liquid/semi/stock and physical) plus the assets they receive.</summary>
public sealed record AssetDivisionPdfPersonBreakdown(
    string UserName, string Color, decimal Total, decimal PctOfTotal,
    IReadOnlyList<AssetDivisionPdfSlice> LiquidSlices,
    IReadOnlyList<AssetDivisionPdfSlice> PhysicalSlices,
    decimal LiquidTotal,
    decimal LiquidPctOfTotal,
    decimal PhysicalTotal,
    decimal PhysicalPctOfTotal,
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
    bool Excluded);

public sealed record AssetDivisionPdfStockAssetRow(
    string AssetName,
    decimal SharePrice,
    DateTime? SharePriceAsOf,
    decimal MaritalShares,
    decimal Percent,
    decimal PersonShares,
    decimal Amount,
    bool Excluded,
    bool IsUnvestedStock);

public sealed record AssetDivisionPdfSlice(string Label, string Color, decimal Percent, decimal Value, string SvgPath);
