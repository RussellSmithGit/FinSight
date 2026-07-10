namespace FinSight.Core.Models;

/// <summary>Who a transaction is for: nobody in particular, everyone, both, a 50/50 split, or a specific user.</summary>
public enum TransactionForKind : byte
{
    None = 0,
    All = 1,
    User = 2,
    Both = 3,
    Split5050 = 4
}
