namespace FinSight.Web.Services;

/// <summary>One year of a sustainable-withdrawal drawdown schedule.</summary>
public sealed record RetirementYearRow(int Year, decimal StartBalance, decimal Withdrawal, decimal EndBalance);

/// <summary>One year of the combined 401k + stock drawdown, itemised per bucket plus totals.</summary>
public sealed record CombinedYearRow(
    int Year,
    decimal Start401k, decimal StartStock,
    decimal Withdraw401k, decimal WithdrawStock,
    decimal End401k, decimal EndStock,
    int? Age = null)
{
    public decimal StartTotal => Start401k + StartStock;
    public decimal WithdrawTotal => Withdraw401k + WithdrawStock;
    public decimal EndTotal => End401k + EndStock;
}

/// <summary>
/// Shared math for the 401k / stock retirement what-if projections. The model is a
/// growing annuity: each year the balance grows at the return rate, then a withdrawal is
/// taken at year end. The withdrawal starts at a year-1 amount and grows every year by the
/// cost-of-living (COLA) rate, keeping purchasing power constant while depleting the balance
/// to zero over exactly N years.
/// </summary>
public static class RetirementMath
{
    /// <summary>
    /// The <b>year-1</b> withdrawal that, when grown each year by <paramref name="colaPct"/>, draws
    /// <paramref name="balance"/> down to zero over exactly <paramref name="years"/> years while the
    /// remaining balance grows at <paramref name="annualRatePct"/>. This is a growing-annuity payment;
    /// with a zero COLA it reduces to the ordinary level annuity payment.
    /// </summary>
    public static decimal AnnualWithdrawal(decimal balance, int years, decimal annualRatePct, decimal colaPct = 0m)
    {
        if (years <= 0 || balance <= 0m) return 0m;
        var r = (double)(annualRatePct / 100m);
        var g = (double)(colaPct / 100m);
        double factor = Math.Abs(r - g) < 1e-9
            ? years / (1 + r)
            : (1 - Math.Pow((1 + g) / (1 + r), years)) / (r - g);
        if (Math.Abs(factor) < 1e-12) return 0m;
        return Math.Round((decimal)((double)balance / factor), 2);
    }

    /// <summary>
    /// Year-1 withdrawal when withdrawals begin at <paramref name="startYear"/> (1-based) within the
    /// overall horizon. Years before start have no withdrawals and only compound growth.
    /// </summary>
    public static decimal AnnualWithdrawal(
        decimal balance, int years, decimal annualRatePct, decimal colaPct, int startYear)
    {
        if (years <= 0 || balance <= 0m) return 0m;
        var start = Math.Clamp(startYear, 1, years + 1);
        if (start > years) return 0m;
        if (start == 1) return AnnualWithdrawal(balance, years, annualRatePct, colaPct);

        var r = annualRatePct / 100m;
        var grown = balance;
        for (var y = 1; y < start; y++)
        {
            grown = Math.Round(grown + grown * r, 2);
        }
        var activeYears = years - start + 1;
        return AnnualWithdrawal(grown, activeYears, annualRatePct, colaPct);
    }

    /// <summary>Total of every (growing) withdrawal across the whole drawdown schedule.</summary>
    public static decimal TotalWithdrawn(decimal balance, int years, decimal annualRatePct, decimal colaPct = 0m, int startYear = 1)
    {
        decimal total = 0m;
        foreach (var row in Schedule(balance, years, annualRatePct, colaPct, startYear))
        {
            total += row.Withdrawal;
        }
        return total;
    }

    /// <summary>Builds the year-by-year drawdown schedule for a single return rate, growing the withdrawal by COLA.</summary>
    public static IReadOnlyList<RetirementYearRow> Schedule(decimal balance, int years, decimal annualRatePct, decimal colaPct = 0m, int startYear = 1)
    {
        var rows = new List<RetirementYearRow>(Math.Max(years, 0));
        if (years <= 0 || balance <= 0m) return rows;

        var start = Math.Clamp(startYear, 1, years + 1);
        var r = annualRatePct / 100m;
        var g = (double)(colaPct / 100m);
        var current = balance;

        for (var y = 1; y < start && y <= years; y++)
        {
            var ending = current + current * r;
            rows.Add(new RetirementYearRow(y, Math.Round(current, 2), 0m, Math.Round(ending, 2)));
            current = ending;
        }

        if (start > years) return rows;

        var activeYears = years - start + 1;
        var first = AnnualWithdrawal(current, activeYears, annualRatePct, colaPct);
        var activeStart = current;
        for (var y = 1; y <= activeYears; y++)
        {
            var absoluteYear = start + y - 1;
            var w = y == activeYears
                ? Math.Round(activeStart + activeStart * r, 2)
                : Math.Round(first * (decimal)Math.Pow(1 + g, y - 1), 2);
            if (w < 0m) w = 0m;
            var ending = activeStart + activeStart * r - w;
            if (y == activeYears && Math.Abs(ending) < 0.01m) ending = 0m;
            rows.Add(new RetirementYearRow(absoluteYear, Math.Round(activeStart, 2), w, Math.Round(ending, 2)));
            activeStart = ending;
        }
        return rows;
    }

