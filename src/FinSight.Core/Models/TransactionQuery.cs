namespace FinSight.Core.Models;

/// <summary>Columns that transaction queries can be sorted by. Names map directly
/// to the whitelist keys understood by <c>usp_Transaction_GetByAccount</c>.</summary>
public enum TransactionSortColumn
{
    PostedDate,
    Description,
    Amount,
    Category,
    Account,
    Type,
    For
}

/// <summary>A single sort instruction (column + direction).</summary>
public readonly record struct TransactionSort(TransactionSortColumn Column, bool Descending = false);

/// <summary>
/// Server-side filter + sort specification for retrieving transactions.
/// All filters are optional; sorting supports up to three columns (additional
/// entries are ignored by the data layer).
/// </summary>
public sealed class TransactionQuery
{
    /// <summary>Filter to a specific account. When null, all accounts owned by
    /// <see cref="OwnerUserId"/> are included.</summary>
    public int? AccountId { get; set; }

    /// <summary>Owner scope, required when <see cref="AccountId"/> is null so that
    /// only the user's own accounts are returned.</summary>
    public int? OwnerUserId { get; set; }

    /// <summary>Inclusive lower bound on the posted date.</summary>
    public DateTime? FromDate { get; set; }

    /// <summary>Inclusive upper bound on the posted date.</summary>
    public DateTime? ToDate { get; set; }

    /// <summary>Filter to a specific category. Ignored when <see cref="UncategorizedOnly"/> is true.</summary>
    public int? CategoryId { get; set; }

    /// <summary>When true, only transactions with no category are returned.</summary>
    public bool UncategorizedOnly { get; set; }

    /// <summary>Inclusive lower bound on the (signed) amount.</summary>
    public decimal? MinAmount { get; set; }

    /// <summary>Inclusive upper bound on the (signed) amount.</summary>
    public decimal? MaxAmount { get; set; }

    /// <summary>Optional row cap. Null returns all matching rows.</summary>
    public int? Top { get; set; }

    /// <summary>Sort instructions in priority order. Only the first three are applied.</summary>
    public IReadOnlyList<TransactionSort> Sorts { get; set; } = Array.Empty<TransactionSort>();
}
