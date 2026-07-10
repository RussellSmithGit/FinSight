using FinSight.Core.Models;

namespace FinSight.Core.Abstractions;

public interface ITransactionRepository
{
    Task<ImportResult> BulkImportAsync(int accountId, string importBatchId, IReadOnlyList<Transaction> transactions, CancellationToken ct = default);
    Task<IReadOnlyList<Transaction>> GetByAccountAsync(int accountId, int top = 100, CancellationToken ct = default);
    Task<IReadOnlyList<Transaction>> GetByAccountAsync(TransactionQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<Transaction>> GetByCategoryAsync(int ownerUserId, int categoryId, CancellationToken ct = default);

    /// <summary>Returns every transaction whose "for" owner is the given user (ForUserId match),
    /// across all accounts. Used by the User Admin page to show what is linked to a user.</summary>
    Task<IReadOnlyList<Transaction>> GetByForUserAsync(int forUserId, CancellationToken ct = default);
    Task<TransactionFilterStats> GetFilterStatsAsync(int? accountId, int? ownerUserId, CancellationToken ct = default);

    /// <summary>Returns the per-account/per-category debit &amp; credit totals for the dashboard,
    /// scoped to the given owner and optionally narrowed by posted-date range, owner ("for whom")
    /// and frequency. When <paramref name="forKind"/> is <see cref="TransactionForKind.User"/>,
    /// <paramref name="forUserId"/> selects the specific user.</summary>
    Task<IReadOnlyList<DashboardCell>> GetDashboardMatrixAsync(
        int ownerUserId, DateTime? fromDate, DateTime? toDate,
        TransactionForKind? forKind, int? forUserId, PurchaseKind? purchaseKind,
        CancellationToken ct = default);

    /// <summary>Returns the per-category, per-"for whom" transaction count and signed amount sum
    /// for the given owner, optionally narrowed by posted-date range. Used by the Reports page,
    /// which pivots the buckets into one row per category with a column per "for" user.</summary>
    Task<IReadOnlyList<ReportCategoryCell>> GetReportCategoryMatrixAsync(
        int ownerUserId, DateTime? fromDate, DateTime? toDate, CancellationToken ct = default);
    Task<PurchaseKind> SetCategoryAsync(long transactionId, int? categoryId, int ownerUserId, CancellationToken ct = default);
    Task SetPurchaseKindAsync(long transactionId, PurchaseKind purchaseKind, int ownerUserId, CancellationToken ct = default);
    Task SetForWhomAsync(long transactionId, TransactionForKind forKind, int? forUserId, int ownerUserId, CancellationToken ct = default);

    /// <summary>Sets the transfer from/to users for a transaction (only meaningful for Transfer-typed
    /// categories). Either side may be null to denote an external, non-app party.</summary>
    Task SetTransferAsync(long transactionId, int? fromUserId, int? toUserId, int ownerUserId, CancellationToken ct = default);
}
