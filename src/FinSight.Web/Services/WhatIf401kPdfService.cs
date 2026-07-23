using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FinSight.Web.Services;

/// <summary>
/// Renders the 401k / stock retirement what-if report to a real PDF document (server-side, via QuestPDF)
/// so the browser can download or open it directly without the print-to-PDF dialog.
/// </summary>
public sealed class WhatIf401kPdfService
{
    private const string HeadColor = "#3E4967";
    private const string ZebraColor = "#F3F4F6";
    private const string LineColor = "#D0D0D0";
    private const string GroupColor = "#C9CEDC";

    // Column-group tints for the combined grid (base / alternate-row shade / header shade).
    private const string StartColor = "#EEF3FB";
    private const string StartColorAlt = "#E1E9F6";
    private const string StartSelectedColor = "#D7E3F8";
    private const string StartHeadColor = "#C9D6EE";
    private const string WithdrawColor = "#FCF5E9";
    private const string WithdrawColorAlt = "#F6E9D2";
    private const string WithdrawSelectedColor = "#F2DEC2";
    private const string WithdrawHeadColor = "#EFDDBB";
    private const string EndColor = "#EDF6EF";
    private const string EndColorAlt = "#DEEEE1";
    private const string EndHeadColor = "#CBE3CE";
    private const string SelectedRowColor = "#FFF4D6";

    // Coverage-column tints (custom income / expense / surplus) for the combined grid.
    private const string CoverColor = "#F4EFF8";
    private const string CoverColorAlt = "#EAE1F3";
    private const string CoverHeadColor = "#DDD0EC";

    // Combined-projection chart colours.
    private const string Chart401kColor = "#3E4967";
    private const string ChartStockColor = "#C88A2E";
    private const string ChartSavingsColor = "#2E7D32";
    private const string ChartGridColor = "#E2E6EE";
    private const string ChartAxisColor = "#5C6475";

