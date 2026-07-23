using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FinSight.Web.Services;

public sealed class AssetDivisionWhatIfPdfService
{
    private const string HeadColor = "#3E4967";
    private const string LineColor = "#D0D0D0";
    private const string ZebraColor = "#F3F4F6";
    private const string TextColor = "#222222";
    private const string MutedColor = "#666666";
    private const string WhiteColor = "#FFFFFF";

    public byte[] Generate(AssetDivisionWhatIfPdfModel model)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter.Landscape());
                page.Margin(22);
                page.DefaultTextStyle(t => t.FontSize(9).FontColor(TextColor));

                page.Header().Element(h => ComposeHeader(h, model));
                page.Content().PaddingVertical(6).Element(c => ComposeContent(c, model));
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

    private static void ComposeHeader(IContainer container, AssetDivisionWhatIfPdfModel model)
    {
        container.Column(col =>
        {
            col.Item().Text("FinSight — Asset Division What-If").FontSize(16).Bold().FontColor(HeadColor);
            col.Item().Text($"Selected person: {model.PersonName}").FontSize(10).SemiBold().FontColor(MutedColor);
            col.Item().Text(
                    $"Portfolio: {model.TotalAssetValue.ToString("C0", CultureInfo.CurrentCulture)} · " +
                    $"Current: {model.BaselineTotal.ToString("C0", CultureInfo.CurrentCulture)} · " +
                    $"Scenario A: {model.Scenario1Total.ToString("C0", CultureInfo.CurrentCulture)} · " +
                    $"Scenario B: {model.Scenario2Total.ToString("C0", CultureInfo.CurrentCulture)} · " +
                    $"Scenario C: {model.Scenario3Total.ToString("C0", CultureInfo.CurrentCulture)}")
                .FontSize(9).FontColor(MutedColor);
            col.Item().Text($"Generated {DateTime.Now:yyyy-MM-dd HH:mm}").FontSize(8).FontColor(MutedColor);
            col.Item().PaddingTop(4).LineHorizontal(1).LineColor(LineColor);
        });
    }

    private static void ComposeContent(IContainer container, AssetDivisionWhatIfPdfModel model)
    {
        container.Column(col =>
        {
            col.Spacing(10);
            ComposeSummary(col, model);
            foreach (var group in model.Groups)
            {
                col.Item().Text(group.Label).FontSize(11).SemiBold().FontColor(HeadColor);
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(2.6f);
                        c.RelativeColumn(1.5f);
                        c.RelativeColumn(1.3f);
                        c.RelativeColumn(1.0f);
                        c.RelativeColumn(1.0f);
                        c.RelativeColumn(1.0f);
                        c.RelativeColumn(1.0f);
                    });

                    table.Header(h =>
                    {
                        h.Cell().Element(HeaderCell).Text("Asset").Bold();
                        h.Cell().Element(HeaderCell).Text("Type").Bold();
                        h.Cell().Element(HeaderCell).AlignRight().Text("Value").Bold();
                        h.Cell().Element(HeaderCell).AlignRight().Text("Current (% / $)").Bold();
                        h.Cell().Element(HeaderCell).AlignRight().Text("Scenario A (% / $)").Bold();
                        h.Cell().Element(HeaderCell).AlignRight().Text("Scenario B (% / $)").Bold();
                        h.Cell().Element(HeaderCell).AlignRight().Text("Scenario C (% / $)").Bold();
                    });

                    var zebra = false;
                    foreach (var row in group.Rows)
                    {
                        var bg = zebra ? ZebraColor : WhiteColor;
                        table.Cell().Background(bg).Element(BodyCell).Text(row.AssetName);
                        table.Cell().Background(bg).Element(BodyCell).Text(row.AssetTypeName);
                        table.Cell().Background(bg).Element(BodyCell).AlignRight().Text(row.AssetValue.ToString("C0", CultureInfo.CurrentCulture));
                        ScenarioCell(table, bg, row.AssetValue, row.BaselinePercent);
                        ScenarioCell(table, bg, row.AssetValue, row.Scenario1Percent);
                        ScenarioCell(table, bg, row.AssetValue, row.Scenario2Percent);
                        ScenarioCell(table, bg, row.AssetValue, row.Scenario3Percent);
                        zebra = !zebra;
                    }

                    table.Cell().Element(TotalCell).Text("Group totals").Bold();
                    table.Cell().Element(TotalCell).Text(string.Empty);
                    table.Cell().Element(TotalCell).AlignRight().Text(group.GroupTotalValue.ToString("C0", CultureInfo.CurrentCulture)).Bold();
                    table.Cell().Element(TotalCell).AlignRight().Text(group.BaselineAmount.ToString("C0", CultureInfo.CurrentCulture)).Bold();
                    table.Cell().Element(TotalCell).AlignRight().Text(group.Scenario1Amount.ToString("C0", CultureInfo.CurrentCulture)).Bold();
                    table.Cell().Element(TotalCell).AlignRight().Text(group.Scenario2Amount.ToString("C0", CultureInfo.CurrentCulture)).Bold();
                    table.Cell().Element(TotalCell).AlignRight().Text(group.Scenario3Amount.ToString("C0", CultureInfo.CurrentCulture)).Bold();

                    table.Cell().Element(BodyCell).Text("Allocation / Δ vs other side").Italic().FontColor(MutedColor);
                    table.Cell().Element(BodyCell).Text("50/50 target").Italic().FontColor(MutedColor);
                    table.Cell().Element(BodyCell).AlignRight().Text((group.GroupTotalValue / 2m).ToString("C0", CultureInfo.CurrentCulture)).Italic().FontColor(MutedColor);
                    AllocationDeltaCell(table, group.BaselineAmount, group.GroupTotalValue);
                    AllocationDeltaCell(table, group.Scenario1Amount, group.GroupTotalValue);
                    AllocationDeltaCell(table, group.Scenario2Amount, group.GroupTotalValue);
                    AllocationDeltaCell(table, group.Scenario3Amount, group.GroupTotalValue);
                });
            }
        });
    }

    private static void ComposeSummary(ColumnDescriptor col, AssetDivisionWhatIfPdfModel model)
    {
        var total = model.TotalAssetValue;
        var half = total / 2m;

        col.Item().Row(row =>
        {
            row.Spacing(10);
            row.RelativeItem().Border(1).BorderColor(LineColor).Padding(8).Column(left =>
            {
                left.Spacing(2);
                left.Item().Text("Included assets total").FontSize(8).FontColor(MutedColor);
                left.Item().Text(total.ToString("C0", CultureInfo.CurrentCulture)).FontSize(13).Bold().FontColor(HeadColor);
            });
            row.RelativeItem().Border(1).BorderColor(LineColor).Padding(8).Column(right =>
            {
                right.Spacing(2);
                right.Item().Text("50/50 target (each)").FontSize(8).FontColor(MutedColor);
                right.Item().Text(half.ToString("C0", CultureInfo.CurrentCulture)).FontSize(13).Bold().FontColor(HeadColor);
            });
        });

        col.Item().Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(1.6f);
                c.RelativeColumn(1.4f);
                c.RelativeColumn(1.0f);
                c.RelativeColumn(1.4f);
                c.RelativeColumn(1.0f);
                c.RelativeColumn(1.0f);
            });

            table.Header(h =>
            {
                h.Cell().Element(HeaderCell).Text("Division").Bold();
                h.Cell().Element(HeaderCell).AlignRight().Text($"{model.PersonName} amount").Bold();
                h.Cell().Element(HeaderCell).AlignRight().Text($"{model.PersonName} %").Bold();
                h.Cell().Element(HeaderCell).AlignRight().Text($"{model.OtherPersonName} amount").Bold();
                h.Cell().Element(HeaderCell).AlignRight().Text($"{model.OtherPersonName} %").Bold();
                h.Cell().Element(HeaderCell).AlignRight().Text("$ delta").Bold();
            });

            SummaryRow(table, "Current division", model.BaselineTotal, total);
            SummaryRow(table, "Scenario A", model.Scenario1Total, total);
            SummaryRow(table, "Scenario B", model.Scenario2Total, total);
            SummaryRow(table, "Scenario C", model.Scenario3Total, total);
        });
    }

    private static void SummaryRow(TableDescriptor table, string label, decimal selectedAmount, decimal total)
    {
        var otherAmount = total - selectedAmount;
        var delta = selectedAmount - otherAmount;
        table.Cell().Element(BodyCell).Text(label);
        table.Cell().Element(BodyCell).AlignRight().Text(selectedAmount.ToString("C0", CultureInfo.CurrentCulture));
        table.Cell().Element(BodyCell).AlignRight().Text((total > 0m ? selectedAmount / total : 0m).ToString("P1", CultureInfo.CurrentCulture));
        table.Cell().Element(BodyCell).AlignRight().Text(otherAmount.ToString("C0", CultureInfo.CurrentCulture));
        table.Cell().Element(BodyCell).AlignRight().Text((total > 0m ? otherAmount / total : 0m).ToString("P1", CultureInfo.CurrentCulture));
        var deltaColor = delta < 0m ? Colors.Red.Medium : delta > 0m ? Colors.Green.Darken2 : MutedColor;
        table.Cell().Element(BodyCell).AlignRight().Text(SignedMoney(delta)).FontColor(deltaColor);
    }

    private static string Pct(decimal percent) => (percent / 100m).ToString("P1", CultureInfo.CurrentCulture);
    private static decimal ScenarioAmount(decimal assetValue, decimal percent) => assetValue * percent / 100m;
    private static decimal DeltaFromOtherSide(decimal scenarioAmount, decimal total) => scenarioAmount - (total - scenarioAmount);

    private static void AllocationDeltaCell(TableDescriptor table, decimal scenarioAmount, decimal total)
    {
        var pctText = (total > 0m ? scenarioAmount / total : 0m).ToString("P1", CultureInfo.CurrentCulture);
        var delta = DeltaFromOtherSide(scenarioAmount, total);
        var deltaColor = delta < 0m ? Colors.Red.Medium : delta > 0m ? Colors.Green.Darken2 : MutedColor;

        table.Cell().Element(BodyCell).AlignRight().Text(t =>
        {
            t.Span(pctText).Italic().FontColor(MutedColor);
            t.Span(" (").Italic().FontColor(MutedColor);
            t.Span(SignedMoney(delta)).Italic().FontColor(deltaColor);
            t.Span(")").Italic().FontColor(MutedColor);
        });
    }

    private static string SignedMoney(decimal amount)
    {
        if (amount < 0m)
        {
            return "-$" + Math.Abs(amount).ToString("N0", CultureInfo.CurrentCulture);
        }
        return "$" + amount.ToString("N0", CultureInfo.CurrentCulture);
    }

    private static void ScenarioCell(TableDescriptor table, string bg, decimal assetValue, decimal percent)
    {
        table.Cell().Background(bg).Element(BodyCell).Column(c =>
        {
            c.Item().AlignRight().Text(Pct(percent));
            c.Item().AlignRight().Text(ScenarioAmount(assetValue, percent).ToString("C0", CultureInfo.CurrentCulture))
                .FontSize(8).FontColor(MutedColor);
        });
    }

    private static IContainer HeaderCell(IContainer c) =>
        c.BorderBottom(1).BorderColor(HeadColor).PaddingVertical(3).PaddingHorizontal(4);

    private static IContainer BodyCell(IContainer c) =>
        c.BorderBottom(1).BorderColor(LineColor).PaddingVertical(3).PaddingHorizontal(4);

    private static IContainer TotalCell(IContainer c) =>
        c.BorderTop(1).BorderColor(HeadColor).PaddingVertical(3).PaddingHorizontal(4);
}
