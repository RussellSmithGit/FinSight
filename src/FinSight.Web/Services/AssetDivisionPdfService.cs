using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FinSight.Web.Services;

/// <summary>
/// Renders the Asset Division report (per-user ownership split + chart) to a real PDF
/// document server-side via QuestPDF, so the browser can download or open it directly.
/// </summary>
public sealed class AssetDivisionPdfService
{
    private const string HeadColor = "#3E4967";
    private const string ZebraColor = "#F3F4F6";
    private const string LineColor = "#D0D0D0";

    public byte[] Generate(AssetDivisionPdfModel model)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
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

    private static void ComposeHeader(IContainer container, AssetDivisionPdfModel model)
    {
        container.Column(col =>
        {
            col.Item().Text("FinSight — Asset Division").FontSize(18).Bold().FontColor(HeadColor);
            col.Item().Text($"Total asset value: {model.TotalAssetValue.ToString("C0", CultureInfo.CurrentCulture)} · " +
                            $"Shared (divided): {model.DivisionValue.ToString("C0", CultureInfo.CurrentCulture)} · " +
                            $"Outright: {model.OutrightValue.ToString("C0", CultureInfo.CurrentCulture)}")
                .FontSize(9).FontColor("#666666");
            if (!string.IsNullOrWhiteSpace(model.EstimatedDivorceDate) || !string.IsNullOrWhiteSpace(model.StockValuation))
            {
                col.Item().Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontSize(9).FontColor("#666666"));
                    if (!string.IsNullOrWhiteSpace(model.EstimatedDivorceDate))
                    {
                        t.Span("Estimated divorce date: ").SemiBold();
                        t.Span(model.EstimatedDivorceDate);
                    }
                    if (!string.IsNullOrWhiteSpace(model.StockValuation))
                    {
                        if (!string.IsNullOrWhiteSpace(model.EstimatedDivorceDate))
                        {
                            t.Span(" · ");
                        }
                        t.Span("Stock value used: ").SemiBold();
                        t.Span(model.StockValuation);
                    }
                });
            }
            col.Item().Text($"Generated {DateTime.Now:yyyy-MM-dd HH:mm}").FontSize(8).FontColor("#999999");
            col.Item().PaddingTop(6).LineHorizontal(1).LineColor(LineColor);
        });
    }

    private static void ComposeContent(IContainer container, AssetDivisionPdfModel model)
    {
        container.Column(col =>
        {
            col.Spacing(16);

            // ---- Division chart (pie + legend) ----
            col.Item().Text("Division overview").FontSize(13).Bold().FontColor(HeadColor);
            if (model.DivisionSlices.Count == 0)
            {
                col.Item().Text("No shared assignments yet.").Italic().FontColor("#888888");
            }
            else
            {
                col.Item().Row(row =>
                {
                    row.ConstantItem(150).Height(150).Svg(BuildPieSvg(model.DivisionSlices));
                    row.RelativeItem().PaddingLeft(20).AlignMiddle().Column(legend =>
                    {
                        legend.Spacing(4);
                        foreach (var s in model.DivisionSlices)
                        {
                            legend.Item().Row(r =>
                            {
                                r.ConstantItem(14).Height(10).Background(s.Color);
                                r.RelativeItem().PaddingLeft(6).Text(s.Label);
                                r.ConstantItem(80).AlignRight()
                                    .Text(s.Value.ToString("C0", CultureInfo.CurrentCulture));
                                r.ConstantItem(55).AlignRight()
                                    .Text(s.Percent.ToString("P1", CultureInfo.CurrentCulture)).FontColor("#666666");
                            });
                        }
                    });
                });
            }

            // ---- Per-user totals ----
            col.Item().Text("Totals by user").FontSize(13).Bold().FontColor(HeadColor);
            if (model.Users.Count == 0)
            {
                col.Item().Text("No assignments yet.").Italic().FontColor("#888888");
            }
            else
            {
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(3);
                        c.RelativeColumn(2);
                        c.RelativeColumn(1.6f);
                        c.RelativeColumn(2);
                        c.RelativeColumn(2);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(HeaderBorder).Text("User").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Shared").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("% of Division").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Outright").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Total").Bold();
                    });

                    var zebra = false;
                    foreach (var u in model.Users)
                    {
                        var bg = zebra ? ZebraColor : "#FFFFFF";
                        table.Cell().Background(bg).Element(BodyBorder).Row(r =>
                        {
                            r.ConstantItem(12).Height(9).Background(u.Color);
                            r.RelativeItem().PaddingLeft(5).Text(u.UserName);
                        });
                        MoneyCell(table, u.SharedValue, bg);
                        table.Cell().Background(bg).Element(BodyBorder).AlignRight()
                            .Text(u.PctOfDivision.ToString("P1", CultureInfo.CurrentCulture));
                        MoneyCell(table, u.OutrightValue, bg);
                        MoneyCell(table, u.TotalValue, bg);
                        zebra = !zebra;
                    }

                    table.Cell().Element(TotalBorder).Text("Total").Bold();
                    MoneyTotalCell(table, model.Users.Sum(u => u.SharedValue));
                    table.Cell().Element(TotalBorder).AlignRight()
                        .Text(model.Users.Sum(u => u.PctOfDivision).ToString("P1", CultureInfo.CurrentCulture)).Bold();
                    MoneyTotalCell(table, model.Users.Sum(u => u.OutrightValue));
                    MoneyTotalCell(table, model.Users.Sum(u => u.TotalValue));

                    // Delta row: difference between the two users (positive favors the
                    // second-listed user). Only meaningful when exactly two users are shown.
                    if (model.Users.Count == 2)
                    {
                        var a = model.Users[0];
                        var b = model.Users[1];
                        DeltaTextCell(table, "Delta");
                        DeltaMoneyCell(table, b.SharedValue - a.SharedValue);
                        DeltaTextCell(table, (b.PctOfDivision - a.PctOfDivision).ToString("P1", CultureInfo.CurrentCulture), right: true);
                        DeltaMoneyCell(table, b.OutrightValue - a.OutrightValue);
                        DeltaMoneyCell(table, b.TotalValue - a.TotalValue);
                    }
                });
            }

            // ---- Per-person breakdown: each pie (with its detail tables) starts on a fresh page ----
            if (model.PersonBreakdowns.Count > 0)
            {
                foreach (var p in model.PersonBreakdowns)
                {
                    var liquidGroups = p.AssetGroups.Where(g => LiquidGroupLabels.Contains(g.Label)).ToList();
                    var physicalGroups = p.AssetGroups.Where(g => !LiquidGroupLabels.Contains(g.Label)).ToList();

                    if (p.LiquidSlices.Count > 0)
                    {
                        ComposePersonSection(col, p.UserName, "Liquid, semi-liquid & stock",
                            p.LiquidTotal, p.LiquidPctOfTotal, p.LiquidSlices, liquidGroups);
                    }

                    if (p.PhysicalSlices.Count > 0)
                    {
                        ComposePersonSection(col, p.UserName, "Physical assets",
                            p.PhysicalTotal, p.PhysicalPctOfTotal, p.PhysicalSlices, physicalGroups);
                    }
                }
            }
        });
    }

    private static readonly string[] LiquidGroupLabels = { "Liquid", "Semi-liquid", "Stock" };

    // Renders one pie chart, its legend, and the supporting detail tables, starting on a fresh page.
    private static void ComposePersonSection(
        ColumnDescriptor col,
        string userName,
        string sectionTitle,
        decimal total,
        decimal pctOfTotal,
        IReadOnlyList<AssetDivisionPdfSlice> slices,
        IReadOnlyList<AssetDivisionPdfAssetGroup> groups)
    {
        col.Item().Column(wrap =>
        {
            wrap.Item().PageBreak();
            wrap.Item().Column(person =>
            {
                person.Spacing(8);

                person.Item().Text($"Breakdown for {userName}")
                    .FontSize(13).Bold().FontColor(HeadColor);
                person.Item().Text($"{sectionTitle} — {total.ToString("C0", CultureInfo.CurrentCulture)} ({pctOfTotal.ToString("P1", CultureInfo.CurrentCulture)})")
                    .FontSize(11).SemiBold().FontColor("#555555");

                // Pie + by-type legend.
                person.Item().Row(row =>
                {
                    row.ConstantItem(120).Height(120).Svg(BuildPieSvg(slices));
                    row.RelativeItem().PaddingLeft(20).AlignMiddle().Column(legend =>
                    {
                        legend.Spacing(4);
                        foreach (var s in slices)
                        {
                            legend.Item().Row(r =>
                            {
                                r.ConstantItem(14).Height(10).Background(s.Color);
                                r.RelativeItem().PaddingLeft(6).Text(s.Label);
                                r.ConstantItem(80).AlignRight()
                                    .Text(s.Value.ToString("C0", CultureInfo.CurrentCulture));
                                r.ConstantItem(55).AlignRight()
                                    .Text(s.Percent.ToString("P1", CultureInfo.CurrentCulture)).FontColor("#666666");
                            });
                        }
                    });
                });

                foreach (var group in groups)
                {
                    person.Item().Text(group.IsStock ? StockGroupTitle(group) : group.Label)
                        .FontSize(11).SemiBold().FontColor(HeadColor);
                    if (group.IsStock)
                    {
                        person.Item().Table(table => ComposeStockAssetTable(table, group.StockAssets));
                    }
                    else
                    {
                        person.Item().Table(table => ComposeCashAssetTable(table, group.CashAssets));
                    }
                }

                var hasExcluded = groups.SelectMany(g => g.CashAssets).Any(a => a.Excluded)
                    || groups.SelectMany(g => g.StockAssets).Any(a => a.Excluded);
                var hasAssignedToPerson = groups.SelectMany(g => g.CashAssets).Any(a => a.Excluded && a.Amount > 0m)
                    || groups.SelectMany(g => g.StockAssets).Any(a => a.Excluded && a.Amount > 0m);
                if (hasExcluded)
                {
                    person.Item().Text("† Not included in the split calculation.")
                        .FontSize(8).Italic().FontColor("#B45309");
                }
                if (hasAssignedToPerson)
                {
                    person.Item().Text("‡ Assigned to this person.")
                        .FontSize(8).Italic().FontColor("#6B7280");
                }
            });
        });
    }

    private static string BuildPieSvg(IReadOnlyList<AssetDivisionPdfSlice> slices)
    {
        var paths = string.Concat(slices.Select(s =>
            $"<path d=\"{s.SvgPath}\" fill=\"{s.Color}\" stroke=\"#ffffff\" stroke-width=\"0.01\"/>"));
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"-1.05 -1.05 2.1 2.1\">{paths}</svg>";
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
            .Text(amount.ToString("C0", CultureInfo.CurrentCulture));
    }

    private static void ShareCell(TableDescriptor table, decimal? shares, string bg, bool decimals = true)
    {
        table.Cell().Background(bg).Element(BodyBorder).AlignRight()
            .Text(shares is null ? "" : shares.Value.ToString(decimals ? "N2" : "N0", CultureInfo.CurrentCulture));
    }

    private static void ShareTotalCell(TableDescriptor table, decimal shares)
    {
        table.Cell().Element(TotalBorder).AlignRight()
            .Text(shares.ToString("N2", CultureInfo.CurrentCulture)).Bold();
    }

    private static void ComposeCashAssetTable(TableDescriptor table, IReadOnlyList<AssetDivisionPdfCashAssetRow> rows)
    {
        table.ColumnsDefinition(c =>
        {
            c.RelativeColumn(3.2f);
            c.RelativeColumn(1.8f);
            c.RelativeColumn(1.1f);
            c.RelativeColumn(1.8f);
        });

        table.Header(header =>
        {
            header.Cell().Element(HeaderBorder).Text("Asset").Bold();
            header.Cell().Element(HeaderBorder).AlignRight().Text("Asset Value").Bold();
            header.Cell().Element(HeaderBorder).AlignRight().Text("%").Bold();
            header.Cell().Element(HeaderBorder).AlignRight().Text("Amount").Bold();
        });

        var zebra = false;
        foreach (var row in rows
            .OrderByDescending(x => x.Amount)
            .ThenByDescending(x => x.Percent)
            .ThenByDescending(x => x.AssetTotal))
        {
            var bg = zebra ? ZebraColor : "#FFFFFF";
            AssetNameCell(table, row.AssetName, row.Excluded, row.Excluded && row.Amount > 0m, bg);
            MoneyCell(table, row.AssetTotal, bg);
            PercentCell(table, row.Percent, bg);
            MoneyCell(table, row.Amount, bg);
            zebra = !zebra;
        }

        table.Cell().Element(TotalBorder).Text("Total").Bold();
        var totalAssetValue = rows.Sum(x => x.AssetTotal);
        var totalAmount = rows.Sum(x => x.Amount);
        MoneyTotalCell(table, totalAssetValue);
        table.Cell().Element(TotalBorder).AlignRight()
            .Text((totalAssetValue > 0m ? totalAmount / totalAssetValue : 0m).ToString("P1", CultureInfo.CurrentCulture)).Bold();
        MoneyTotalCell(table, totalAmount);
    }

    private static void ComposeStockAssetTable(TableDescriptor table, IReadOnlyList<AssetDivisionPdfStockAssetRow> rows)
    {
        table.ColumnsDefinition(c =>
        {
            c.RelativeColumn(3.2f);
            c.RelativeColumn(1.5f);
            c.RelativeColumn(1.1f);
            c.RelativeColumn(1.5f);
            c.RelativeColumn(1.8f);
        });

        table.Header(header =>
        {
            header.Cell().Element(HeaderBorder).Text("Stock").Bold();
            header.Cell().Element(HeaderBorder).AlignRight().Text("Marital Share").Bold();
            header.Cell().Element(HeaderBorder).AlignRight().Text("%").Bold();
            header.Cell().Element(HeaderBorder).AlignRight().Text("Personal Share").Bold();
            header.Cell().Element(HeaderBorder).AlignRight().Text("Amount").Bold();
        });

        var zebra = false;
        foreach (var row in rows
            .OrderByDescending(x => x.Amount)
            .ThenByDescending(x => x.Percent)
            .ThenByDescending(x => x.MaritalShares * x.SharePrice))
        {
            var bg = zebra ? ZebraColor : "#FFFFFF";
            AssetNameCell(table, row.AssetName, row.Excluded, row.Excluded && row.Amount > 0m, bg);
            ShareCell(table, row.MaritalShares, bg);
            PercentCell(table, row.Percent, bg);
            ShareCell(table, row.PersonShares, bg);
            MoneyCell(table, row.Amount, bg);
            zebra = !zebra;
        }

        table.Cell().Element(TotalBorder).Text("Total").Bold();
        var totalMaritalShares = rows.Sum(x => x.MaritalShares);
        var totalPersonShares = rows.Sum(x => x.PersonShares);
        var totalAssetValue = rows.Sum(x => x.MaritalShares * x.SharePrice);
        var totalAmount = rows.Sum(x => x.Amount);
        ShareTotalCell(table, totalMaritalShares);
        table.Cell().Element(TotalBorder).AlignRight()
            .Text((totalAssetValue > 0m ? totalAmount / totalAssetValue : 0m).ToString("P1", CultureInfo.CurrentCulture)).Bold();
        ShareTotalCell(table, totalPersonShares);
        MoneyTotalCell(table, totalAmount);
    }

    private static string StockGroupTitle(AssetDivisionPdfAssetGroup group)
    {
        var stock = group.StockAssets.FirstOrDefault(a => a.SharePrice > 0m);
        var price = stock?.SharePrice;
        return price is null
            ? group.Label
            : $"{group.Label} - {price.Value.ToString("C2", CultureInfo.CurrentCulture)} per share" +
              (stock!.SharePriceAsOf is { } date ? $" as of {date.ToString("yyyy-MM-dd", CultureInfo.CurrentCulture)}" : "");
    }

    private static void AssetNameCell(TableDescriptor table, string name, bool notIncludedInSplit, bool assignedToPerson, string bg)
    {
        table.Cell().Background(bg).Element(BodyBorder).Text(t =>
        {
            t.Span(name);
            if (notIncludedInSplit)
            {
                t.Span("  †").Bold().FontColor("#B45309");
            }
            if (assignedToPerson)
            {
                t.Span(" ‡").Bold().FontColor("#6B7280");
            }
        });
    }

    private static void PercentCell(TableDescriptor table, decimal percent, string bg)
    {
        table.Cell().Background(bg).Element(BodyBorder).AlignRight()
            .Text((percent / 100m).ToString("P1", CultureInfo.CurrentCulture));
    }

    private static void MoneyTotalCell(TableDescriptor table, decimal amount)
    {
        table.Cell().Element(TotalBorder).AlignRight()
            .Text(amount.ToString("C0", CultureInfo.CurrentCulture)).Bold();
    }

    private static void DeltaMoneyCell(TableDescriptor table, decimal amount) =>
        DeltaTextCell(table, amount.ToString("C0", CultureInfo.CurrentCulture), right: true);

    private static void DeltaTextCell(TableDescriptor table, string text, bool right = false)
    {
        var cell = table.Cell().Element(DeltaBorder);
        var span = (right ? cell.AlignRight() : cell).Text(text);
        span.Italic().FontColor("#666666");
    }

    private static IContainer HeaderBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor(HeadColor).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer BodyBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor("#ECECEC").PaddingVertical(3).PaddingHorizontal(4);

    private static IContainer TotalBorder(IContainer c) =>
        c.BorderTop(1).BorderColor(LineColor).PaddingVertical(3).PaddingHorizontal(4);

    private static IContainer DeltaBorder(IContainer c) =>
        c.PaddingVertical(3).PaddingHorizontal(4);
}
