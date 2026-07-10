namespace FinSight.Web.Services;

/// <summary>
/// User-chosen mapping between CSV columns and transaction fields.
/// Supports either a single signed Amount column, or separate Debit/Credit columns.
/// </summary>
public sealed class CsvColumnMapping
{
    public string? DateColumn { get; set; }
    public string? DescriptionColumn { get; set; }
    public string? AmountColumn { get; set; }
    public string? DebitColumn { get; set; }
    public string? CreditColumn { get; set; }

    /// <summary>Optional column describing the transaction type (e.g. "Payment", "Sale").</summary>
    public string? TypeColumn { get; set; }

    /// <summary>Optional column holding a user-facing category name.</summary>
    public string? CategoryColumn { get; set; }

    /// <summary>Optional column holding a parent-category name (forms a category hierarchy on import).</summary>
    public string? ParentCategoryColumn { get; set; }

    /// <summary>Optional column identifying who the transaction is for (an app user name, or None/All/Both/50/50).</summary>
    public string? OwnerColumn { get; set; }

    /// <summary>Optional column identifying how frequently the purchase recurs (Regular, One-Time, Annually, Monthly, Quarterly, Sporadic).</summary>
    public string? FrequencyColumn { get; set; }

    /// <summary>
    /// Comma/semicolon separated keyword(s) that identify a "payment" row when a Type column
    /// is mapped. Matching is case-insensitive and substring-based. When a row's type matches,
    /// the amount is normalized to positive; otherwise it is negative. Defaults to "Payment".
    /// </summary>
    public string PaymentTypeValues { get; set; } = "Payment";

    /// <summary>When true, the sign of the resulting amount is flipped (e.g. credit card statements).</summary>
    public bool NegateAmount { get; set; }
}
