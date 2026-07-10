namespace FinSight.Core.Models;

/// <summary>A category classification (e.g. Expense, Income, Transfer, Investment).</summary>
public class CategoryType
{
    public int CategoryTypeId { get; set; }
    public string Name { get; set; } = string.Empty;
}
