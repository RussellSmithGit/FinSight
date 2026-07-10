namespace FinSight.Core.Models;

public class Transaction
{
    public long TransactionId { get; set; }
    public int AccountId { get; set; }
    public DateTime PostedDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public string? AccountName { get; set; }

    /// <summary>Parent category name parsed from a CSV import; used only to resolve the category hierarchy during import (not persisted directly).</summary>
    public string? ParentCategoryName { get; set; }

    /// <summary>Defaults to <see cref="PurchaseKind.None"/>; an unset transaction inherits its category's default purchase kind.</summary>
    public PurchaseKind PurchaseKind { get; set; } = PurchaseKind.None;

    /// <summary>Who this transaction is for (nobody, everyone, or a specific user).</summary>
    public TransactionForKind ForKind { get; set; } = TransactionForKind.None;

    /// <summary>The specific user this transaction is for, when <see cref="ForKind"/> is <see cref="TransactionForKind.User"/>.</summary>
    public int? ForUserId { get; set; }

    /// <summary>Display name of the user this transaction is for (resolved from <see cref="ForUserId"/>).</summary>
    public string? ForUserName { get; set; }

    /// <summary>For Transfer-typed transactions: the user the money moves from (an expense for them). Null = external party.</summary>
    public int? FromUserId { get; set; }

    /// <summary>Display name resolved from <see cref="FromUserId"/>.</summary>
    public string? FromUserName { get; set; }

    /// <summary>For Transfer-typed transactions: the user the money moves to (income for them). Null = external party.</summary>
    public int? ToUserId { get; set; }

    /// <summary>Display name resolved from <see cref="ToUserId"/>.</summary>
    public string? ToUserName { get; set; }

    public string? ImportBatchId { get; set; }
    public DateTime CreatedUtc { get; set; }
}
