namespace FinSight.Core.Models;

/// <summary>
/// A free-form income or expense line added on the Annual Estimate page and persisted per owner.
/// Income entries have no bucket; expense entries carry a priority bucket for labelling.
/// </summary>
public sealed class EstimateCustomEntry
{
    public int CustomEntryId { get; set; }
    public int OwnerUserId { get; set; }

    /// <summary>True for an income line; false for an expense line. Ignored when <see cref="IsTransfer"/> is true.</summary>
    public bool IsIncome { get; set; }

    /// <summary>
    /// True for a transfer line (money moving <see cref="FromUserId"/> → <see cref="ToUserId"/>). A transfer is
    /// an expense for the From user and income for the To user; either side may be null (external).
    /// </summary>
    public bool IsTransfer { get; set; }

    public string Description { get; set; } = string.Empty;

    /// <summary>Positive magnitude of the annual amount (income or expense).</summary>
    public decimal AnnualAmount { get; set; }

    /// <summary>Priority bucket for expenses (null for income). Matches the Annual Estimate bucket ordinal.</summary>
    public int? Bucket { get; set; }

    /// <summary>Who the entry is for, mirroring transaction "for whom" semantics.</summary>
    public TransactionForKind ForKind { get; set; } = TransactionForKind.All;

    /// <summary>The specific user when <see cref="ForKind"/> is <see cref="TransactionForKind.User"/>.</summary>
    public int? ForUserId { get; set; }

    /// <summary>Transfer source user (null = external). Only meaningful when <see cref="IsTransfer"/> is true.</summary>
    public int? FromUserId { get; set; }

    /// <summary>Transfer destination user (null = external). Only meaningful when <see cref="IsTransfer"/> is true.</summary>
    public int? ToUserId { get; set; }
}
