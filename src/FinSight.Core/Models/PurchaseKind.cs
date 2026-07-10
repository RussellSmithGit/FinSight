namespace FinSight.Core.Models;

/// <summary>How frequently a transaction recurs. New transactions default to <see cref="None"/>;
/// an unset (None) transaction inherits its category's default purchase kind.</summary>
public enum PurchaseKind : byte
{
    None = 0,
    OneTime = 1,
    Regular = 2,
    Annual = 3,
    Monthly = 4,
    Quarterly = 5,
    Sporadic = 6,
    SemiAnnual = 7
}
