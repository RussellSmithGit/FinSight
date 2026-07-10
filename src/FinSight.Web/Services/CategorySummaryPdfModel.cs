namespace FinSight.Web.Services;

/// <summary>One row in the Category Summary PDF: a category with its transaction count and amount total.</summary>
public sealed record CategorySummaryPdfRow(string Category, string? Type, int TxnCount, decimal Total);

/// <summary>Data for the Category Summary PDF — every category with its total transaction count and amount sum.</summary>
public sealed record CategorySummaryPdfModel(string OwnerName, IReadOnlyList<CategorySummaryPdfRow> Categories);
