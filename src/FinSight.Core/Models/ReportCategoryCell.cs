namespace FinSight.Core.Models;

/// <summary>
/// One aggregated bucket for a category + "for whom" pair, returned by
/// <c>usp_Report_CategoryForMatrix</c>. The Reports page holds the full set of
/// cells in memory and pivots them into one row per category with a column per
/// "for" user, applying the Both / 50-50 weighting.
/// </summary>
public sealed class ReportCategoryCell
{
    /// <summary>The category these amounts belong to, or null for uncategorized transactions.</summary>
    public int? CategoryId { get; set; }

    /// <summary>Category display name, or null when uncategorized.</summary>
    public string? CategoryName { get; set; }

    /// <summary>The "for whom" owner kind these amounts belong to.</summary>
    public TransactionForKind ForKind { get; set; }

    /// <summary>The owning user when <see cref="ForKind"/> is <see cref="TransactionForKind.User"/>; otherwise null.</summary>
    public int? ForUserId { get; set; }

    /// <summary>For Transfer-typed transactions: the user the money moves from (an expense for them). Null = external.</summary>
    public int? FromUserId { get; set; }

    /// <summary>For Transfer-typed transactions: the user the money moves to (income for them). Null = external.</summary>
    public int? ToUserId { get; set; }

    /// <summary>The recurrence flag these amounts belong to (Monthly, Annual, etc.).</summary>
    public PurchaseKind PurchaseKind { get; set; }

    /// <summary>Number of transactions in this bucket.</summary>
    public int TxnCount { get; set; }

    /// <summary>Signed amount sum (debits negative, credits positive).</summary>
    public decimal Amount { get; set; }

    /// <summary>Earliest posted date within this bucket (used for per-category month spans).</summary>
    public DateTime? MinDate { get; set; }

    /// <summary>Latest posted date within this bucket (used for per-category month spans).</summary>
    public DateTime? MaxDate { get; set; }
}
