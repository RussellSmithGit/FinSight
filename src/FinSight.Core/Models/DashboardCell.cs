namespace FinSight.Core.Models;

/// <summary>
/// One aggregated debit/credit bucket for an account + category pair, returned by
/// <c>usp_Dashboard_GetMatrix</c>. The dashboard holds the full set of cells in memory
/// and cross-filters them with the account/category checkboxes.
/// </summary>
public sealed class DashboardCell
{
    public int AccountId { get; set; }

    /// <summary>The category these amounts belong to, or null for uncategorized transactions.</summary>
    public int? CategoryId { get; set; }

    /// <summary>The "for whom" owner kind these amounts belong to.</summary>
    public TransactionForKind ForKind { get; set; }

    /// <summary>The owning user when <see cref="ForKind"/> is <see cref="TransactionForKind.User"/>; otherwise null.</summary>
    public int? ForUserId { get; set; }

    /// <summary>Total money out (stored negative; returned here as a positive magnitude).</summary>
    public decimal Debit { get; set; }

    /// <summary>Total money in.</summary>
    public decimal Credit { get; set; }
}
