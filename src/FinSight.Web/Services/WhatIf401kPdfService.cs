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
    private const string StartHeadColor = "#C9D6EE";
    private const string WithdrawColor = "#FCF5E9";
    private const string WithdrawColorAlt = "#F6E9D2";
    private const string WithdrawHeadColor = "#EFDDBB";
    private const string EndColor = "#EDF6EF";
    private const string EndColorAlt = "#DEEEE1";
    private const string EndHeadColor = "#CBE3CE";

    // Coverage-column tints (custom income / expense / surplus) for the combined grid.
    private const string CoverColor = "#F4EFF8";
    private const string CoverColorAlt = "#EAE1F3";
    private const string CoverHeadColor = "#DDD0EC";

    // Combined-projection chart colours.
    private const string Chart401kColor = "#3E4967";
    private const string ChartStockColor = "#C88A2E";

    public byte[] Generate(WhatIf401kPdfModel model)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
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

            // ---- Two summaries side by side (page 1) ----
            col.Item().Row(row =>
            {
                row.RelativeItem().Element(c => ComposeSummary(c, model.K401, model.Years));
                row.ConstantItem(18);
                row.RelativeItem().Element(c => ComposeSummary(c, model.Stock, model.Years));
            });

            // ---- Combined projection chart (page 1, below the summaries) ----
            col.Item().Element(c => ComposeChart(c, model.Combined));

            // ---- Custom income (e.g. spousal support) explanation + list ----
            if (model.Incomes.Count > 0)
            {
                col.Item().Element(c => ComposeIncome(c, model));
            }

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
                        "Surplus / (Deficit) = withdrawal + custom income − expenses; a negative value (red) " +
                        "means the plan does not cover that year's spending.";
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
            });

            if (rows.Count == 0)
            {
                col.Item().Text("No projection to chart.").FontSize(9).FontColor("#666666");
                return;
            }

            var maxVal = rows.Max(x => x.StartTotal);
            if (maxVal <= 0m)
            {
                col.Item().Text("No positive balances to chart.").FontSize(9).FontColor("#666666");
                return;
            }

            const float chartHeight = 160f;
            col.Item().Height(chartHeight).Border(1).BorderColor("#E0E0E0").Row(row =>
            {
                row.Spacing(1);
                foreach (var y in rows)
                {
                    var h401 = Math.Max(0f, (float)(y.End401k / maxVal) * chartHeight);
                    var hStock = Math.Max(0f, (float)(y.EndStock / maxVal) * chartHeight);
                    var top = Math.Max(0f, chartHeight - h401 - hStock);
                    row.RelativeItem().Column(bar =>
                    {
                        if (top > 0.5f) bar.Item().Height(top);
                        if (hStock > 0.5f) bar.Item().Height(hStock).Background(ChartStockColor);
                        if (h401 > 0.5f) bar.Item().Height(h401).Background(Chart401kColor);
                    });
                }
            });

            // X-axis year labels (first, last, and every 5th year)
            col.Item().Row(row =>
            {
                row.Spacing(1);
                foreach (var y in rows)
                {
                    var show = y.Year == 1 || y.Year == rows.Count || y.Year % 5 == 0;
                    row.RelativeItem().AlignCenter()
                        .Text(show ? y.Year.ToString(CultureInfo.CurrentCulture) : string.Empty)
                        .FontSize(6).FontColor("#666666");
                }
            });
        });
    }

    private static void ComposeSummary(IContainer container, WhatIf401kProjection p, int years)
    {
        container.Column(col =>
        {
            col.Spacing(6);
            col.Item().Text($"{p.Title} — {Money(p.Balance)}").FontSize(12).Bold().FontColor(HeadColor);
            col.Item().Text($"Sustainable withdrawal over {years} years · rate range {Pct(p.LowRatePct)}–{Pct(p.HighRatePct)}.")
                .FontSize(8).FontColor("#666666");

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
                foreach (var r in p.Rows)
                {
                    var bg = zebra ? ZebraColor : "#FFFFFF";
                    table.Cell().Background(bg).Element(BodyBorder).Text(r.Label);
                    table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text(Pct(r.RatePct));
                    table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text(Money(r.AnnualWithdrawal)).Bold();
                    table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text(Pct(r.WithdrawalRatePct));
                    table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text(Money(r.EarnedOrLost))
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
                c.RelativeColumn(1.2f);    // Year
                for (var i = 0; i < 6; i++) c.RelativeColumn(2);  // Start (3) + Withdrawal (3)
                c.RelativeColumn(2);       // Custom income
                c.RelativeColumn(2);       // Expenses
                c.RelativeColumn(2);       // Surplus / (Deficit)
            });

            table.Header(header =>
            {
                // Row 1: grouped headers, each tinted with its group colour
                header.Cell().RowSpan(2).Element(GroupHeaderBorder).AlignBottom().Text("Year").Bold();
                header.Cell().ColumnSpan(3).Element(c => GroupHead(c, StartHeadColor)).AlignCenter().Text("Starting Balance").Bold();
                header.Cell().ColumnSpan(3).Element(c => GroupHead(c, WithdrawHeadColor)).AlignCenter().Text("Withdrawal").Bold();
                header.Cell().ColumnSpan(3).Element(c => GroupHead(c, CoverHeadColor)).AlignCenter().Text("Expense coverage").Bold();

                // Row 2: itemised sub-headers, tinted to match their group
                foreach (var head in new[] { StartHeadColor, WithdrawHeadColor })
                {
                    header.Cell().Element(c => GroupHead(c, head)).AlignRight().Text("401k").Bold();
                    header.Cell().Element(c => GroupHead(c, head)).AlignRight().Text("Stock").Bold();
                    header.Cell().Element(c => GroupHead(c, head)).AlignRight().Text("Total").Bold();
                }
                header.Cell().Element(c => GroupHead(c, CoverHeadColor)).AlignRight().Text("Custom income").Bold();
                header.Cell().Element(c => GroupHead(c, CoverHeadColor)).AlignRight().Text("Expenses").Bold();
                header.Cell().Element(c => GroupHead(c, CoverHeadColor)).AlignRight().Text("Surplus / (Deficit)").Bold();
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
                table.Cell().Background(sBg).Element(BodyBorder).AlignRight().Text(Money(y.Start401k));
                table.Cell().Background(sBg).Element(BodyBorder).AlignRight().Text(Money(y.StartStock));
                table.Cell().Background(sBg).Element(BodyBorder).AlignRight().Text(Money(y.StartTotal)).SemiBold();
                table.Cell().Background(wBg).Element(BodyBorder).AlignRight().Text(Money(y.Withdraw401k));
                table.Cell().Background(wBg).Element(BodyBorder).AlignRight().Text(Money(y.WithdrawStock));
                table.Cell().Background(wBg).Element(BodyBorder).AlignRight().Text(Money(y.WithdrawTotal)).SemiBold();
                table.Cell().Background(cBg).Element(BodyBorder).AlignRight().Text(Money(y.Income));
                table.Cell().Background(cBg).Element(BodyBorder).AlignRight().Text(Money(y.Expense));
                table.Cell().Background(cBg).Element(BodyBorder).AlignRight().Text(Money(y.Surplus)).SemiBold()
                    .FontColor(y.Surplus < 0m ? "#C62828" : "#2E7D32");
                zebra = !zebra;
            }
        });
    }

    private static string Money(decimal value) => value.ToString("C2", CultureInfo.CurrentCulture);
    private static string Pct(decimal ratePct) => (ratePct / 100m).ToString("P2", CultureInfo.CurrentCulture);

    private static IContainer HeaderBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor(HeadColor).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer GroupHeaderBorder(IContainer c) =>
        c.Background(GroupColor).BorderBottom(1).BorderColor(HeadColor).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer GroupHead(IContainer c, string color) =>
        c.Background(color).BorderBottom(1).BorderColor(HeadColor).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer BodyBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor("#ECECEC").PaddingVertical(3).PaddingHorizontal(4);
}
