using FinSight.Core.Models;

namespace FinSight.Web.Services;

/// <summary>One category row in a grouped Category Summary PDF section.</summary>
public sealed record CategorySummaryPdfRow(
    string Category,
    CategoryPriority? Priority,
    int TxnCount,
    decimal Total,
    decimal Person1Total,
    decimal Person2Total);

/// <summary>A grouped section in the Category Summary PDF (Expenses, Transfers, Income/Credit).</summary>
public sealed record CategorySummaryPdfSection(string Title, string? Subtitle, IReadOnlyList<CategorySummaryPdfRow> Rows);

/// <summary>Data for the grouped Category Summary PDF.</summary>
public sealed record CategorySummaryPdfModel(
    string OwnerName,
    string Person1Label,
    string Person2Label,
    int ExpenseYear,
    IReadOnlyList<CategorySummaryPdfSection> Sections,
    string ReportTitle = "FinSight — Category Summary",
    string? ReportContext = null);