    /// <summary>
    /// Five evenly-spaced rates from <paramref name="low"/> to <paramref name="high"/>, labelled
    /// Conservative (lowest) / Typical (middle) / Aggressive (highest).
    /// </summary>
    public static IReadOnlyList<(string Label, decimal Rate)> EvenRates(decimal low, decimal high)
    {
        var step = (high - low) / 4m;
        var labels = new[] { "Conservative", "", "Typical", "", "Aggressive" };
        var list = new List<(string, decimal)>(5);
        for (var i = 0; i < 5; i++)
        {
            list.Add((labels[i], low + step * i));
        }
        return list;
    }

    /// <summary>
    /// Builds the combined year-by-year drawdown for the 401k and stock buckets, each drawn down at
    /// its own selected rate. Buckets with a zero balance contribute zeros.
    /// </summary>
    public static IReadOnlyList<CombinedYearRow> CombinedSchedule(
        decimal balance401k, decimal rate401kPct,
        decimal balanceStock, decimal rateStockPct, int years, decimal colaPct = 0m,
        int startYear401k = 1, int startYearStock = 1)
    {
        var rows = new List<CombinedYearRow>(Math.Max(years, 0));
        if (years <= 0) return rows;

        var a = Schedule(balance401k, years, rate401kPct, colaPct, startYear401k);
        var s = Schedule(balanceStock, years, rateStockPct, colaPct, startYearStock);
        for (var i = 0; i < years; i++)
        {
            var k = i < a.Count ? a[i] : null;
            var st = i < s.Count ? s[i] : null;
            rows.Add(new CombinedYearRow(
                i + 1,
                k?.StartBalance ?? 0m, st?.StartBalance ?? 0m,
                k?.Withdrawal ?? 0m, st?.Withdrawal ?? 0m,
                k?.EndBalance ?? 0m, st?.EndBalance ?? 0m));
        }
        return rows;
    }

    /// <summary>A fixed annual income received for its first <see cref="Years"/> projection years.</summary>
    public sealed record IncomeStream(decimal AnnualAmount, int Years);

