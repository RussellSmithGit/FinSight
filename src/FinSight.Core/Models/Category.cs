namespace FinSight.Core.Models;

public class Category
{
    public int CategoryId { get; set; }
    public int OwnerUserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Color { get; set; }

    /// <summary>Optional parent category, forming a simple category hierarchy.</summary>
    public int? ParentCategoryId { get; set; }

    /// <summary>Display name of the parent category (read-only; populated by queries).</summary>
    public string? ParentCategoryName { get; set; }

    /// <summary>Sum of the amounts of all transactions assigned to this category (read-only; populated by queries).</summary>
    public decimal Total { get; set; }

    /// <summary>Optional category type (Expense/Income/Transfer/Investment).</summary>
    public int? CategoryTypeId { get; set; }

    /// <summary>Display name of the category type (read-only; populated by queries).</summary>
    public string? CategoryTypeName { get; set; }

    /// <summary>Default transaction type applied to transactions in this category whose type is None.</summary>
    public PurchaseKind? DefaultPurchaseKind { get; set; }

    /// <summary>Number of transactions assigned to this category (read-only; populated by queries).</summary>
    public int TransactionCount { get; set; }

    /// <summary>Number of distinct accounts this category appears in (read-only; populated by queries).</summary>
    public int AccountCount { get; set; }

    /// <summary>True when this category's spending is non-negotiable (e.g. property taxes, utilities, HOA dues).</summary>
    public bool Mandatory { get; set; }

    /// <summary>Optional spending priority level (Required → Luxury).</summary>
    public CategoryPriority? PriorityLevel { get; set; }
}
