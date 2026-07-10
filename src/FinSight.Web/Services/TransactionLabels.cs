using FinSight.Core.Models;

namespace FinSight.Web.Services;

/// <summary>Shared display helpers for transaction frequency (purchase kind) and owner ("for") values.</summary>
public static class TransactionLabels
{
    /// <summary>Selectable frequency values, in display order. None means "unset" (inherits the category default).</summary>
    public static readonly PurchaseKind[] Frequencies =
    {
        PurchaseKind.None, PurchaseKind.Regular, PurchaseKind.OneTime, PurchaseKind.Annual,
        PurchaseKind.SemiAnnual, PurchaseKind.Quarterly, PurchaseKind.Monthly, PurchaseKind.Sporadic
    };

    public static string FrequencyLabel(PurchaseKind kind) => kind switch
    {
        PurchaseKind.None => "None",
        PurchaseKind.OneTime => "One-Time",
        PurchaseKind.Regular => "Regular",
        PurchaseKind.Annual => "Annually",
        PurchaseKind.SemiAnnual => "Every 6 months",
        PurchaseKind.Monthly => "Monthly",
        PurchaseKind.Quarterly => "Quarterly",
        PurchaseKind.Sporadic => "Sporadic",
        _ => kind.ToString()
    };

    /// <summary>Human-readable label for the non-user owner kinds.</summary>
    public static string ForKindLabel(TransactionForKind kind) => kind switch
    {
        TransactionForKind.None => "None",
        TransactionForKind.All => "All",
        TransactionForKind.Both => "Both",
        TransactionForKind.Split5050 => "50/50",
        _ => kind.ToString()
    };
}