    /// <summary>
    /// Drawdown schedule for a single bucket where one or more finite income streams offset the amount
    /// withdrawn from the account. While a stream runs, the account withdrawal is the base sustainable
    /// withdrawal minus that income; once every stream has ended the later-year withdrawals are raised by
    /// a COLA-growing amount so the account still drains to zero over exactly <paramref name="years"/> years.
    /// </summary>
    public static IReadOnlyList<RetirementYearRow> ScheduleWithIncome(
        decimal balance, int years, decimal annualRatePct, decimal colaPct,
        IReadOnlyList<IncomeStream> incomes, int startYear = 1)
    {
        var start = Math.Clamp(startYear, 1, years + 1);
        if (start > 1)
        {
            var preRate = annualRatePct / 100m;
            var preRows = new List<RetirementYearRow>(Math.Max(years, 0));
            var current = balance;
            for (var y = 1; y < start && y <= years; y++)
            {
                var ending = current + current * preRate;
                preRows.Add(new RetirementYearRow(y, Math.Round(current, 2), 0m, Math.Round(ending, 2)));
                current = ending;
            }
            if (start > years) return preRows;

            var shiftedIncomes = incomes?
                .Where(i => i.AnnualAmount > 0m && i.Years >= start)
                .Select(i => new IncomeStream(i.AnnualAmount, i.Years - start + 1))
                .ToList()
                ?? new List<IncomeStream>();

            var activeRows = ScheduleWithIncome(current, years - start + 1, annualRatePct, colaPct, shiftedIncomes, 1);
            preRows.AddRange(activeRows.Select(rw => rw with { Year = rw.Year + start - 1 }));
            return preRows;
        }

        var active = incomes?.Where(i => i.AnnualAmount > 0m && i.Years > 0).ToList();
        if (active is null || active.Count == 0)
        {
            return Schedule(balance, years, annualRatePct, colaPct);
        }

        var rows = new List<RetirementYearRow>(Math.Max(years, 0));
        if (years <= 0 || balance <= 0m) return rows;

        var w1 = AnnualWithdrawal(balance, years, annualRatePct, colaPct);
        var r = (double)(annualRatePct / 100m);
        var g = (double)(colaPct / 100m);
        var rDec = annualRatePct / 100m;

        // Income received each year, and the last year in which any stream is still paying.
        var incomeYear = new decimal[years + 1];
        var lastIncomeYear = 0;
        foreach (var inc in active)
        {
            var l = Math.Min(inc.Years, years);
            lastIncomeYear = Math.Max(lastIncomeYear, l);
            for (var y = 1; y <= l; y++) incomeYear[y] += inc.AnnualAmount;
        }

        // The withdrawal we skip early (present-valued) is redistributed as a COLA-growing add-on across
        // the years after the last income stream ends, so the account still empties at year N.
        double pvSkipped = 0;
        for (var y = 1; y <= lastIncomeYear; y++)
        {
            pvSkipped += (double)incomeYear[y] / Math.Pow(1 + r, y);
        }
        double denom = 0;
        for (var y = lastIncomeYear + 1; y <= years; y++)
        {
            denom += Math.Pow(1 + g, y - 1) / Math.Pow(1 + r, y);
        }
        var extra = denom > 1e-12 ? pvSkipped / denom : 0;

        var runningBalance = balance;
        for (var y = 1; y <= years; y++)
        {
            var baseWithdrawal = (double)w1 * Math.Pow(1 + g, y - 1);
            var a = y <= lastIncomeYear
                ? baseWithdrawal - (double)incomeYear[y]
                : baseWithdrawal + extra * Math.Pow(1 + g, y - 1);

            // Final year drains whatever remains so the schedule ends cleanly at zero.
            var w = y == years
                ? Math.Round(runningBalance + runningBalance * rDec, 2)
                : Math.Round((decimal)a, 2);
            if (w < 0m) w = 0m;
            var ending = runningBalance + runningBalance * rDec - w;
            if (y == years && Math.Abs(ending) < 0.01m) ending = 0m;
            rows.Add(new RetirementYearRow(y, Math.Round(runningBalance, 2), w, Math.Round(ending, 2)));
            runningBalance = ending;
        }
        return rows;
    }

    /// <summary>
    /// Combined 401k + stock drawdown with finite income streams offsetting the withdrawal. Each income
    /// stream is split across the two buckets in proportion to their starting balances so both continue
    /// to drain to zero at their own return rate.
    /// </summary>
    public static IReadOnlyList<CombinedYearRow> CombinedScheduleWithIncome(
        decimal balance401k, decimal rate401kPct,
        decimal balanceStock, decimal rateStockPct, int years, decimal colaPct,
        IReadOnlyList<IncomeStream> incomes, int startYear401k = 1, int startYearStock = 1)
    {
        if (incomes is null || incomes.Count == 0)
        {
            return CombinedSchedule(
                balance401k, rate401kPct, balanceStock, rateStockPct, years, colaPct, startYear401k, startYearStock);
        }

        var rows = new List<CombinedYearRow>(Math.Max(years, 0));
        if (years <= 0) return rows;

        var total = balance401k + balanceStock;
        List<IncomeStream> inc401 = new();
        List<IncomeStream> incStock = new();
        if (total > 0m)
        {
            foreach (var inc in incomes)
            {
                var share401 = Math.Round(inc.AnnualAmount * balance401k / total, 2);
                inc401.Add(new IncomeStream(share401, inc.Years));
                incStock.Add(new IncomeStream(inc.AnnualAmount - share401, inc.Years));
            }
        }

        var a = ScheduleWithIncome(balance401k, years, rate401kPct, colaPct, inc401, startYear401k);
        var s = ScheduleWithIncome(balanceStock, years, rateStockPct, colaPct, incStock, startYearStock);
        for (var i = 0; i < years; i++)
        {
            var k = i < a.Count ? a[i] : null;
            var st = i < s.Count ? s[i] : null;
            rows.Add(new CombinedYearRow(
                i + 1,
                k?.StartBalance ?? 0m, st?.StartBalance ?? 0m,
                k?.Withdrawal ?? 0m, st?.Withdrawal ?? 0m,
                k?.EndBalance ?? 0m, st?.EndBalance ?? 0m));
        }
        return rows;
    }
}
