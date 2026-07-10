using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FinSight.Web.Services;

/// <summary>
/// Renders the Annual Estimate report to a real PDF document (server-side, via QuestPDF)
/// so the browser can download or open it directly without the print-to-PDF dialog.
/// </summary>
public sealed class AnnualEstimatePdfService
{
    private const string HeadColor = "#3E4967";
    private const string ZebraColor = "#F3F4F6";
    private const string LineColor = "#D0D0D0";

    public byte[] Generate(AnnualEstimatePdfModel model)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(t => t.FontSize(10).FontColor("#222222"));

                page.Header().Element(h => ComposeHeader(h, model));
                page.Content().PaddingVertical(4).Element(c => ComposeContent(c, model));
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

    private static void ComposeHeader(IContainer container, AnnualEstimatePdfModel model)
    {
        container.Column(col =>
        {
            col.Item().Text("FinSight — Annual Estimate").FontSize(18).Bold().FontColor(HeadColor);
            var monthsLabel = model.PeriodLabel;
            col.Item().Text($"For: {model.ForLabel} · {monthsLabel}")
                .FontSize(9).FontColor("#666666");
            col.Item().Text($"Generated {DateTime.Now:yyyy-MM-dd HH:mm}").FontSize(8).FontColor("#999999");
            col.Item().PaddingTop(4).PaddingBottom(2).LineHorizontal(1).LineColor(LineColor);
        });
    }

