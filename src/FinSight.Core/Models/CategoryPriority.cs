namespace FinSight.Core.Models;

/// <summary>Spending priority of a category, from non-negotiable (Required) down to discretionary (Luxury).</summary>
public enum CategoryPriority : byte
{
    Required = 1,
    NeedToHave = 2,
    NiceToHave = 3,
    WantToHave = 4,
    Luxury = 5
}
