using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FinSight.Web.Services;

/// <summary>
/// Renders the Spousal Support what-if report to a real PDF document (server-side, via QuestPDF)
/// so the browser can download or open it directly without the print-to-PDF dialog.
/// </summary>
public sealed class SpousalSupportPdfService
{
    private const string HeadColor = "#3E4967";
    private const string ZebraColor = "#F3F4F6";
    private const string LineColor = "#D0D0D0";

    public byte[] Generate(SpousalSupportPdfModel model)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter);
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

    private static void ComposeHeader(IContainer container, SpousalSupportPdfModel model)
    {
        container.Column(col =>
        {
            col.Item().Text("FinSight — Spousal Support What-If").FontSize(18).Bold().FontColor(HeadColor);
            col.Item().Text(
                    $"{Money(model.MonthlyPayment)}/month × 12 × {model.Years} years " +
                    $"({Money(model.AnnualAmount)}/year) · Total scheduled: {Money(model.TotalNominal)}")
                .FontSize(9).FontColor("#666666");
            col.Item().Text($"Generated {DateTime.Now:yyyy-MM-dd HH:mm}").FontSize(8).FontColor("#999999");
            col.Item().PaddingTop(6).LineHorizontal(1).LineColor(LineColor);
        });
    }

    private static void ComposeContent(IContainer container, SpousalSupportPdfModel model)
    {
        container.Column(col =>
        {
            col.Spacing(16);

            // ---- Total obligation ----
            col.Item().Column(total =>
            {
                total.Item().Text("Total obligation (as scheduled)").FontSize(13).Bold().FontColor(HeadColor);
                total.Item().Text(Money(model.TotalNominal)).FontSize(20).Bold();
                total.Item().Text($"{Money(model.MonthlyPayment)}/month × 12 × {model.Years} years, paid over time (not discounted)")
                    .FontSize(9).FontColor("#666666");
            });

            // ---- Scenario 1: full lump-sum buyout ----
            col.Item().Column(sec =>
            {
                sec.Spacing(6);
                sec.Item().Text("Scenario 1 — Full lump-sum buyout").FontSize(13).Bold().FontColor(HeadColor);
                sec.Item().Text(
                        $"A lump sum given now that, invested at each rate, would yield the same as paying " +
                        $"{Money(model.MonthlyPayment)}/month × 12 × {model.Years} years ({Money(model.TotalNominal)} total).")
                    .FontSize(9).FontColor("#666666");

                sec.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(2);
                        c.RelativeColumn(1.4f);
                        c.RelativeColumn(2);
                        c.RelativeColumn(2);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(HeaderBorder).Text("Rate scenario").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Rate").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Lump sum today").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Savings vs. total").Bold();
                    });

                    var zebra = false;
                    foreach (var r in model.FullRows)
                    {
                        var bg = zebra ? ZebraColor : "#FFFFFF";
                        table.Cell().Background(bg).Element(BodyBorder).Text(r.Label);
                        table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text(Pct(r.RatePct));
                        table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text(Money(r.Lump)).Bold();
                        table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text(Money(r.Savings)).FontColor("#2E7D32");
                        zebra = !zebra;
                    }
                });
            });

            // ---- Scenario 2: partial lump + remainder monthly ----
            col.Item().Column(sec =>
            {
                sec.Spacing(6);
                sec.Item().Text($"Scenario 2 — {Whole(model.PartialShare)} lump now + remainder paid monthly")
                    .FontSize(13).Bold().FontColor(HeadColor);
                sec.Item().Text(
                        $"Pay {Whole(model.PartialShare)} of the obligation as a lump sum today and keep paying the " +
                        $"remaining {Whole(1 - model.PartialShare)} of the amount for {model.Years} years.")
                    .FontSize(9).FontColor("#666666");

                sec.Item().PaddingVertical(2).Background(ZebraColor).Padding(6).Text(t =>
                {
                    t.Span("New monthly amount: ");
                    t.Span(Money(model.RemainingMonthly)).Bold();
                    t.Span("   ·   Annual amount: ");
                    t.Span(Money(model.RemainingMonthly * 12m)).Bold();
                });

                sec.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(2);
                        c.RelativeColumn(1.4f);
                        c.RelativeColumn(2);
                        c.RelativeColumn(2);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(HeaderBorder).Text("Rate scenario").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Rate").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Lump sum today").Bold();
                        header.Cell().Element(HeaderBorder).AlignRight().Text("Total you'd pay").Bold();
                    });

                    var zebra = false;
                    foreach (var r in model.PartialRows)
                    {
                        var bg = zebra ? ZebraColor : "#FFFFFF";
                        table.Cell().Background(bg).Element(BodyBorder).Text(r.Label);
                        table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text(Pct(r.RatePct));
                        table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text(Money(r.Lump)).Bold();
                        table.Cell().Background(bg).Element(BodyBorder).AlignRight().Text(Money(r.TotalPaid));
                        zebra = !zebra;
                    }
                });
            });
        });
    }

    private static string Money(decimal value) => value.ToString("C2", CultureInfo.CurrentCulture);
    private static string Pct(decimal ratePct) => (ratePct / 100m).ToString("P2", CultureInfo.CurrentCulture);
    private static string Whole(decimal fraction) => fraction.ToString("P0", CultureInfo.CurrentCulture);

    private static IContainer HeaderBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor(HeadColor).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer BodyBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor("#ECECEC").PaddingVertical(3).PaddingHorizontal(4);
}