    private static void ComposeContent(IContainer container, AnnualEstimatePdfModel model)
    {
        container.Column(col =>
        {
            col.Spacing(16);

            // ---- Priority breakdown (pie + legend) ----
            col.Item().Text("Priority breakdown").FontSize(13).Bold().FontColor(HeadColor);
            if (model.PieSlices.Count == 0)
            {
                col.Item().Text("No data for the selected filters.").Italic().FontColor("#888888");
            }
            else
            {
                col.Item().Row(row =>
                {
                    row.ConstantItem(150).Height(150).Svg(BuildPieSvg(model.PieSlices));
                    row.RelativeItem().PaddingLeft(20).AlignMiddle().Column(legend =>
                    {
                        legend.Spacing(4);
                        foreach (var s in model.PieSlices)
                        {
                            legend.Item().Row(r =>
                            {
                                r.ConstantItem(14).Height(10).Background(s.Color);
                                r.RelativeItem().PaddingLeft(6).Text(s.Label);
                                r.ConstantItem(60).AlignRight()
                                    .Text(s.Percent.ToString("P1", CultureInfo.CurrentCulture)).FontColor("#666666");
                            });
                        }
                    });
                });
            }

            // ---- Income breakdown ----
            col.Item().Text("Income breakdown").FontSize(13).Bold().FontColor(HeadColor);
            if (model.IncomeRows.Count == 0)
            {
                col.Item().Text("No income for the selected filters.").Italic().FontColor("#888888");
            }
            else
            {
                var incomeTotal = model.IncomeRows.Sum(r => r.Annual);
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(4);
                        c.RelativeColumn(2);
                        c.RelativeColumn(1.5f);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(HeaderBorder).Text("Source").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Annual").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("%").Bold();
                    });

                    var zebra = false;
                    foreach (var r in model.IncomeRows)
                    {
                        var bg = zebra ? ZebraColor : "#FFFFFF";
                        SwatchCell(table, r.Label, r.Color, bg);
                        MoneyCell(table, r.Annual, bg);
                        table.Cell().Background(bg).Element(BodyBorder).AlignRight()
                            .Text((incomeTotal != 0m ? r.Annual / incomeTotal : 0m).ToString("P1", CultureInfo.CurrentCulture));
                        zebra = !zebra;
                    }

                    table.Cell().Element(TotalBorder).Text("Total income").Bold();
                    MoneyTotalCell(table, incomeTotal);
                    table.Cell().Element(TotalBorder).Text("");
                });
            }

            // ---- Estimate by priority ----
            col.Item().Text("Estimate by priority").FontSize(13).Bold().FontColor(HeadColor);
            if (model.Buckets.Count == 0 && model.IncomeRows.Count == 0 && model.CustomExpenses.Count == 0 && model.Transfers.Count == 0)
            {
                col.Item().Text("No data for the selected filters.").Italic().FontColor("#888888");
            }
            else
            {
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(3);
                        c.RelativeColumn(2);
                        c.RelativeColumn(2);
                        c.RelativeColumn(2);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(HeaderBorder).Text("Priority").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Monthly Estimate").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Annual Estimate").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Running Total").Bold();
                    });

                    var zebra = false;
                    foreach (var b in model.Buckets)
                    {
                        var bg = zebra ? ZebraColor : "#FFFFFF";
                        SwatchCell(table, b.Label, b.Color, bg);
                        MoneyCell(table, b.Monthly, bg);
                        MoneyCell(table, b.Annual, bg);
                        MoneyCell(table, b.RunningTotal, bg);
                        zebra = !zebra;
                    }

                    var s = model.Summary;

                    table.Cell().Element(TotalBorder).Text("Total expenses").Bold();
                    MoneyTotalCell(table, s.TotalExpenseMonthly);
                    MoneyTotalCell(table, s.TotalExpenseAnnual);
                    MoneyTotalCell(table, s.TotalExpenseAnnual);

                    SummaryCell(table, "Total income");
                    SummaryMoneyCell(table, s.TotalIncomeMonthly);
                    SummaryMoneyCell(table, s.TotalIncomeAnnual);
                    SummaryCell(table, "");

                    foreach (var c in model.CustomExpenses)
                    {
                        SummaryCell(table, string.IsNullOrEmpty(c.Note) ? c.Description : $"{c.Description}  ({c.Note})");
                        SummaryMoneyCell(table, c.Monthly);
                        SummaryMoneyCell(table, c.Annual);
                        SummaryCell(table, "");
                    }

                    foreach (var t in model.Transfers)
                    {
                        var label = t.Direction == "Expense" ? "Transfer out" : "Transfer in";
                        SummaryCell(table, $"{label}: {t.Category}  ({t.FromName} \u2192 {t.ToName})");
                        SummaryMoneyCell(table, t.Monthly);
                        SummaryMoneyCell(table, t.Annual);
                        SummaryCell(table, "");
                    }

                    table.Cell().Element(TotalBorder).Text("Total net").Bold();
                    MoneyTotalCell(table, s.NetMonthly);
                    MoneyTotalCell(table, s.NetAnnual);
                    table.Cell().Element(TotalBorder).Text("");
                });
            }

            // ---- Categories (own page; nested no-spacing column avoids the 16pt
            //      column gap rendering as whitespace around the page break) ----
            col.Item().PageBreak();
            col.Item().Column(cat =>
            {
                cat.Item().Text("Categories").FontSize(13).Bold().FontColor(HeadColor);
                if (model.Categories.Count == 0)
                {
                    cat.Item().Text("No categories match the selected filters.").Italic().FontColor("#888888");
                }
                else
                {
                    cat.Item().PaddingTop(6).Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.RelativeColumn(2);
                            c.RelativeColumn(1.4f);
                            c.RelativeColumn(2);
                            c.RelativeColumn(2);
                            c.RelativeColumn(2);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderBorder).Text("Category").Bold();
                            header.Cell().Element(HeaderBorder).Text("Priority").Bold();
                            header.Cell().Element(HeaderBorder).AlignRight().Text("Txns").Bold();
                            header.Cell().Element(HeaderBorder).AlignRight().Text("Total Amount").Bold();
                            header.Cell().Element(HeaderBorder).AlignRight().Text("Monthly Avg").Bold();
                            header.Cell().Element(HeaderBorder).AlignRight().Text("Annual Avg").Bold();
                        });

                        var zebra = false;
                        foreach (var r in model.Categories)
                        {
                            var bg = zebra ? ZebraColor : "#FFFFFF";
                            TextCell(table, r.Category, bg, left: true);
                            SwatchCell(table, r.Priority, r.Color, bg);
                            TextCell(table, r.TxnCount.ToString(CultureInfo.CurrentCulture), bg);
                            MoneyCell(table, r.Total, bg);
                            MoneyCell(table, r.Monthly, bg);
                            MoneyCell(table, r.Annual, bg);
                            zebra = !zebra;
                        }

                        table.Cell().Element(TotalBorder).Text("Total").Bold();
                        table.Cell().Element(TotalBorder).Text("");
                        table.Cell().Element(TotalBorder).AlignRight()
                            .Text(model.Categories.Sum(r => r.TxnCount).ToString(CultureInfo.CurrentCulture)).Bold();
                        MoneyTotalCell(table, model.Categories.Sum(r => r.Total));
                        MoneyTotalCell(table, model.Categories.Sum(r => r.Monthly));
                        MoneyTotalCell(table, model.Categories.Sum(r => r.Annual));
                    });
                }
            });
        });
    }

    // Builds a complete SVG pie from the precomputed slice arc paths (unit circle at origin).
    private static string BuildPieSvg(IReadOnlyList<AnnualPdfPieSlice> slices)
    {
        var paths = string.Concat(slices.Select(s =>
            $"<path d=\"{s.SvgPath}\" fill=\"{s.Color}\" stroke=\"#ffffff\" stroke-width=\"0.01\"/>"));
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"-1.05 -1.05 2.1 2.1\">{paths}</svg>";
    }

    private static void SwatchCell(TableDescriptor table, string label, string color, string bg)
    {
        table.Cell().Background(bg).Element(BodyBorder).Row(r =>
        {
            r.ConstantItem(12).Height(9).Background(color);
            r.RelativeItem().PaddingLeft(5).Text(label);
        });
    }

    private static void TextCell(TableDescriptor table, string text, string bg, bool left = false)
    {
        var cell = table.Cell().Background(bg).Element(BodyBorder);
        if (left) cell.Text(text);
        else cell.AlignRight().Text(text);
    }

    private static void MoneyCell(TableDescriptor table, decimal amount, string bg)
    {
        table.Cell().Background(bg).Element(BodyBorder).AlignRight()
            .Text(amount.ToString("C2", CultureInfo.CurrentCulture));
    }

    private static void MoneyTotalCell(TableDescriptor table, decimal amount)
    {
        table.Cell().Element(TotalBorder).AlignRight()
            .Text(amount.ToString("C2", CultureInfo.CurrentCulture)).Bold();
    }

    // Lighter summary rows (income / net / custom lines) shown below the bold expense total.
    private static void SummaryCell(TableDescriptor table, string text, bool italic = false)
    {
        var span = table.Cell().Element(SummaryBorder).Text(text);
        if (italic) span.Italic().FontColor("#666666");
    }

    private static void SummaryMoneyCell(TableDescriptor table, decimal amount, bool italic = false)
    {
        var span = table.Cell().Element(SummaryBorder).AlignRight()
            .Text(amount.ToString("C2", CultureInfo.CurrentCulture));
        if (italic) span.Italic().FontColor("#666666");
    }

    private static IContainer HeaderBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor(HeadColor).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer BodyBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor("#ECECEC").PaddingVertical(3).PaddingHorizontal(4);

    private static IContainer TotalBorder(IContainer c) =>
        c.BorderTop(1).BorderColor(LineColor).PaddingVertical(3).PaddingHorizontal(4);

    private static IContainer SummaryBorder(IContainer c) =>
        c.PaddingVertical(3).PaddingHorizontal(4);
}