    public byte[] Generate(WhatIf401kPdfModel model)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter.Landscape());
                page.Margin(36);
                page.DefaultTextStyle(t => t.FontSize(10).FontColor("#222222"));

                page.Header().Element(h => ComposeHeader(h, model));
                page.Content().PaddingVertical(10).Element(c => ComposeContent(c, model));
                page.Footer().AlignRight().Text(t =>
                {
                    t.Span("Page ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static void ComposeHeader(IContainer container, WhatIf401kPdfModel model)
    {
        container.Column(col =>
        {
            col.Item().Text("FinSight — Retirement What-If").FontSize(18).Bold().FontColor(HeadColor);
            col.Item().Text(
                    $"{model.PersonName} · Assets to last {model.Years} years · COLA {Pct(model.ColaPct)}/yr · " +
                    $"Savings APY {Pct(model.SavingsApyPct)}/yr · Starting savings {Money(model.StartingSavingsBalance)} · " +
                    $"401k {Money(model.K401.Balance)} · Stock {Money(model.Stock.Balance)}")
                .FontSize(9).FontColor("#666666");
            col.Item().Text(
                    $"MSFT historical average {Pct(model.MsftAveragePct)} ({model.MsftFirstYear}–{model.MsftLastYear})")
                .FontSize(9).FontColor("#666666");
            col.Item().Text($"Generated {DateTime.Now:yyyy-MM-dd HH:mm}").FontSize(8).FontColor("#999999");
            col.Item().PaddingTop(6).LineHorizontal(1).LineColor(LineColor);
        });
    }

    private static void ComposeContent(IContainer container, WhatIf401kPdfModel model)
    {
        container.Column(col =>
        {
            col.Spacing(18);

            // ---- Unified scenario matrix (page 1) ----
            col.Item().Element(c => ComposeScenarioMatrix(c, model));

            // ---- Combined projection chart on its own page ----
            col.Item().PageBreak();
            col.Item().Element(c => ComposeChart(c, model.Combined));

            // ---- Combined year-by-year grid starts on its own page ----
            col.Item().PageBreak();
            col.Item().Column(sec =>
            {
                sec.Spacing(6);
                sec.Item().Text("Combined year-by-year drawdown").FontSize(13).Bold().FontColor(HeadColor);
                sec.Item().Text(
                        $"401k: {model.K401ScenarioLabel} ({Pct(model.K401GridRatePct)})   ·   " +
                        $"Stock: {model.StockScenarioLabel} ({Pct(model.StockGridRatePct)})")
                    .FontSize(9).FontColor("#666666");
                if (model.Incomes.Count > 0)
                {
                    sec.Item().Text(
                            "Withdrawals are reduced by the custom income below while it runs; later-year " +
                            "withdrawals rise so the balance still lasts the full term.")
                        .FontSize(9).FontColor("#666666");
                }
                if (model.BaseExpenseAnnual > 0m)
                {
                    var firstShort = model.Combined.FirstOrDefault(r => r.Surplus < 0m);
                    var expenseNote =
                        $"Expenses use {model.PersonName}'s {model.ExpensePeriodLabel} spending " +
                        $"({Money(model.BaseExpenseAnnual)}/yr), grown each year by the {Pct(model.ColaPct)} COLA. " +
                        $"Surplus / (Deficit) = withdrawal + custom income − expenses; savings balance carries " +
                        $"yearly surplus/deficit at {Pct(model.SavingsApyPct)}.";
                    if (firstShort is not null)
                    {
                        expenseNote += $" First shortfall: year {firstShort.Year}" +
                            (firstShort.Age is { } a ? $" (age {a})" : "") + ".";
                    }
                    sec.Item().Text(expenseNote).FontSize(9).FontColor("#666666");
                }
                sec.Item().Element(c => ComposeCombined(c, model.Combined));
            });
        });
    }

    private static void ComposeScenarioMatrix(IContainer container, WhatIf401kPdfModel model)
    {
        var count = Math.Min(model.K401.Rows.Count, model.Stock.Rows.Count);
        var sel401 = Math.Clamp(model.K401.SelectedIndex, 0, Math.Max(0, count - 1));
        var selStock = Math.Clamp(model.Stock.SelectedIndex, 0, Math.Max(0, count - 1));
        var selectedTotal = count > 0
            ? model.K401.Rows[sel401].AnnualWithdrawal + model.Stock.Rows[selStock].AnnualWithdrawal
            : 0m;

        container.Column(col =>
        {
            col.Spacing(6);
            col.Item().Text("Scenario matrix").FontSize(13).Bold().FontColor(HeadColor);

            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(1.4f); // scenario
                    c.RelativeColumn(0.9f); // 401 use
                    c.RelativeColumn(1.0f); // 401 return
                    c.RelativeColumn(1.5f); // 401 y1
                    c.RelativeColumn(1.2f); // 401 wr
                    c.RelativeColumn(0.9f); // stock use
                    c.RelativeColumn(1.0f); // stock return
                    c.RelativeColumn(1.5f); // stock y1
                    c.RelativeColumn(1.2f); // stock wr
                    c.RelativeColumn(1.6f); // total y1
                });

                table.Header(header =>
                {
                    header.Cell().RowSpan(2).Element(HeaderBorder).Text("Scenario").Bold();
                    header.Cell().ColumnSpan(4).Element(c => GroupHead(c, StartHeadColor)).AlignCenter().Text("401k").Bold();
                    header.Cell().ColumnSpan(4).Element(c => GroupHead(c, WithdrawHeadColor)).AlignCenter().Text("Stock").Bold();
                    header.Cell().RowSpan(2).Element(c => GroupHead(c, EndHeadColor)).AlignRight().Text("Total year-1").Bold();

                    header.Cell().Element(c => GroupHead(c, StartHeadColor)).AlignCenter().Text(" ").Bold();
                    header.Cell().Element(c => GroupHead(c, StartHeadColor)).AlignRight().Text("Return").Bold();
                    header.Cell().Element(c => GroupHead(c, StartHeadColor)).AlignRight().Text("Year-1").Bold();
                    header.Cell().Element(c => GroupHead(c, StartHeadColor)).AlignRight().Text("Wdr rate").Bold();

                    header.Cell().Element(c => GroupHead(c, WithdrawHeadColor)).AlignCenter().Text(" ").Bold();
                    header.Cell().Element(c => GroupHead(c, WithdrawHeadColor)).AlignRight().Text("Return").Bold();
                    header.Cell().Element(c => GroupHead(c, WithdrawHeadColor)).AlignRight().Text("Year-1").Bold();
                    header.Cell().Element(c => GroupHead(c, WithdrawHeadColor)).AlignRight().Text("Wdr rate").Bold();
                });

                var zebra = false;
                for (var i = 0; i < count; i++)
                {
                    var k = model.K401.Rows[i];
                    var s = model.Stock.Rows[i];
                    var scenario = string.IsNullOrWhiteSpace(k.Label) ? $"Scenario {i + 1}" : k.Label;
                    var rowShade = zebra ? ZebraColor : "#FFFFFF";
                    var kShade = i == sel401 ? StartSelectedColor : StartColor;
                    var sShade = i == selStock ? WithdrawSelectedColor : WithdrawColor;

                    table.Cell().Background(rowShade).Element(BodyBorder).Text(scenario);

                    table.Cell().Background(kShade).Element(BodyBorder).AlignCenter().Text(i == sel401 ? "●" : "");
                    table.Cell().Background(kShade).Element(BodyBorder).AlignRight().Text(Pct(k.RatePct));
                    table.Cell().Background(kShade).Element(BodyBorder).AlignRight().Text(MoneyGrid(k.AnnualWithdrawal)).SemiBold();
                    table.Cell().Background(kShade).Element(BodyBorder).AlignRight().Text(Pct(k.WithdrawalRatePct));

                    table.Cell().Background(sShade).Element(BodyBorder).AlignCenter().Text(i == selStock ? "●" : "");
                    table.Cell().Background(sShade).Element(BodyBorder).AlignRight().Text(Pct(s.RatePct));
                    table.Cell().Background(sShade).Element(BodyBorder).AlignRight().Text(MoneyGrid(s.AnnualWithdrawal)).SemiBold();
                    table.Cell().Background(sShade).Element(BodyBorder).AlignRight().Text(Pct(s.WithdrawalRatePct));

                    table.Cell().Background(EndColor).Element(BodyBorder).AlignRight().Text(MoneyGrid(k.AnnualWithdrawal + s.AnnualWithdrawal)).SemiBold();
                    zebra = !zebra;
                }
            });

            col.Item().Text($"Total withdrawal (selected 401k + stock): {MoneyGrid(selectedTotal)}")
                .FontSize(11).SemiBold().FontColor("#444444");
        });
    }

    private static void ComposeIncome(IContainer container, WhatIf401kPdfModel model)
    {
        container.Column(col =>
        {
            col.Spacing(6);
            col.Item().Text("Custom income applied").FontSize(13).Bold().FontColor(HeadColor);
            col.Item().Text(
                    $"Income assigned to {model.PersonName} on the Annual Estimate offsets the retirement " +
                    "drawdown. For each stream, the amount below is subtracted from the account withdrawal " +
                    "for its length; once the stream ends, the remaining years' withdrawals rise slightly so " +
                    $"the balance still drains to zero over {model.Years} years.")
                .FontSize(9).FontColor("#666666");

            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(4);
                    c.RelativeColumn(2);
                    c.RelativeColumn(2);
                    c.RelativeColumn(2);
                });

                table.Header(header =>
                {
                    header.Cell().Element(HeaderBorder).Text("Source").Bold();
                    header.Cell().Element(HeaderBorder).AlignRight().Text("Annual amount").Bold();
                    header.Cell().Element(HeaderBorder).AlignRight().Text("Length").Bold();
                    header.Cell().Element(HeaderBorder).AlignRight().Text("Total over term").Bold();
                });

                var zebra = false;
                foreach (var inc in model.Incomes)
                {
                    var bg = zebra ? ZebraColor : "#FFFFFF";
                    table.Cell().Background(bg).Element(BodyBorder).Text(inc.Description);
                    table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text(Money(inc.AnnualAmount));
                    table.Cell().Background(bg).Element(BodyBorder).AlignRight()
                        .Text(inc.Years == 1 ? "1 year" : $"{inc.Years} years");
                    table.Cell().Background(bg).Element(BodyBorder).AlignRight()
                        .Text(Money(inc.AnnualAmount * inc.Years)).SemiBold();
                    zebra = !zebra;
                }
            });
        });
    }

    private static void ComposeChart(IContainer container, IReadOnlyList<WhatIf401kCoverageRow> rows)
    {
        container.Column(col =>
        {
            col.Spacing(6);
            col.Item().Text("Combined projection — ending balance by year").FontSize(13).Bold().FontColor(HeadColor);

            // Legend
            col.Item().Row(r =>
            {
                r.ConstantItem(14).Height(10).Background(Chart401kColor);
                r.ConstantItem(4);
                r.AutoItem().Text("401k").FontSize(9);
                r.ConstantItem(18);
                r.ConstantItem(14).Height(10).Background(ChartStockColor);
                r.ConstantItem(4);
                r.AutoItem().Text("Stock").FontSize(9);
                r.ConstantItem(18);
                r.ConstantItem(14).AlignMiddle().LineHorizontal(2).LineColor(ChartSavingsColor);
                r.ConstantItem(4);
                r.AutoItem().Text("Savings balance").FontSize(9);
            });

            if (rows.Count == 0)
            {
                col.Item().Text("No projection to chart.").FontSize(9).FontColor("#666666");
                return;
            }

            var maxVal = rows.Max(x => Math.Max(x.EndTotal, x.SavingsBalance));
            var minVal = Math.Min(0m, rows.Min(x => x.SavingsBalance));
            if (maxVal <= 0m && minVal >= 0m)
            {
                col.Item().Text("No positive balances to chart.").FontSize(9).FontColor("#666666");
                return;
            }

            col.Item().Border(1).BorderColor("#E0E0E0").Svg(BuildCombinedChartSvg(rows));
            col.Item().PaddingTop(6).Element(c => ComposeFiveYearSnapshot(c, rows));
        });
    }

    private static void ComposeFiveYearSnapshot(IContainer container, IReadOnlyList<WhatIf401kCoverageRow> rows)
    {
        var points = rows
            .Where(r => r.Year % 5 == 0 || r.Year == rows.Count)
            .ToList();
        if (points.Count == 0 && rows.Count > 0)
        {
            points.Add(rows[^1]);
        }

        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(1.9f);
                foreach (var _ in points)
                {
                    c.RelativeColumn(1.35f);
                }
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderBorder).Text("Snapshot").Bold();
                foreach (var p in points)
                {
                    var year = p.Age is { } age
                        ? $"{p.Year.ToString(CultureInfo.CurrentCulture)} ({age.ToString(CultureInfo.CurrentCulture)})"
                        : p.Year.ToString(CultureInfo.CurrentCulture);
                    header.Cell().Element(HeaderBorder).AlignRight().Text(year).Bold();
                }
            });

            SnapshotRow(table, "401k", points, p => p.End401k, true);
            SnapshotRow(table, "Stock", points, p => p.EndStock, true);
            SnapshotRow(table, "Savings", points, p => p.SavingsBalance, true);
            SnapshotRow(table, "Grand total balance", points, p => p.End401k + p.EndStock + p.SavingsBalance, true);
            SnapshotRow(table, "Expense", points, p => p.Expense, false);
            SnapshotRow(table, "Surplus / (Deficit)", points, p => p.Surplus, false);
        });
    }

    private static void SnapshotRow(
        TableDescriptor table,
        string label,
        IReadOnlyList<WhatIf401kCoverageRow> points,
        Func<WhatIf401kCoverageRow, decimal> value,
        bool endingBalanceRow)
    {
        table.Cell().Element(BodyBorder).Text(label).SemiBold();
        foreach (var p in points)
        {
            var v = value(p);
            var cell = table.Cell().Element(BodyBorder).AlignRight().Text(MoneyGrid(v));
            if (!endingBalanceRow && v < 0m)
            {
                cell.FontColor("#C62828");
            }
            else if (!endingBalanceRow && v > 0m && label.Contains("Surplus", StringComparison.Ordinal))
            {
                cell.FontColor("#2E7D32");
            }
        }
    }

    private static string BuildCombinedChartSvg(IReadOnlyList<WhatIf401kCoverageRow> rows)
    {
        const decimal width = 780m;
        const decimal height = 200m;
        const decimal left = 62m;
        const decimal right = 16m;
        const decimal top = 10m;
        const decimal bottom = 34m;
        var plotWidth = width - left - right;
        var plotHeight = height - top - bottom;

        var maxVal = rows.Max(x => Math.Max(x.EndTotal, Math.Max(x.SavingsBalance, 0m)));
        var minVal = 0m;
        if (maxVal <= minVal)
        {
            maxVal = minVal + 1m;
        }

        decimal ScaleY(decimal v) => top + (maxVal - v) * plotHeight / (maxVal - minVal);
        var zeroY = ScaleY(0m);
        var slot = plotWidth / Math.Max(rows.Count, 1);
        var barWidth = Math.Min(18m, slot * 0.68m);

        var svg = new List<string>
        {
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {F(width)} {F(height)}\">"
        };

        const int ticks = 5;
        for (var i = 0; i <= ticks; i++)
        {
            var ratio = i / (decimal)ticks;
            var value = maxVal - (maxVal - minVal) * ratio;
            var y = ScaleY(value);
            svg.Add($"<line x1=\"{F(left)}\" y1=\"{F(y)}\" x2=\"{F(width - right)}\" y2=\"{F(y)}\" stroke=\"{ChartGridColor}\" stroke-width=\"1\"/>");
            svg.Add($"<text x=\"{F(left - 6)}\" y=\"{F(y + 3)}\" text-anchor=\"end\" font-size=\"8\" fill=\"{ChartAxisColor}\">{EscapeXml(CompactMoney(value))}</text>");
        }

        svg.Add($"<line x1=\"{F(left)}\" y1=\"{F(top)}\" x2=\"{F(left)}\" y2=\"{F(height - bottom)}\" stroke=\"{ChartAxisColor}\" stroke-width=\"1\"/>");
        svg.Add($"<line x1=\"{F(left)}\" y1=\"{F(zeroY)}\" x2=\"{F(width - right)}\" y2=\"{F(zeroY)}\" stroke=\"{ChartAxisColor}\" stroke-width=\"1\"/>");

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var cx = left + slot * i + slot / 2m;
            var x = cx - barWidth / 2m;
            var yStockTop = ScaleY(row.EndStock);
            var yTotalTop = ScaleY(row.EndTotal);
            var baseY = ScaleY(0m);

            if (row.EndStock > 0m)
            {
                svg.Add($"<rect x=\"{F(x)}\" y=\"{F(yStockTop)}\" width=\"{F(barWidth)}\" height=\"{F(baseY - yStockTop)}\" fill=\"{ChartStockColor}\"/>");
            }
            if (row.End401k > 0m)
            {
                svg.Add($"<rect x=\"{F(x)}\" y=\"{F(yTotalTop)}\" width=\"{F(barWidth)}\" height=\"{F(yStockTop - yTotalTop)}\" fill=\"{Chart401kColor}\"/>");
            }

            var showX = row.Year == 1 || row.Year == rows.Count || row.Year % 5 == 0;
            if (showX)
            {
                var label = row.Age is { } age
                    ? $"{row.Year.ToString(CultureInfo.CurrentCulture)} ({age.ToString(CultureInfo.CurrentCulture)})"
                    : row.Year.ToString(CultureInfo.CurrentCulture);
                svg.Add($"<text x=\"{F(cx)}\" y=\"{F(height - 8)}\" text-anchor=\"middle\" font-size=\"8\" fill=\"{ChartAxisColor}\">{EscapeXml(label)}</text>");
            }
        }

        var line = string.Join(" ", rows.Select((r, i) =>
        {
            var cx = left + slot * i + slot / 2m;
            var savings = Math.Max(r.SavingsBalance, 0m);
            return $"{F(cx)},{F(ScaleY(savings))}";
        }));
        svg.Add($"<polyline points=\"{line}\" fill=\"none\" stroke=\"{ChartSavingsColor}\" stroke-width=\"2\"/>");

        svg.Add("</svg>");
        return string.Join(string.Empty, svg);
    }

    private static void ComposeSummary(IContainer container, WhatIf401kProjection p, int years)
    {
        container.Column(col =>
        {
            col.Spacing(6);
            col.Item().Text($"{p.Title} — {Money(p.Balance)}").FontSize(12).Bold().FontColor(HeadColor);
            col.Item().Text($"Sustainable withdrawal over {years} years · rate range {Pct(p.LowRatePct)}–{Pct(p.HighRatePct)}.")
                .FontSize(8).FontColor("#666666");
            if (p.Rows.Count > 0)
            {
                var selected = p.Rows[Math.Clamp(p.SelectedIndex, 0, p.Rows.Count - 1)];
                col.Item().Element(c => c.Background("#FFF9EA").Border(1).BorderColor("#E2C989").Padding(5))
                    .Text($"Selected scenario: {selected.Label} ({Pct(selected.RatePct)})")
                    .FontSize(9).SemiBold().FontColor("#6F4E0E");
            }

            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(2);
                    c.RelativeColumn(1.4f);
                    c.RelativeColumn(2);
                    c.RelativeColumn(1.6f);
                    c.RelativeColumn(2);
                });

                table.Header(header =>
                {
                    header.Cell().Element(HeaderBorder).Text("Rate scenario").Bold();
                    header.Cell().Element(HeaderBorder).AlignRight().Text("Return").Bold();
                    header.Cell().Element(HeaderBorder).AlignRight().Text("Year-1 withdrawal").Bold();
                    header.Cell().Element(HeaderBorder).AlignRight().Text("Withdrawal rate").Bold();
                    header.Cell().Element(HeaderBorder).AlignRight().Text("Earned / (lost)").Bold();
                });

                var zebra = false;
                for (var i = 0; i < p.Rows.Count; i++)
                {
                    var r = p.Rows[i];
                    var bg = zebra ? ZebraColor : "#FFFFFF";
                    var rowBg = i == p.SelectedIndex ? SelectedRowColor : bg;
                    var label = table.Cell().Background(rowBg).Element(BodyBorder).Text(r.Label);
                    if (i == p.SelectedIndex) label.SemiBold();
                    var rate = table.Cell().Background(rowBg).Element(BodyBorder).AlignRight().Text(Pct(r.RatePct));
                    if (i == p.SelectedIndex) rate.SemiBold();
                    table.Cell().Background(rowBg).Element(BodyBorder).AlignRight().Text(Money(r.AnnualWithdrawal)).Bold();
                    var wr = table.Cell().Background(rowBg).Element(BodyBorder).AlignRight().Text(Pct(r.WithdrawalRatePct));
                    if (i == p.SelectedIndex) wr.SemiBold();
                    table.Cell().Background(rowBg).Element(BodyBorder).AlignRight().Text(Money(r.EarnedOrLost))
                        .FontColor(r.EarnedOrLost >= 0m ? "#2E7D32" : "#C62828");
                    zebra = !zebra;
                }
            });
        });
    }

    private static void ComposeCombined(IContainer container, IReadOnlyList<WhatIf401kCoverageRow> rows)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(1.8f);    // Year
                for (var i = 0; i < 7; i++) c.RelativeColumn(1.85f);  // Start (3) + Withdrawal (4)
                c.RelativeColumn(1.85f);   // Custom income
                c.RelativeColumn(1.85f);   // Expenses
                c.RelativeColumn(1.85f);   // Surplus / (Deficit)
                c.RelativeColumn(1.85f);   // Savings balance
            });

            table.Header(header =>
            {
                // Row 1: grouped headers, each tinted with its group colour
                header.Cell().RowSpan(2).Element(GroupHeaderBorder).AlignBottom().Text("Year").Bold();
                header.Cell().ColumnSpan(3).Element(c => GroupHead(c, StartHeadColor)).AlignCenter().Text("Starting Balance").Bold();
                header.Cell().ColumnSpan(4).Element(c => GroupHead(c, WithdrawHeadColor)).AlignCenter().Text("Withdrawal").Bold();
                header.Cell().ColumnSpan(4).Element(c => GroupHead(c, CoverHeadColor)).AlignCenter().Text("Expense coverage").Bold();

                // Row 2: itemised sub-headers, tinted to match their group
                header.Cell().Element(c => GroupHead(c, StartHeadColor)).AlignRight().Text("401k").Bold();
                header.Cell().Element(c => GroupHead(c, StartHeadColor)).AlignRight().Text("Stock").Bold();
                header.Cell().Element(c => GroupHead(c, StartHeadColor)).AlignRight().Text("Total").Bold();
                header.Cell().Element(c => GroupHead(c, WithdrawHeadColor)).AlignRight().Text("401k").Bold();
                header.Cell().Element(c => GroupHead(c, WithdrawHeadColor)).AlignRight().Text("Stock").Bold();
                header.Cell().Element(c => GroupHead(c, WithdrawHeadColor)).AlignRight().Text("From savings").Bold();
                header.Cell().Element(c => GroupHead(c, WithdrawHeadColor)).AlignRight().Text("Total").Bold();
                header.Cell().Element(c => GroupHead(c, CoverHeadColor)).AlignRight().Text("Custom income").Bold();
                header.Cell().Element(c => GroupHead(c, CoverHeadColor)).AlignRight().Text("Expenses").Bold();
                header.Cell().Element(c => GroupHead(c, CoverHeadColor)).AlignRight().Text("Surplus / (Deficit)").Bold();
                header.Cell().Element(c => GroupHead(c, CoverHeadColor)).AlignRight().Text("Savings balance").Bold();
            });

            var zebra = false;
            foreach (var y in rows)
            {
                var yearBg = zebra ? ZebraColor : "#FFFFFF";
                var sBg = zebra ? StartColorAlt : StartColor;
                var wBg = zebra ? WithdrawColorAlt : WithdrawColor;
                var cBg = zebra ? CoverColorAlt : CoverColor;

                table.Cell().Background(yearBg).Element(BodyBorder).Text(
                    y.Age.HasValue
                        ? $"{y.Year.ToString(CultureInfo.CurrentCulture)} ({y.Age})"
                        : y.Year.ToString(CultureInfo.CurrentCulture));
                table.Cell().Background(sBg).Element(BodyBorder).AlignRight().Text(MoneyGrid(y.Start401k));
                table.Cell().Background(sBg).Element(BodyBorder).AlignRight().Text(MoneyGrid(y.StartStock));
                table.Cell().Background(sBg).Element(BodyBorder).AlignRight().Text(MoneyGrid(y.StartTotal)).SemiBold();
                table.Cell().Background(wBg).Element(BodyBorder).AlignRight().Text(MoneyGrid(y.Withdraw401k));
                table.Cell().Background(wBg).Element(BodyBorder).AlignRight().Text(MoneyGrid(y.WithdrawStock));
                table.Cell().Background(wBg).Element(BodyBorder).AlignRight().Text(MoneyGrid(y.SavingsWithdrawal));
                table.Cell().Background(wBg).Element(BodyBorder).AlignRight().Text(MoneyGrid(y.WithdrawTotal)).SemiBold();
                table.Cell().Background(cBg).Element(BodyBorder).AlignRight().Text(MoneyGrid(y.Income));
                table.Cell().Background(cBg).Element(BodyBorder).AlignRight().Text(MoneyGrid(y.Expense));
                table.Cell().Background(cBg).Element(BodyBorder).AlignRight().Text(MoneyGrid(y.Surplus)).SemiBold()
                    .FontColor(y.Surplus < 0m ? "#C62828" : "#2E7D32");
                table.Cell().Background(cBg).Element(BodyBorder).AlignRight().Text(MoneyGrid(y.SavingsBalance)).SemiBold()
                    .FontColor(y.SavingsBalance < 0m ? "#C62828" : "#2E7D32");
                zebra = !zebra;
            }
        });
    }

    private static string Money(decimal value) => value.ToString("C2", CultureInfo.CurrentCulture);
    private static string MoneyGrid(decimal value) => value.ToString("C0", CultureInfo.CurrentCulture);
    private static string Pct(decimal ratePct) => (ratePct / 100m).ToString("P2", CultureInfo.CurrentCulture);
    private static string CompactMoney(decimal value)
    {
        var abs = Math.Abs(value);
        if (abs >= 1_000_000m) return $"${value / 1_000_000m:0.#}M";
        if (abs >= 1_000m) return $"${value / 1_000m:0.#}K";
        return value.ToString("C0", CultureInfo.CurrentCulture);
    }
    private static string F(decimal value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string EscapeXml(string s) =>
        s.Replace("&", "&amp;", StringComparison.Ordinal)
         .Replace("<", "&lt;", StringComparison.Ordinal)
         .Replace(">", "&gt;", StringComparison.Ordinal)
         .Replace("\"", "&quot;", StringComparison.Ordinal);

    private static IContainer HeaderBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor(HeadColor).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer GroupHeaderBorder(IContainer c) =>
        c.Background(GroupColor).BorderBottom(1).BorderColor(HeadColor).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer GroupHead(IContainer c, string color) =>
        c.Background(color).BorderBottom(1).BorderColor(HeadColor).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer BodyBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor("#ECECEC").PaddingVertical(3).PaddingHorizontal(4);
}
