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
    private const string DefaultTextColor = "#222222";
    private const string MutedTextColor = "#666666";
    private const string FaintTextColor = "#999999";
    private const string EmptyStateTextColor = "#888888";
    private const string PanelBorderColor = "#E6E6E6";
    private const string SectionSubTitleColor = "#555555";
    private const string GroupSubTitleColor = "#444444";
    private const string WarningTextColor = "#B45309";
    private const string WhiteColor = "#FFFFFF";
    private const string ChartAxisColor = "#CFCFCF";
    private const string ChartMarkerColor = "#8A8A8A";
    private const string ChartLabelColor = "#333333";
    private const string BodyBorderColor = "#ECECEC";

    public byte[] Generate(AssetDivisionPdfModel model)
    {
        return GenerateInternal(model, landscape: false, sideBySideBreakdown: false);
    }

    public byte[] GenerateSideBySideLandscape(AssetDivisionPdfModel model)
    {
        return GenerateInternal(model, landscape: true, sideBySideBreakdown: true);
    }

    private static byte[] GenerateInternal(AssetDivisionPdfModel model, bool landscape, bool sideBySideBreakdown)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(landscape ? PageSizes.Letter.Landscape() : PageSizes.Letter);
                page.Margin(sideBySideBreakdown ? 20 : 36);
                page.DefaultTextStyle(t => t.FontSize(10).FontColor(DefaultTextColor));

                page.Header().Element(h => ComposeHeader(h, model));
                page.Content().PaddingVertical(sideBySideBreakdown ? 6 : 10).Element(c => ComposeContent(c, model, sideBySideBreakdown));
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
            if (!string.IsNullOrWhiteSpace(model.ScenarioLabel))
            {
                col.Item().Text(model.ScenarioLabel).FontSize(10).SemiBold().FontColor(MutedTextColor);
            }
            col.Item().Text($"Total asset value: {model.TotalAssetValue.ToString("C0", CultureInfo.CurrentCulture)} · " +
                            $"Shared (divided): {model.DivisionValue.ToString("C0", CultureInfo.CurrentCulture)} · " +
                            $"Outright: {model.OutrightValue.ToString("C0", CultureInfo.CurrentCulture)}")
                .FontSize(9).FontColor(MutedTextColor);
            if (!string.IsNullOrWhiteSpace(model.EstimatedDivorceDate) || !string.IsNullOrWhiteSpace(model.StockValuation))
            {
                col.Item().Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontSize(9).FontColor(MutedTextColor));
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
            col.Item().Text($"Generated {DateTime.Now:yyyy-MM-dd HH:mm}").FontSize(8).FontColor(FaintTextColor);
            col.Item().PaddingTop(6).LineHorizontal(1).LineColor(LineColor);
        });
    }

    private static void ComposeContent(IContainer container, AssetDivisionPdfModel model, bool sideBySideBreakdown)
    {
        container.Column(col =>
        {
            col.Spacing(sideBySideBreakdown ? 10 : 16);

            if (sideBySideBreakdown)
            {
                col.Item().Row(row =>
                {
                    row.Spacing(12);

                    row.RelativeItem().Border(1).BorderColor(PanelBorderColor).Padding(8).Column(left =>
                    {
                        left.Spacing(6);
                        left.Item().Text("Division overview").FontSize(12).Bold().FontColor(HeadColor);
                        if (model.DivisionSlices.Count == 0)
                        {
                            left.Item().Text("No shared assignments yet.").Italic().FontColor(EmptyStateTextColor);
                        }
                        else
                        {
                            left.Item().Row(r =>
                            {
                                r.ConstantItem(110).Height(110).Svg(BuildPieSvg(model.DivisionSlices));
                                r.RelativeItem().PaddingLeft(10).AlignMiddle().Column(legend =>
                                {
                                    legend.Spacing(3);
                                    foreach (var s in model.DivisionSlices)
                                    {
                                        legend.Item().Row(x =>
                                        {
                                            x.ConstantItem(10).Height(8).Background(s.Color);
                                            x.RelativeItem().PaddingLeft(5).Text(s.Label).FontSize(9);
                                            x.ConstantItem(62).AlignRight().Text(s.Value.ToString("C0", CultureInfo.CurrentCulture)).FontSize(9);
                                            x.ConstantItem(40).AlignRight().Text(s.Percent.ToString("P1", CultureInfo.CurrentCulture)).FontSize(8).FontColor(MutedTextColor);
                                        });
                                    }
                                });
                            });
                        }
                    });

                    row.RelativeItem().Border(1).BorderColor(PanelBorderColor).Padding(8).Column(right =>
                    {
                        right.Spacing(6);
                        right.Item().Text("Category allocation").FontSize(12).Bold().FontColor(HeadColor);
                        if (model.CategoryColumns.Count == 0 || model.CategoryColumns.All(c => c.TotalValue <= 0m))
                        {
                            right.Item().Text("No shared category values available.").Italic().FontColor(EmptyStateTextColor);
                        }
                        else
                        {
                            right.Item().Height(145).Svg(BuildCategoryColumnsSvg(model.CategoryColumns));
                        }
                    });
                });
            }
            else
            {
                // ---- Division chart (pie + legend) ----
                col.Item().Text("Division overview").FontSize(13).Bold().FontColor(HeadColor);
                if (model.DivisionSlices.Count == 0)
                {
                    col.Item().Text("No shared assignments yet.").Italic().FontColor(EmptyStateTextColor);
                }
                else
                {
                    col.Item().Row(row =>
                    {
                        row.ConstantItem(130).Height(130).Svg(BuildPieSvg(model.DivisionSlices));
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
                                        .Text(s.Percent.ToString("P1", CultureInfo.CurrentCulture)).FontColor(MutedTextColor);
                                });
                            }
                        });
                    });
                }

                // ---- Category column chart (with 50% marker + per-user portions) ----
                col.Item().Text("Category allocation").FontSize(13).Bold().FontColor(HeadColor);
                if (model.CategoryColumns.Count == 0 || model.CategoryColumns.All(c => c.TotalValue <= 0m))
                {
                    col.Item().Text("No shared category values available.").Italic().FontColor(EmptyStateTextColor);
                }
                else
                {
                    col.Item().Height(205).Svg(BuildCategoryColumnsSvg(model.CategoryColumns));
                }
            }

            if (model.CategoryColumns.Count > 0 && model.CategoryColumns.Any(c => c.TotalValue > 0m))
            {
                if (sideBySideBreakdown)
                {
                    col.Item().Text("Asset allocation summary by category").FontSize(11).SemiBold().FontColor(HeadColor);
                }
                ComposeCategoryAllocationTable(col, model);
            }

            // ---- Per-person breakdown ----
            if (model.PersonBreakdowns.Count > 0)
            {
                if (sideBySideBreakdown)
                {
                    if (HasExcludedAssignments(model.PersonBreakdowns))
                    {
                        col.Item().Text("‡ Not included in the 50/50 division — assigned outright (100%) to this person.")
                            .FontSize(8).Italic().FontColor(WarningTextColor);
                    }

                    ComposeSideBySidePiePages(col, model.PersonBreakdowns);
                    ComposeSideBySideTablePages(col, model.PersonBreakdowns);
                }
                else
                {
                    ComposeDetailedPersonBreakdowns(col, model.PersonBreakdowns);
                }
            }
        });
    }

    private static readonly string[] LiquidGroupLabels = { "Liquid", "Semi-liquid", "Stock" };
    private static readonly string[] SideBySideGroupOrder = { "Liquid", "Semi-liquid", "Stock", "Real Property", "Household Goods" };
    private const int SideBySideCashRowsPerChunk = 8;
    private const int SideBySideStockRowsPerChunk = 7;
    private const int SideBySideHouseholdGoodsRowsPerChunk = 24;

    private static bool HasExcludedAssignments(IReadOnlyList<AssetDivisionPdfPersonBreakdown> people) =>
        people.SelectMany(p => p.AssetGroups)
            .Any(g => g.CashAssets.Any(a => a.Excluded) || g.StockAssets.Any(a => a.Excluded));

    private static void ComposeDetailedPersonBreakdowns(
        ColumnDescriptor col,
        IReadOnlyList<AssetDivisionPdfPersonBreakdown> people)
    {
        foreach (var p in people)
        {
            var liquidGroups = p.AssetGroups.Where(g => LiquidGroupLabels.Contains(g.Label)).ToList();
            var physicalGroups = p.AssetGroups.Where(g => !LiquidGroupLabels.Contains(g.Label)).ToList();

            if (p.LiquidSlices.Count > 0)
            {
                ComposePersonSection(col, p.UserName, "Liquid, semi-liquid & stock",
                    p.LiquidTotal, p.LiquidSlices, liquidGroups);
            }

            if (p.PhysicalSlices.Count > 0)
            {
                ComposePersonSection(col, p.UserName, "Physical assets",
                    p.PhysicalTotal, p.PhysicalSlices, physicalGroups);
            }
        }
    }

    private static void ComposeSideBySidePiePages(
        ColumnDescriptor col,
        IReadOnlyList<AssetDivisionPdfPersonBreakdown> people)
    {
        for (var i = 0; i < people.Count; i += 2)
        {
            var left = people[i];
            var right = i + 1 < people.Count ? people[i + 1] : null;

            col.Item().PageBreak();
            col.Item().Text("Breakdown by category, per person — charts")
                .FontSize(13).Bold().FontColor(HeadColor);
            col.Item().Text(right is null
                    ? left.UserName
                    : $"{left.UserName}  vs  {right.UserName}")
                .FontSize(10).SemiBold().FontColor(MutedTextColor);

            col.Item().Row(row =>
            {
                row.Spacing(12);
                row.RelativeItem().Element(c => ComposeSideBySidePiePanel(
                    c, left, "Liquid, semi-liquid & stock", left.LiquidSlices, left.LiquidTotal));
                row.RelativeItem().Element(c => ComposeSideBySidePiePanel(
                    c, right, "Liquid, semi-liquid & stock", right?.LiquidSlices, right?.LiquidTotal ?? 0m));
            });

            col.Item().Row(row =>
            {
                row.Spacing(12);
                row.RelativeItem().Element(c => ComposeSideBySidePiePanel(
                    c, left, "Physical assets", left.PhysicalSlices, left.PhysicalTotal));
                row.RelativeItem().Element(c => ComposeSideBySidePiePanel(
                    c, right, "Physical assets", right?.PhysicalSlices, right?.PhysicalTotal ?? 0m));
            });
        }
    }

    private static void ComposeSideBySideTablePages(
        ColumnDescriptor col,
        IReadOnlyList<AssetDivisionPdfPersonBreakdown> people)
    {
        for (var i = 0; i < people.Count; i += 2)
        {
            var left = people[i];
            var right = i + 1 < people.Count ? people[i + 1] : null;

            col.Item().PageBreak();
            col.Item().Text("Breakdown by category and asset, per person — detail tables")
                .FontSize(13).Bold().FontColor(HeadColor);
            col.Item().Text(right is null
                    ? left.UserName
                    : $"{left.UserName}  vs  {right.UserName}")
                .FontSize(10).SemiBold().FontColor(MutedTextColor);

            foreach (var groupLabel in SideBySideGroupOrder)
            {
                var leftGroup = left.AssetGroups.FirstOrDefault(g => string.Equals(g.Label, groupLabel, StringComparison.Ordinal));
                var rightGroup = right?.AssetGroups.FirstOrDefault(g => string.Equals(g.Label, groupLabel, StringComparison.Ordinal));
                var hasLeft = leftGroup is not null;
                var hasRight = rightGroup is not null;
                if (!hasLeft && !hasRight)
                {
                    continue;
                }

                var chunks = Math.Max(
                    GroupChunkCount(leftGroup),
                    GroupChunkCount(rightGroup));
                for (var chunkIndex = 0; chunkIndex < chunks; chunkIndex++)
                {
                    if ((groupLabel == "Household Goods" || groupLabel == "Stock") && chunkIndex == 0)
                    {
                        col.Item().PageBreak();
                    }

                    var title = chunkIndex == 0 ? groupLabel : $"{groupLabel} (cont.)";
                    col.Item().Text(title).FontSize(10).SemiBold().FontColor(HeadColor);
                    col.Item().Row(row =>
                    {
                        row.Spacing(12);
                        row.RelativeItem().Element(c => ComposeSideBySideGroupPanel(c, left, groupLabel, chunkIndex));
                        row.RelativeItem().Element(c => ComposeSideBySideGroupPanel(c, right, groupLabel, chunkIndex));
                    });
                }
            }
        }
    }

    private static void ComposeSideBySidePiePanel(
        IContainer container,
        AssetDivisionPdfPersonBreakdown? person,
        string title,
        IReadOnlyList<AssetDivisionPdfSlice>? slices,
        decimal total,
        bool showBorder = true)
    {
        var panel = showBorder
            ? container.Border(1).BorderColor(PanelBorderColor).Padding(8)
            : container;

        panel.Column(card =>
        {
            card.Spacing(6);
            card.Item().Text(person?.UserName ?? string.Empty).FontSize(11).SemiBold().FontColor(HeadColor);
            card.Item().Text($"{title} — {total.ToString("C0", CultureInfo.CurrentCulture)}")
                .FontSize(10).SemiBold().FontColor(SectionSubTitleColor);

            if (slices is null || slices.Count == 0)
            {
                card.Item().Text("No assignments.").Italic().FontColor(EmptyStateTextColor);
                return;
            }

            card.Item().Row(row =>
            {
                row.ConstantItem(92).Height(92).Svg(BuildPieSvg(slices));
                row.RelativeItem().PaddingLeft(10).AlignMiddle().Column(legend =>
                {
                    legend.Spacing(3);
                    foreach (var s in slices)
                    {
                        legend.Item().Row(r =>
                        {
                            r.ConstantItem(10).Height(8).Background(s.Color);
                            r.RelativeItem().PaddingLeft(5).Text(s.Label).FontSize(9);
                            r.ConstantItem(62).AlignRight()
                                .Text(s.Value.ToString("C0", CultureInfo.CurrentCulture)).FontSize(9);
                            r.ConstantItem(40).AlignRight()
                                .Text(s.Percent.ToString("P1", CultureInfo.CurrentCulture))
                                .FontSize(8).FontColor(MutedTextColor);
                        });
                    }
                });
            });
        });
    }

    private static void ComposeSideBySideGroupPanel(
        IContainer container,
        AssetDivisionPdfPersonBreakdown? person,
        string groupLabel,
        int chunkIndex)
    {
        container.Border(1).BorderColor(PanelBorderColor).Padding(8).DefaultTextStyle(t => t.FontSize(8.5f)).Column(panel =>
        {
            panel.Spacing(5);
            panel.Item().Text(person?.UserName ?? string.Empty).FontSize(10).SemiBold().FontColor(HeadColor);

            if (person is null)
            {
                return;
            }

            var group = person.AssetGroups.FirstOrDefault(g => string.Equals(g.Label, groupLabel, StringComparison.Ordinal));
            if (group is null)
            {
                if (chunkIndex == 0)
                {
                    panel.Item().Text("No assignments.").Italic().FontColor(EmptyStateTextColor);
                }
                return;
            }

            var rowsPerChunk = SideBySideRowsPerChunk(group);
            var cashRows = group.CashAssets.OrderByDescending(x => x.Amount)
                .Skip(chunkIndex * rowsPerChunk)
                .Take(rowsPerChunk)
                .ToList();
            var stockRows = group.StockAssets.OrderByDescending(x => x.Amount)
                .Skip(chunkIndex * rowsPerChunk)
                .Take(rowsPerChunk)
                .ToList();
            if (!group.IsStock && cashRows.Count == 0)
            {
                return;
            }
            if (group.IsStock && stockRows.Count == 0)
            {
                return;
            }

            panel.Item().Text(group.IsStock ? StockGroupTitle(group) : group.Label)
                .FontSize(9.5f).SemiBold().FontColor(GroupSubTitleColor);

            if (group.IsStock)
            {
                panel.Item().Table(table => ComposeStockAssetTableCompact(table, stockRows));
            }
            else
            {
                panel.Item().Table(table => ComposeCashAssetTableCompact(table, cashRows));
            }
        });
    }

    private static int GroupChunkCount(AssetDivisionPdfAssetGroup? group)
    {
        if (group is null)
        {
            return 0;
        }

        var size = SideBySideRowsPerChunk(group);
        var count = group.IsStock ? group.StockAssets.Count : group.CashAssets.Count;
        return Math.Max(1, (int)Math.Ceiling(count / (double)size));
    }

    private static int SideBySideRowsPerChunk(AssetDivisionPdfAssetGroup group)
    {
        if (!group.IsStock && string.Equals(group.Label, "Household Goods", StringComparison.Ordinal))
        {
            return SideBySideHouseholdGoodsRowsPerChunk;
        }

        return group.IsStock ? SideBySideStockRowsPerChunk : SideBySideCashRowsPerChunk;
    }

    // Renders one pie chart, its legend, and the supporting detail tables, starting on a fresh page.
    private static void ComposePersonSection(
        ColumnDescriptor col,
        string userName,
        string sectionTitle,
        decimal total,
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
                person.Item().Text($"{sectionTitle} — {total.ToString("C0", CultureInfo.CurrentCulture)}")
                    .FontSize(11).SemiBold().FontColor(SectionSubTitleColor);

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
                                    .Text(s.Percent.ToString("P1", CultureInfo.CurrentCulture)).FontColor(MutedTextColor);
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
                if (hasExcluded)
                {
                    person.Item().Text("‡ Not included in the 50/50 division — assigned outright (100%) to this person.")
                        .FontSize(8).Italic().FontColor(WarningTextColor);
                }
            });
        });
    }

    private static string BuildPieSvg(IReadOnlyList<AssetDivisionPdfSlice> slices)
    {
        var paths = string.Concat(slices.Select(s =>
            $"<path d=\"{s.SvgPath}\" fill=\"{s.Color}\" stroke=\"{WhiteColor.ToLowerInvariant()}\" stroke-width=\"0.01\"/>"));
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"-1.05 -1.05 2.1 2.1\">{paths}</svg>";
    }

    private static string BuildCategoryColumnsSvg(IReadOnlyList<AssetDivisionPdfCategoryColumn> categories)
    {
        const decimal width = 480m;
        const decimal height = 200m;
        const decimal left = 48m;
        const decimal right = 18m;
        const decimal top = 18m;
        const decimal bottom = 56m;
        var plotWidth = width - left - right;
        var plotHeight = height - top - bottom;

        var maxBarValue = categories
            .SelectMany(c => c.UserPortions.Select(p => p.Value).Append(c.HalfValue))
            .DefaultIfEmpty(1m)
            .Max();
        if (maxBarValue <= 0m)
        {
            maxBarValue = 1m;
        }
        var n = Math.Max(categories.Count, 1);
        var slot = plotWidth / n;
        var maxUsers = Math.Max(categories.Max(c => c.UserPortions.Count), 1);
        var groupWidth = Math.Min(120m, slot * 0.82m);
        var innerGap = 4m;
        var barWidth = Math.Max(8m, (groupWidth - innerGap * (maxUsers - 1)) / maxUsers);

        var svg = new List<string>
        {
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {F(width)} {F(height)}\">",
            $"<line x1=\"{F(left)}\" y1=\"{F(height - bottom)}\" x2=\"{F(width - right)}\" y2=\"{F(height - bottom)}\" stroke=\"{ChartAxisColor.ToLowerInvariant()}\" stroke-width=\"1\"/>",
            $"<line x1=\"{F(left)}\" y1=\"{F(top)}\" x2=\"{F(left)}\" y2=\"{F(height - bottom)}\" stroke=\"{ChartAxisColor.ToLowerInvariant()}\" stroke-width=\"1\"/>"
        };

        for (var i = 0; i < categories.Count; i++)
        {
            var c = categories[i];
            var xCenter = left + slot * i + slot / 2m;
            var groupLeft = xCenter - groupWidth / 2m;
            var ordered = c.UserPortions.Where(p => p.Value > 0m).ToList();

            for (var j = 0; j < ordered.Count; j++)
            {
                var part = ordered[j];
                var h = (part.Value / maxBarValue) * plotHeight;
                if (h <= 0m)
                {
                    continue;
                }
                var x = groupLeft + j * (barWidth + innerGap);
                var y = top + (plotHeight - h);
                svg.Add($"<rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(barWidth)}\" height=\"{F(h)}\" fill=\"{part.Color}\"/>");
            }

            // 50% marker for this category + amount label.
            var halfY = top + (plotHeight - (c.HalfValue / maxBarValue) * plotHeight);
            svg.Add($"<line x1=\"{F(groupLeft - 6)}\" y1=\"{F(halfY)}\" x2=\"{F(groupLeft + groupWidth + 6)}\" y2=\"{F(halfY)}\" stroke=\"{ChartMarkerColor.ToLowerInvariant()}\" stroke-width=\"1\" stroke-dasharray=\"3,2\"/>");

            // Total amount at the top of each column.
            var topValue = ordered.Count == 0 ? 0m : ordered.Max(p => p.Value);
            var topY = top + (plotHeight - (topValue / maxBarValue) * plotHeight);
            svg.Add($"<text x=\"{F(xCenter)}\" y=\"{F(Math.Max(10m, topY - 4))}\" text-anchor=\"middle\" font-size=\"9\" fill=\"{ChartLabelColor}\">{EscapeXml(FormatCompactNumber(c.TotalValue))}</text>");

            // Category label and optional sub-label.
            svg.Add($"<text x=\"{F(xCenter)}\" y=\"{F(height - bottom + 16)}\" text-anchor=\"middle\" font-size=\"9\" fill=\"{ChartLabelColor}\">{EscapeXml(c.Label)}</text>");
            if (!string.IsNullOrWhiteSpace(c.SubLabel))
            {
                svg.Add($"<text x=\"{F(xCenter)}\" y=\"{F(height - bottom + 27)}\" text-anchor=\"middle\" font-size=\"8\" fill=\"{MutedTextColor}\">{EscapeXml(c.SubLabel!)}</text>");
            }
        }

        svg.Add("</svg>");
        return string.Join(string.Empty, svg);
    }

    private static void ComposeCategoryAllocationTable(ColumnDescriptor col, AssetDivisionPdfModel model)
    {
        col.Item().Table(table =>
        {
            var hasTwoUsers = model.Users.Count == 2;

            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(2.4f);
                if (hasTwoUsers)
                {
                    c.RelativeColumn(1.4f); // user 1
                    c.RelativeColumn(1.2f); // split %
                    c.RelativeColumn(1.4f); // user 2
                }
                else
                {
                    foreach (var _ in model.Users)
                    {
                        c.RelativeColumn(1.4f);
                    }
                }
                c.RelativeColumn(1.4f);
                c.RelativeColumn(1.4f);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderBorder).Text("Category").Bold();
                header.Cell().Element(HeaderBorder).AlignRight().Text("Total").Bold();
                header.Cell().Element(HeaderBorder).AlignRight().Text("50% marker").Bold();
                if (hasTwoUsers)
                {
                    header.Cell().Element(HeaderBorder).AlignRight().Text(model.Users[0].UserName).Bold();
                    header.Cell().Element(HeaderBorder).AlignRight().Text("% Split").Bold();
                    header.Cell().Element(HeaderBorder).AlignRight().Text(model.Users[1].UserName).Bold();
                }
                else
                {
                    foreach (var u in model.Users)
                    {
                        header.Cell().Element(HeaderBorder).AlignRight().Text(u.UserName).Bold();
                    }
                }
            });

            var zebra = false;
            foreach (var category in model.CategoryColumns)
            {
                var bg = zebra ? ZebraColor : WhiteColor;
                table.Cell().Background(bg).Element(BodyBorder).Column(c =>
                {
                    c.Item().Text(category.Label);
                    if (!string.IsNullOrWhiteSpace(category.SubLabel))
                    {
                        c.Item().Text(category.SubLabel).FontSize(8).FontColor(MutedTextColor);
                    }
                });

                MoneyCell(table, category.TotalValue, bg);
                MoneyCell(table, category.HalfValue, bg);

                if (hasTwoUsers)
                {
                    var u1 = category.UserPortions.FirstOrDefault(p => string.Equals(p.UserName, model.Users[0].UserName, StringComparison.Ordinal))?.Value ?? 0m;
                    var u2 = category.UserPortions.FirstOrDefault(p => string.Equals(p.UserName, model.Users[1].UserName, StringComparison.Ordinal))?.Value ?? 0m;
                    MoneyCell(table, u1, bg);
                    table.Cell().Background(bg).Element(BodyBorder).AlignRight()
                        .Text(FormatSplitText(u1, u2));
                    MoneyCell(table, u2, bg);
                }
                else
                {
                    foreach (var u in model.Users)
                    {
                        var value = category.UserPortions
                            .FirstOrDefault(p => string.Equals(p.UserName, u.UserName, StringComparison.Ordinal))
                            ?.Value ?? 0m;
                        MoneyCell(table, value, bg);
                    }
                }


                zebra = !zebra;
            }

            table.Cell().Element(TotalBorder).Text("Total").Bold();

            MoneyTotalCell(table, model.CategoryColumns.Sum(c => c.TotalValue));
            MoneyTotalCell(table, model.CategoryColumns.Sum(c => c.HalfValue));

            if (hasTwoUsers)
            {
                var total1 = model.CategoryColumns.Sum(c =>
                    c.UserPortions.FirstOrDefault(p => string.Equals(p.UserName, model.Users[0].UserName, StringComparison.Ordinal))?.Value ?? 0m);
                var total2 = model.CategoryColumns.Sum(c =>
                    c.UserPortions.FirstOrDefault(p => string.Equals(p.UserName, model.Users[1].UserName, StringComparison.Ordinal))?.Value ?? 0m);
                MoneyTotalCell(table, total1);
                table.Cell().Element(TotalBorder).AlignRight().Text(FormatSplitText(total1, total2)).Bold();
                MoneyTotalCell(table, total2);
            }
            else
            {
                foreach (var u in model.Users)
                {
                    var total = model.CategoryColumns.Sum(c =>
                        c.UserPortions.FirstOrDefault(p => string.Equals(p.UserName, u.UserName, StringComparison.Ordinal))?.Value ?? 0m);
                    MoneyTotalCell(table, total);
                }
            }

            table.Cell().Element(DeltaBorder).Text("Delta").Italic().FontColor(MutedTextColor);
            DeltaTextCell(table, string.Empty, right: true);
            DeltaTextCell(table, string.Empty, right: true);
            if (hasTwoUsers)
            {
                var total1 = model.CategoryColumns.Sum(c =>
                    c.UserPortions.FirstOrDefault(p => string.Equals(p.UserName, model.Users[0].UserName, StringComparison.Ordinal))?.Value ?? 0m);
                var total2 = model.CategoryColumns.Sum(c =>
                    c.UserPortions.FirstOrDefault(p => string.Equals(p.UserName, model.Users[1].UserName, StringComparison.Ordinal))?.Value ?? 0m);
                var delta = Math.Abs(total1 - total2);
                if (total1 > total2 && delta > 0m) DeltaMoneyCell(table, delta); else DeltaTextCell(table, string.Empty, right: true);
                DeltaTextCell(table, string.Empty, right: true);
                if (total2 > total1 && delta > 0m) DeltaMoneyCell(table, delta); else DeltaTextCell(table, string.Empty, right: true);
            }
            else
            {
                var totalHalf = model.CategoryColumns.Sum(c => c.HalfValue);
                foreach (var u in model.Users)
                {
                    var total = model.CategoryColumns.Sum(c =>
                        c.UserPortions.FirstOrDefault(p => string.Equals(p.UserName, u.UserName, StringComparison.Ordinal))?.Value ?? 0m);
                    var delta = total - totalHalf;
                    if (delta > 0m)
                    {
                        DeltaMoneyCell(table, delta);
                    }
                    else
                    {
                        DeltaTextCell(table, string.Empty, right: true);
                    }
                }
            }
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
            .Text(amount.ToString("C0", CultureInfo.CurrentCulture));
    }

    private static void ShareCell(TableDescriptor table, decimal? shares, string bg, bool decimals = true)
    {
        table.Cell().Background(bg).Element(BodyBorder).AlignRight()
            .Text(shares is null ? "" : shares.Value.ToString(decimals ? "N2" : "N0", CultureInfo.CurrentCulture));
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
        foreach (var row in rows.OrderByDescending(x => x.Amount))
        {
            var bg = zebra ? ZebraColor : WhiteColor;
            AssetNameCell(table, row.AssetName, row.Excluded, row.Excluded && row.Amount > 0m, bg);
            if (row.Excluded)
            {
                table.Cell().ColumnSpan(3).Background(bg).Element(BodyBorder).AlignCenter()
                    .Text($"Assigned to {row.AssignedToUserName ?? "Unassigned"}").Italic().FontColor(MutedTextColor);
            }
            else
            {
                MoneyCell(table, row.AssetTotal, bg);
                PercentCell(table, row.Percent, bg);
                MoneyCell(table, row.Amount, bg);
            }
            zebra = !zebra;
        }

        table.Cell().Element(TotalBorder).Text("Total").Bold();
        var totalAssetValue = rows.Where(x => !x.Excluded).Sum(x => x.AssetTotal);
        var totalAmount = rows.Where(x => !x.Excluded).Sum(x => x.Amount);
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
        foreach (var row in rows.OrderByDescending(x => x.Amount))
        {
            var bg = zebra ? ZebraColor : WhiteColor;
            AssetNameCell(table, row.AssetName, row.Excluded, row.Excluded && row.Amount > 0m, bg);
            if (row.Excluded)
            {
                table.Cell().ColumnSpan(4).Background(bg).Element(BodyBorder).AlignCenter()
                    .Text($"Assigned to {row.AssignedToUserName ?? "Unassigned"}").Italic().FontColor(MutedTextColor);
            }
            else
            {
                ShareCell(table, row.MaritalShares, bg);
                PercentCell(table, row.Percent, bg);
                ShareCell(table, row.PersonShares, bg);
                MoneyCell(table, row.Amount, bg);
            }
            zebra = !zebra;
        }

        table.Cell().Element(TotalBorder).Text("Total").Bold();
        var totalMaritalShares = rows.Where(x => !x.Excluded).Sum(x => x.MaritalShares);
        var totalPersonShares = rows.Where(x => !x.Excluded).Sum(x => x.PersonShares);
        var totalAssetValue = rows.Where(x => !x.Excluded).Sum(x => x.MaritalShares * x.SharePrice);
        var totalAmount = rows.Where(x => !x.Excluded).Sum(x => x.Amount);
        ShareTotalCell(table, totalMaritalShares);
        table.Cell().Element(TotalBorder).AlignRight()
            .Text((totalAssetValue > 0m ? totalAmount / totalAssetValue : 0m).ToString("P1", CultureInfo.CurrentCulture)).Bold();
        ShareTotalCell(table, totalPersonShares);
        MoneyTotalCell(table, totalAmount);
    }

    private static void ComposeCashAssetTableCompact(TableDescriptor table, IReadOnlyList<AssetDivisionPdfCashAssetRow> rows)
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
        foreach (var row in rows)
        {
            var bg = zebra ? ZebraColor : WhiteColor;
            AssetNameCell(table, row.AssetName, row.Excluded, row.Excluded && row.Amount > 0m, bg);
            if (row.Excluded)
            {
                table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text("—").FontColor(MutedTextColor);
                PercentCell(table, row.Percent, bg);
                table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text("—").FontColor(MutedTextColor);
            }
            else
            {
                MoneyCell(table, row.AssetTotal, bg);
                PercentCell(table, row.Percent, bg);
                MoneyCell(table, row.Amount, bg);
            }
            zebra = !zebra;
        }

        table.Cell().Element(TotalBorder).Text("Total").Bold();
        var totalAssetValue = rows.Where(x => !x.Excluded).Sum(x => x.AssetTotal);
        var totalAmount = rows.Where(x => !x.Excluded).Sum(x => x.Amount);
        MoneyTotalCell(table, totalAssetValue);
        table.Cell().Element(TotalBorder).AlignRight()
            .Text((totalAssetValue > 0m ? totalAmount / totalAssetValue : 0m).ToString("P1", CultureInfo.CurrentCulture)).Bold();
        MoneyTotalCell(table, totalAmount);
    }

    private static void ComposeStockAssetTableCompact(TableDescriptor table, IReadOnlyList<AssetDivisionPdfStockAssetRow> rows)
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
        foreach (var row in rows)
        {
            var bg = zebra ? ZebraColor : WhiteColor;
            AssetNameCell(table, row.AssetName, row.Excluded, row.Excluded && row.Amount > 0m, bg);
            if (row.Excluded)
            {
                table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text("—").FontColor(MutedTextColor);
                PercentCell(table, row.Percent, bg);
                table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text("—").FontColor(MutedTextColor);
                table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text("—").FontColor(MutedTextColor);
            }
            else
            {
                ShareCell(table, row.MaritalShares, bg);
                PercentCell(table, row.Percent, bg);
                ShareCell(table, row.PersonShares, bg);
                MoneyCell(table, row.Amount, bg);
            }
            zebra = !zebra;
        }

        table.Cell().Element(TotalBorder).Text("Total").Bold();
        var totalMaritalShares = rows.Where(x => !x.Excluded).Sum(x => x.MaritalShares);
        var totalPersonShares = rows.Where(x => !x.Excluded).Sum(x => x.PersonShares);
        var totalAssetValue = rows.Where(x => !x.Excluded).Sum(x => x.MaritalShares * x.SharePrice);
        var totalAmount = rows.Where(x => !x.Excluded).Sum(x => x.Amount);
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

    private static void AssetNameCell(TableDescriptor table, string name, bool excluded, bool assigned, string bg)
    {
        table.Cell().Background(bg).Element(BodyBorder).Text(t =>
        {
            t.Span(name);
            if (excluded)
            {
                t.Span("  †").Bold().FontColor(WarningTextColor);
            }
            if (assigned)
            {
                t.Span("  ‡").Bold().FontColor(WarningTextColor);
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

    private static void ShareTotalCell(TableDescriptor table, decimal shares)
    {
        table.Cell().Element(TotalBorder).AlignRight()
            .Text(shares.ToString("N2", CultureInfo.CurrentCulture)).Bold();
    }

    private static void DeltaMoneyCell(TableDescriptor table, decimal amount) =>
        DeltaTextCell(table, amount.ToString("C0", CultureInfo.CurrentCulture), right: true);

    private static void DeltaTextCell(TableDescriptor table, string text, bool right = false)
    {
        var cell = table.Cell().Element(DeltaBorder);
        var span = (right ? cell.AlignRight() : cell).Text(text);
        span.Italic().FontColor(MutedTextColor);
    }

    private static IContainer HeaderBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor(HeadColor).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer BodyBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor(BodyBorderColor).PaddingVertical(3).PaddingHorizontal(4);

    private static IContainer TotalBorder(IContainer c) =>
        c.BorderTop(1).BorderColor(LineColor).PaddingVertical(3).PaddingHorizontal(4);

    private static IContainer DeltaBorder(IContainer c) =>
        c.PaddingVertical(3).PaddingHorizontal(4);

    private static string EscapeXml(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static string F(decimal value) =>
        value.ToString(CultureInfo.InvariantCulture);

    private static string FormatCompactNumber(decimal value)
    {
        var abs = Math.Abs(value);
        if (abs >= 1_000_000m)
        {
            return (value / 1_000_000m).ToString("0.##", CultureInfo.CurrentCulture) + "M";
        }
        if (abs >= 1_000m)
        {
            return (value / 1_000m).ToString("0.#", CultureInfo.CurrentCulture) + "k";
        }
        return value.ToString("0", CultureInfo.CurrentCulture);
    }

    private static string FormatCompactMoney(decimal value)
    {
        var abs = Math.Abs(value);
        if (abs >= 1_000_000m)
        {
            return "$" + (value / 1_000_000m).ToString("0.##", CultureInfo.CurrentCulture) + "M";
        }
        if (abs >= 1_000m)
        {
            return "$" + (value / 1_000m).ToString("0.#", CultureInfo.CurrentCulture) + "k";
        }
        return value.ToString("C0", CultureInfo.CurrentCulture);
    }

    private static string FormatSplitText(decimal first, decimal second)
    {
        var total = first + second;
        if (total <= 0m)
        {
            return "—";
        }

        var p1 = first / total * 100m;
        var p2 = second / total * 100m;
        var r1 = Math.Round(p1, 0, MidpointRounding.AwayFromZero);
        var r2 = Math.Round(p2, 0, MidpointRounding.AwayFromZero);

        if (Math.Abs(r1 - 50m) < 0.5m && Math.Abs(r2 - 50m) < 0.5m)
        {
            return "50%";
        }

        return $"{r1.ToString("0", CultureInfo.CurrentCulture)}% / {r2.ToString("0", CultureInfo.CurrentCulture)}%";
    }
}
