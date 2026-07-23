using System.Globalization;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FinSight.Web.Services;

public sealed class AssetGrowthPdfService
{
    private const string HeadColor = "#3E4967";
    private const string LineColor = "#D0D0D0";
    private const string ZebraColor = "#F3F4F6";

    public byte[] Generate(AssetGrowthPdfModel model)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter.Landscape());
                page.Margin(30);
                page.DefaultTextStyle(t => t.FontSize(10).FontColor("#222222"));

                page.Header().Element(h => ComposeHeader(h, model));
                page.Content().PaddingVertical(8).Element(c => ComposeContent(c, model));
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

    private static void ComposeHeader(IContainer container, AssetGrowthPdfModel model)
    {
        container.Column(col =>
        {
            col.Item().Text("FinSight — Asset Growth").FontSize(18).Bold().FontColor(HeadColor);
            col.Item().Text($"Asset: {model.AssetName}").FontSize(10).FontColor("#666666");
            if (model.AnnualizedReturnPct is { } annualized)
            {
                col.Item().Text($"Annualized return: {Pct(annualized)}").FontSize(10).FontColor(annualized < 0m ? "#B3261E" : "#666666");
            }
            col.Item().Text($"Generated {model.GeneratedAtUtc:yyyy-MM-dd HH:mm}").FontSize(8).FontColor("#999999");
            col.Item().PaddingTop(6).LineHorizontal(1).LineColor(LineColor);
        });
    }

    private static void ComposeContent(IContainer container, AssetGrowthPdfModel model)
    {
        container.Column(col =>
        {
            col.Spacing(12);
            if (model.Rows.Count > 1)
            {
                col.Item().Text("401k Activity (Contributions, Change in value, Ending Balance)").FontSize(12).Bold().FontColor(HeadColor);
                col.Item().Row(legend =>
                {
                    legend.Spacing(12);
                    legend.AutoItem().Element(c => LegendItem(c, "#3E4967", "My contribution"));
                    legend.AutoItem().Element(c => LegendItem(c, "#8EAD60", "Employer contribution"));
                    legend.AutoItem().Element(c => LegendItem(c, "#C88A2E", "Change in value"));
                    legend.AutoItem().Element(c => LegendItem(c, "#7B4FA1", "Ending balance"));
                });
                col.Item().Height(317).Svg(BuildGrowthChartSvg(model.Rows));
                col.Item().PageBreak();
            }

            col.Item().Text("Yearly entries").FontSize(12).Bold().FontColor(HeadColor);
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(1.1f); // year
                    c.RelativeColumn(1.8f); // start
                    c.RelativeColumn(1.7f); // my
                    c.RelativeColumn(1.8f); // emp
                    c.RelativeColumn(1.7f); // change
                    c.RelativeColumn(1.8f); // ending
                    c.RelativeColumn(1.3f); // annual
                });

                table.Header(h =>
                {
                    h.Cell().Element(HeaderCell).AlignRight().Text("Year").Bold();
                    h.Cell().Element(HeaderCell).AlignRight().Text("Starting value").Bold();
                    h.Cell().Element(HeaderCell).AlignRight().Text("My contribution").Bold();
                    h.Cell().Element(HeaderCell).AlignRight().Text("Employer contribution").Bold();
                    h.Cell().Element(HeaderCell).AlignRight().Text("Change in value").Bold();
                    h.Cell().Element(HeaderCell).AlignRight().Text("Ending balance").Bold();
                    h.Cell().Element(HeaderCell).AlignRight().Text("Annual return").Bold();
                });

                var zebra = false;
                foreach (var row in model.Rows.OrderBy(r => r.Year))
                {
                    var bg = zebra ? ZebraColor : "#FFFFFF";
                    table.Cell().Background(bg).Element(BodyCell).AlignRight().Text(row.Year.ToString(CultureInfo.CurrentCulture));
                    table.Cell().Background(bg).Element(BodyCell).AlignRight().Text(Money(row.StartingBalance)).FontColor(ValueColor(row.StartingBalance));
                    table.Cell().Background(bg).Element(BodyCell).AlignRight().Text(Money(row.MyContribution)).FontColor(ValueColor(row.MyContribution));
                    table.Cell().Background(bg).Element(BodyCell).AlignRight().Text(Money(row.EmployerContribution)).FontColor(ValueColor(row.EmployerContribution));
                    table.Cell().Background(bg).Element(BodyCell).AlignRight().Text(Money(row.ChangeInValue)).FontColor(ValueColor(row.ChangeInValue));
                    table.Cell().Background(bg).Element(BodyCell).AlignRight().Text(Money(row.EndingBalance)).SemiBold().FontColor(ValueColor(row.EndingBalance));
                    table.Cell().Background(bg).Element(BodyCell).AlignRight().Text(row.AnnualReturnPct is { } p ? $"{p:0.##}%" : "—")
                        .FontColor(row.AnnualReturnPct is < 0m ? "#B3261E" : "#222222");
                    zebra = !zebra;
                }
            });
        });
    }

    private static string BuildGrowthChartSvg(IReadOnlyList<AssetGrowthPdfYearRow> rows)
    {
        if (rows.Count == 0)
        {
            return "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 700 317'></svg>";
        }

        const float width = 700f;
        const float height = 317f;
        const float left = 52f;
        const float right = 640f;
        const float top = 12f;
        const float bottom = 264f;

        var ordered = rows.OrderBy(r => r.Year).ToList();
        var pMax = ordered.Max(x => Math.Max(x.MyContribution + x.EmployerContribution, x.ChangeInValue));
        var pMin = ordered.Min(x => Math.Min(0m, x.ChangeInValue));
        var pRange = pMax - pMin;
        if (pRange <= 0m) pRange = 1m;
        float mapPrimaryY(decimal value) => top + (float)((pMax - value) / pRange) * (bottom - top);
        var zeroY = mapPrimaryY(0m);

        var eMax = ordered.Max(x => x.EndingBalance);
        var eMin = ordered.Min(x => x.EndingBalance);
        var eRange = eMax - eMin;
        if (eRange <= 0m) eRange = 1m;
        float mapEndingY(decimal value) => top + (float)((eMax - value) / eRange) * (bottom - top);

        var chartHeight = bottom - top;
        var chartWidth = right - left;
        var slot = ordered.Count == 0 ? 0f : chartWidth / ordered.Count;
        var barWidth = Math.Clamp(slot * 0.25f, 8f, 20f);
        var gap = Math.Max(4f, slot * 0.12f);

        var bars = new List<(int Year, float Center, float StackX, float ChangeX, float BarWidth, float MyY, float MyH, float EmployerY, float EmployerH, float ChangeY, float ChangeH, float EndY)>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            var center = left + slot * i + (slot / 2f);
            var my = Math.Max(ordered[i].MyContribution, 0m);
            var employer = Math.Max(ordered[i].EmployerContribution, 0m);
            var change = ordered[i].ChangeInValue;

            var stackTotal = my + employer;
            var employerTopValue = employer;
            var stackTopValue = employer + my;

            var employerY = mapPrimaryY(employerTopValue);
            var employerBottomY = zeroY;
            var employerHeight = Math.Abs(employerBottomY - employerY);
            employerY = Math.Min(employerY, employerBottomY);

            var myY = mapPrimaryY(stackTopValue);
            var myBottomY = mapPrimaryY(employerTopValue);
            var myHeight = Math.Abs(myBottomY - myY);
            myY = Math.Min(myY, myBottomY);

            var stackX = center - barWidth - (gap / 2f);
            var changeX = center + (gap / 2f);
            var changeTopY = mapPrimaryY(Math.Max(change, 0m));
            var changeBottomY = mapPrimaryY(Math.Min(change, 0m));
            var changeY = Math.Min(changeTopY, changeBottomY);
            var changeHeight = Math.Abs(changeBottomY - changeTopY);

            bars.Add((ordered[i].Year, center, stackX, changeX, barWidth, myY, myHeight, employerY, employerHeight, changeY, changeHeight, mapEndingY(ordered[i].EndingBalance)));
        }

        var sb = new StringBuilder();
        sb.Append($"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 {width} {height}'>");
        sb.Append("<rect x='0' y='0' width='100%' height='100%' fill='white'/>");

        for (var i = 0; i <= 4; i++)
        {
            var ratio = i / 4m;
            var y = top + chartHeight * (float)ratio;
            var primaryVal = pMax - pRange * ratio;
            var endingVal = eMax - eRange * ratio;
            sb.Append($"<line x1='{F(left)}' y1='{F(y)}' x2='{F(right)}' y2='{F(y)}' stroke='#E3E7EE' stroke-width='1' />");
            sb.Append($"<text x='4' y='{F(y + 4)}' font-size='9' fill='{(primaryVal < 0m ? "#B3261E" : "#606980")}'>{Escape(MoneyShort(primaryVal))}</text>");
            sb.Append($"<text x='696' y='{F(y + 4)}' text-anchor='end' font-size='9' fill='#7B4FA1'>{Escape(MoneyShort(endingVal))}</text>");
        }

        if (pMin <= 0m && pMax >= 0m)
        {
            sb.Append($"<line x1='{F(left)}' y1='{F(zeroY)}' x2='{F(right)}' y2='{F(zeroY)}' stroke='#9AA5BA' stroke-width='1' />");
        }

        foreach (var b in bars)
        {
            if (b.MyH > 0f)
                sb.Append($"<rect x='{F(b.StackX)}' y='{F(b.MyY)}' width='{F(b.BarWidth)}' height='{F(b.MyH)}' fill='#3E4967' />");
            if (b.EmployerH > 0f)
                sb.Append($"<rect x='{F(b.StackX)}' y='{F(b.EmployerY)}' width='{F(b.BarWidth)}' height='{F(b.EmployerH)}' fill='#8EAD60' />");
            if (b.ChangeH > 0f)
                sb.Append($"<rect x='{F(b.ChangeX)}' y='{F(b.ChangeY)}' width='{F(b.BarWidth)}' height='{F(b.ChangeH)}' fill='#C88A2E' />");
            sb.Append($"<text x='{F(b.Center)}' y='301' text-anchor='middle' font-size='9' fill='#606980'>{b.Year}</text>");
        }

        sb.Append("<polyline fill='none' stroke='#7B4FA1' stroke-width='2.2' points='");
        sb.Append(string.Join(" ", bars.Select(b => $"{F(b.Center)},{F(b.EndY)}")));
        sb.Append("' />");
        foreach (var b in bars)
            sb.Append($"<circle cx='{F(b.Center)}' cy='{F(b.EndY)}' r='2.8' fill='#7B4FA1' />");

        sb.Append("</svg>");
        return sb.ToString();
    }

    private static IContainer HeaderCell(IContainer c) =>
        c.BorderBottom(1).BorderColor(LineColor).PaddingVertical(3).PaddingHorizontal(4);

    private static IContainer BodyCell(IContainer c) =>
        c.BorderBottom(1).BorderColor("#E4E4E4").PaddingVertical(2).PaddingHorizontal(4);

    private static void LegendItem(IContainer container, string color, string label)
    {
        container.Text(t =>
        {
            t.Span("■ ").FontColor(color).FontSize(10);
            t.Span(label).FontColor("#606980").FontSize(9);
        });
    }

    private static string Escape(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static string Money(decimal value) => value.ToString("C2");
    private static string ValueColor(decimal value) => value < 0m ? "#B3261E" : "#222222";
    private static string MoneyShort(decimal value)
    {
        var abs = Math.Abs(value);
        if (abs >= 1_000_000m) return $"{value / 1_000_000m:0.##}M";
        if (abs >= 1_000m) return $"{value / 1_000m:0.#}k";
        return value.ToString("0");
    }
    private static string Pct(decimal pct) => (pct / 100m).ToString("P2");
    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}
