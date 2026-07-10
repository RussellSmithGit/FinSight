namespace FinSight.Core.Models;

/// <summary>A named holding with either a dollar value or share quantity valued at a price per share.</summary>
public sealed class Asset
{
    public int AssetId { get; set; }
    public int OwnerUserId { get; set; }

    public int? AssetTypeId { get; set; }

    /// <summary>Display name of the asset type (read-only; populated by queries).</summary>
    public string? AssetTypeName { get; set; }

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>True when the asset is liquid (cash-like); false when it is physical (car, home, etc.).</summary>
    public bool IsLiquid { get; set; } = true;

    public AssetLiquidityKind LiquidityKind { get; set; } = AssetLiquidityKind.Liquid;

    public AssetValueKind ValueKind { get; set; } = AssetValueKind.Dollar;

    public decimal Value { get; set; }

    /// <summary>The date the value was determined.</summary>
    public DateTime? ValueAsOf { get; set; }

    public decimal? ShareQuantity { get; set; }
    public decimal? SharePrice { get; set; }
    public DateTime? SharePriceAsOf { get; set; }

    public bool IsUnvestedStock { get; set; }
    public DateTime? GrantDate { get; set; }
    public DateTime? ExpectedVestingDate { get; set; }
    public DateTime? ExpectedDivorceDate { get; set; }
    public decimal? TotalGrantedShares { get; set; }
    public decimal? TotalUnvestedShares { get; set; }

    /// <summary>When true, the asset is excluded from the overall division % analysis
    /// (it is owned 100% by a single person rather than split proportionally).</summary>
    public bool ExcludeFromDivision { get; set; }

    public DateTime CreatedUtc { get; set; }

    public bool IsShareBased => ValueKind == AssetValueKind.Shares;

    public string LiquidityLabel => LiquidityKind switch
    {
        AssetLiquidityKind.SemiLiquid => "Semi-liquid",
        AssetLiquidityKind.RealProperty => "Real Property",
        AssetLiquidityKind.HouseholdGoods => "Household Goods",
        _ => "Liquid"
    };

    public decimal DivisibleShareQuantity =>
        !IsShareBased ? 0m :
        IsUnvestedStock ? CalculateMaritalShareQuantity() :
        Math.Max(ShareQuantity ?? 0m, 0m);

    public decimal CurrentValue =>
        IsShareBased ? DivisibleShareQuantity * Math.Max(SharePrice ?? 0m, 0m) : Value;

    public DateTime? CalculatedVestingEndDate =>
        GrantDate is { } grant ? CalculateVestingEndDate(grant) : ExpectedVestingDate;

    public decimal CalculateMaritalShareQuantity()
    {
        if (!IsUnvestedStock ||
            GrantDate is not { } grant ||
            ExpectedDivorceDate is not { } divorce ||
            TotalUnvestedShares is not { } unvested ||
            unvested <= 0m)
        {
            return 0m;
        }

        var vesting = CalculateVestingEndDate(grant);
        var earnedDays = Math.Clamp((divorce.Date - grant.Date).Days, 0, (vesting.Date - grant.Date).Days);
        var totalDays = (vesting.Date - grant.Date).Days;
        return unvested * earnedDays / totalDays;
    }

    public static DateTime CalculateVestingEndDate(DateTime grantDate)
    {
        var fiveYearDate = grantDate.Date.AddYears(5);
        var quarterEndMonth = ((fiveYearDate.Month - 1) / 3 + 1) * 3;
        var quarterEndDay = DateTime.DaysInMonth(fiveYearDate.Year, quarterEndMonth);
        return new DateTime(fiveYearDate.Year, quarterEndMonth, quarterEndDay);
    }
}
