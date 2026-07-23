namespace FinSight.Web.Services;

/// <summary>Flattened, presentation-ready data for the Spousal Support what-if PDF.</summary>
public sealed record SpousalSupportPdfModel(
    decimal AnnualAmount,
    decimal MonthlyPayment,
    int Years,
    decimal TotalNominal,
    decimal PartialShare,
    decimal RemainingMonthly,
    IReadOnlyList<SpousalPdfFullRow> FullRows,
    IReadOnlyList<SpousalPdfPartialRow> PartialRows);

/// <summary>One rate row of the full lump-sum buyout scenario.</summary>
public sealed record SpousalPdfFullRow(string Label, decimal RatePct, decimal Lump, decimal Savings);

/// <summary>One rate row of the partial lump + remainder-paid-monthly scenario.</summary>
public sealed record SpousalPdfPartialRow(string Label, decimal RatePct, decimal Lump, decimal TotalPaid);
