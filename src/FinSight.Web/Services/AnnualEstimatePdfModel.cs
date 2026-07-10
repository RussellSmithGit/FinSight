namespace FinSight.Web.Services;

/// <summary>Flattened, presentation-ready data for the Annual Estimate PDF.</summary>
public sealed record AnnualEstimatePdfModel(
    string ForLabel,
    string PeriodLabel,
    IReadOnlyList<AnnualPdfBucketRow> Buckets,
    IReadOnlyList<AnnualPdfCategoryRow> Categories,
    IReadOnlyList<AnnualPdfPieSlice> PieSlices,
    IReadOnlyList<AnnualPdfIncomeRow> IncomeRows,
    IReadOnlyList<AnnualPdfCustomRow> CustomExpenses,
    IReadOnlyList<AnnualPdfTransferRow> Transfers,
    AnnualPdfSummary Summary);

public sealed record AnnualPdfBucketRow(
    string Label, string Color, decimal Monthly, decimal Annual, decimal RunningTotal);

public sealed record AnnualPdfCategoryRow(
    string Category, string Priority, string Color, int TxnCount, decimal Total, decimal Monthly, decimal Annual);

public sealed record AnnualPdfPieSlice(string Label, string Color, decimal Percent, string SvgPath);

/// <summary>One income source row (a category, or a manually added entry). Annual is signed (positive).</summary>
public sealed record AnnualPdfIncomeRow(string Label, string Color, decimal Annual, bool IsManual);

/// <summary>A manually added expense line. Monthly/Annual are signed (negative) for direct rendering.</summary>
public sealed record AnnualPdfCustomRow(string Description, string Note, decimal Monthly, decimal Annual);

/// <summary>A transfer line. Monthly/Annual are signed: negative when it's an expense (out), positive when income (in).</summary>
public sealed record AnnualPdfTransferRow(string Category, string FromName, string ToName, string Direction, decimal Monthly, decimal Annual);

/// <summary>Pre-computed expense / income / net totals (all signed: expenses negative, income positive).</summary>
public sealed record AnnualPdfSummary(
    decimal TotalExpenseMonthly, decimal TotalExpenseAnnual,
    decimal TotalIncomeMonthly, decimal TotalIncomeAnnual,
    decimal DeltaMonthly, decimal DeltaAnnual,
    decimal NetMonthly, decimal NetAnnual);
