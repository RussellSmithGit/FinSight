using System.Globalization;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FinSight.Web.Services;

public sealed class MicrosoftStockPricesPdfService
{
    private const string HeadColor = "#3E4967";
    private const string LineColor = "#D0D0D0";
    private const string ZebraColor = "#F3F4F6";

    public byte[] Generate(MicrosoftStockPricesPdfModel model)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter.Landscape());
                page.Margin(30);
                page.DefaultTextStyle(t => t.FontSize(10).FontColor("#222222"));
                page.Header().Element(c => ComposeHeader(c, model));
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

    private static void ComposeHeader(IContainer container, MicrosoftStockPricesPdfModel model)
    {
        container.Column(col =>
        {
            col.Item().Text("FinSight — Microsoft Stock Prices").FontSize(18).Bold().FontColor(HeadColor);
            col.Item().Text("MSFT yearly snapshots with annual rate of return").FontSize(10).FontColor("#666666");
            if (model.AnnualizedReturnPct is { } annualized)
            {
                col.Item().Text($"Annualized RoR: {annualized:0.##}%").FontSize(10).FontColor("#666666");
            }
            col.Item().Text($"Generated {model.GeneratedAtUtc:yyyy-MM-dd HH:mm}").FontSize(8).FontColor("#999999");
            col.Item().PaddingTop(6).LineHorizontal(1).LineColor(LineColor);
        });
    }

    private static void ComposeContent(IContainer container, MicrosoftStockPricesPdfModel model)
    {
        var rows = model.Rows.OrderBy(r => r.Year).ToList();
        container.Column(col =>
        {
            col.Spacing(10);
            if (rows.Any(r => r.Price is not null))
            {
                col.Item().Text("MSFT Price and Annual Return").FontSize(12).Bold().FontColor(HeadColor);
                col.Item().Row(legend =>
                {
                    legend.Spacing(14);
                    legend.AutoItem().Text(t => { t.Span("■ ").FontColor("#3E4967"); t.Span("Price").FontColor("#606980"); });
                    legend.AutoItem().Text(t => { t.Span("■ ").FontColor("#C88A2E"); t.Span("RoR %").FontColor("#606980"); });
                });
                col.Item().Height(330).Svg(BuildChartSvg(rows));
                col.Item().PageBreak();
            }

            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(1.1f);
                    c.RelativeColumn(1.6f);
                    c.RelativeColumn(1.6f);
                    c.RelativeColumn(1.2f);
                });

                table.Header(h =>
                {
                    h.Cell().Element(HeaderCell).Text("Year").Bold();
                    h.Cell().Element(HeaderCell).Text("As of date").Bold();
                    h.Cell().Element(HeaderCell).AlignRight().Text("MSFT price").Bold();
                    h.Cell().Element(HeaderCell).AlignRight().Text("RoR %").Bold();
                });

                var zebra = false;
                foreach (var r in rows)
                {
                    var bg = zebra ? ZebraColor : "#FFFFFF";
                    table.Cell().Background(bg).Element(BodyCell).Text(r.Year.ToString(CultureInfo.CurrentCulture));
                    table.Cell().Background(bg).Element(BodyCell).Text(r.AsOfDate.ToString("yyyy-MM-dd", CultureInfo.CurrentCulture));
                    table.Cell().Background(bg).Element(BodyCell).AlignRight()
                        .Text(r.Price is { } p ? p.ToString("C2") : "—")
                        .FontColor(r.Price is < 0m ? "#B3261E" : "#222222");
                    table.Cell().Background(bg).Element(BodyCell).AlignRight()
                        .Text(r.AnnualReturnPct is { } v ? $"{v:0.##}%" : "—")
                        .FontColor(r.AnnualReturnPct is < 0m ? "#B3261E" : "#222222");
                    zebra = !zebra;
                }
            });
        });
    }

    private static string BuildChartSvg(IReadOnlyList<MicrosoftStockPricePdfRow> rows)
    {
        const float width = 700f;
        const float height = 330f;
        const float left = 60f;
        const float right = 610f;
        const float top = 16f;
        const float bottom = 260f;

        var ordered = rows.OrderBy(r => r.Year).ToList();
        var priced = ordered.Where(r => r.Price is not null).ToList();
        if (priced.Count == 0)
            return "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 700 330'></svg>";

        var pMin = priced.Min(r => r.Price!.Value);
        var pMax = priced.Max(r => r.Price!.Value);
        if (pMin == pMax) pMax = pMin + 1m;
        var pRange = pMax - pMin;

        var rorVals = ordered.Where(r => r.AnnualReturnPct is not null).Select(r => r.AnnualReturnPct!.Value).ToList();
        decimal rMin = -1m, rMax = 1m;
        if (rorVals.Count > 0)
        {
            rMin = Math.Min(0m, rorVals.Min());
            rMax = Math.Max(0m, rorVals.Max());
            if (rMin == rMax) rMax = rMin + 1m;
        }
        var rRange = rMax - rMin;

        var xStep = ordered.Count == 1 ? 0f : (right - left) / (ordered.Count - 1);
        float mapPrice(decimal v) => top + (float)((pMax - v) / pRange) * (bottom - top);
        float mapRor(decimal v) => top + (float)((rMax - v) / rRange) * (bottom - top);

        var pricePts = new List<(float X, float Y)>();
        var rorPts = new List<(float X, float Y)>();
        for (var i = 0; i < ordered.Count; i++)
        {
            var x = left + i * xStep;
            if (ordered[i].Price is { } p)
                pricePts.Add((x, mapPrice(p)));
            if (ordered[i].AnnualReturnPct is { } r)
                rorPts.Add((x, mapRor(r)));
        }

        var sb = new StringBuilder();
        sb.Append($"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 {width} {height}'>");
        sb.Append("<rect x='0' y='0' width='100%' height='100%' fill='white'/>");
        for (var i = 0; i <= 4; i++)
        {
            var ratio = i / 4m;
            var y = top + (bottom - top) * (float)ratio;
            var pv = pMax - pRange * ratio;
            var rv = rMax - rRange * ratio;
            sb.Append($"<line x1='{F(left)}' y1='{F(y)}' x2='{F(right)}' y2='{F(y)}' stroke='#E3E7EE' stroke-width='1' />");
            sb.Append($"<text x='5' y='{F(y + 4)}' font-size='9' fill='#606980'>{Escape(MoneyShort(pv))}</text>");
            sb.Append($"<text x='695' y='{F(y + 4)}' text-anchor='end' font-size='9' fill='#C88A2E'>{Escape($"{rv:0.##}%")}</text>");
        }

        if (pricePts.Count > 1)
        {
            sb.Append("<polyline fill='none' stroke='#3E4967' stroke-width='2.2' points='");
            sb.Append(string.Join(" ", pricePts.Select(p => $"{F(p.X)},{F(p.Y)}")));
            sb.Append("' />");
        }
        foreach (var p in pricePts)
            sb.Append($"<circle cx='{F(p.X)}' cy='{F(p.Y)}' r='2.8' fill='#3E4967' />");

        if (rorPts.Count > 1)
        {
            sb.Append("<polyline fill='none' stroke='#C88A2E' stroke-width='2' points='");
            sb.Append(string.Join(" ", rorPts.Select(p => $"{F(p.X)},{F(p.Y)}")));
            sb.Append("' />");
        }
        foreach (var p in rorPts)
            sb.Append($"<circle cx='{F(p.X)}' cy='{F(p.Y)}' r='2.5' fill='#C88A2E' />");

        for (var i = 0; i < ordered.Count; i++)
        {
            var x = left + i * xStep;
            sb.Append($"<text x='{F(x)}' y='316' text-anchor='middle' font-size='9' fill='#606980'>{ordered[i].Year}</text>");
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    private static IContainer HeaderCell(IContainer c) => c.BorderBottom(1).BorderColor(LineColor).PaddingVertical(3).PaddingHorizontal(4);
    private static IContainer BodyCell(IContainer c) => c.BorderBottom(1).BorderColor("#E4E4E4").PaddingVertical(2).PaddingHorizontal(4);
    private static string Escape(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    private static string MoneyShort(decimal value)
    {
        var abs = Math.Abs(value);
        if (abs >= 1_000_000m) return $"{value / 1_000_000m:0.##}M";
        if (abs >= 1_000m) return $"{value / 1_000m:0.#}k";
        return value.ToString("0.##");
    }
    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}
