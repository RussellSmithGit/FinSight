namespace FinSight.Web.Services;

/// <summary>Flattened, presentation-ready data for the 401k / stock what-if PDF.</summary>
public sealed record WhatIf401kPdfModel(
    string PersonName,
    int Years,
    decimal ColaPct,
    decimal SavingsApyPct,
    decimal StartingSavingsBalance,
    decimal MsftAveragePct,
    int MsftFirstYear,
    int MsftLastYear,
    WhatIf401kProjection K401,
    WhatIf401kProjection Stock,
    string K401ScenarioLabel,
    decimal K401GridRatePct,
    string StockScenarioLabel,
    decimal StockGridRatePct,
    IReadOnlyList<WhatIf401kCoverageRow> Combined,
    IReadOnlyList<WhatIf401kIncomeRow> Incomes,
    string ExpensePeriodLabel,
    decimal BaseExpenseAnnual);

/// <summary>
/// One projection year for the combined grid: starting balances and withdrawals per bucket, plus the
/// custom income (e.g. spousal support) received and the person's COLA-grown expenses, so the report can
/// show whether the plan covers spending. Ending balances are carried for the chart only.
/// </summary>
public sealed record WhatIf401kCoverageRow(
    int Year,
    int? Age,
    decimal Start401k, decimal StartStock,
    decimal Withdraw401k, decimal WithdrawStock,
    decimal End401k, decimal EndStock,
    decimal Income, decimal Expense,
    decimal SavingsWithdrawal,
    decimal SavingsBalance)
{
    public decimal StartTotal => Start401k + StartStock;
    public decimal WithdrawTotal => Withdraw401k + WithdrawStock + SavingsWithdrawal;
    public decimal AccountWithdrawTotal => Withdraw401k + WithdrawStock;
    public decimal EndTotal => End401k + EndStock;

    /// <summary>Total spendable this year: account withdrawal plus custom income.</summary>
    public decimal Available => WithdrawTotal + Income;

    /// <summary>Available minus expenses — positive covers spending, negative is a shortfall.</summary>
    public decimal Surplus => Available - Expense;
}

/// <summary>A finite custom-income stream (e.g. spousal support) applied to the drawdown.</summary>
public sealed record WhatIf401kIncomeRow(
    string Description,
    decimal AnnualAmount,
    int Years);

/// <summary>One projection (401k or stock): balance, rate range and the 5-rate summary table.</summary>
public sealed record WhatIf401kProjection(
    string Title,
    decimal Balance,
    decimal LowRatePct,
    decimal HighRatePct,
    int SelectedIndex,
    IReadOnlyList<WhatIf401kPdfRow> Rows);

/// <summary>One rate-of-return row of the withdrawal projection.</summary>
public sealed record WhatIf401kPdfRow(
    string Label,
    decimal RatePct,
    decimal AnnualWithdrawal,
    decimal WithdrawalRatePct,
    decimal EarnedOrLost);
