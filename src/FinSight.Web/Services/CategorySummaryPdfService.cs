using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FinSight.Web.Services;

/// <summary>
/// Renders the Category Summary report to a real PDF (server-side, via QuestPDF) so the
/// browser can download or open it directly without the print-to-PDF dialog. Lists every
/// category with its total transaction count and the sum of its transaction amounts.
/// </summary>
public sealed class CategorySummaryPdfService
{
    private const string HeadColor = "#3E4967";
    private const string ZebraColor = "#F3F4F6";
    private const string LineColor = "#D0D0D0";

    public byte[] Generate(CategorySummaryPdfModel model)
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

    private static void ComposeHeader(IContainer container, CategorySummaryPdfModel model)
    {
        container.Column(col =>
        {
            col.Item().Text("FinSight — Category Summary").FontSize(18).Bold().FontColor(HeadColor);
            col.Item().Text($"{model.Categories.Count} categories · {model.OwnerName}")
                .FontSize(9).FontColor("#666666");
            col.Item().Text($"Generated {DateTime.Now:yyyy-MM-dd HH:mm}").FontSize(8).FontColor("#999999");
            col.Item().PaddingTop(6).LineHorizontal(1).LineColor(LineColor);
        });
    }

    private static void ComposeContent(IContainer container, CategorySummaryPdfModel model)
    {
        if (model.Categories.Count == 0)
        {
            container.Text("No categories to report.").Italic().FontColor("#888888");
            return;
        }

        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(4);   // Category
                c.RelativeColumn(2);   // Type
                c.RelativeColumn(1.5f); // Txns
                c.RelativeColumn(2);   // Total
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderBorder).Text("Category").Bold();
                header.Cell().Element(HeaderBorder).Text("Type").Bold();
                header.Cell().Element(HeaderBorder).AlignRight().Text("Total Transactions").Bold();
                header.Cell().Element(HeaderBorder).AlignRight().Text("Total Amount").Bold();
            });

            var zebra = false;
            foreach (var r in model.Categories)
            {
                var bg = zebra ? ZebraColor : "#FFFFFF";
                table.Cell().Background(bg).Element(BodyBorder).Text(r.Category);
                table.Cell().Background(bg).Element(BodyBorder).Text(r.Type ?? "—");
                table.Cell().Background(bg).Element(BodyBorder).AlignRight()
                    .Text(r.TxnCount.ToString(CultureInfo.CurrentCulture));
                table.Cell().Background(bg).Element(BodyBorder).AlignRight()
                    .Text(r.Total.ToString("C2", CultureInfo.CurrentCulture));
                zebra = !zebra;
            }

            table.Cell().Element(TotalBorder).Text("Total").Bold();
            table.Cell().Element(TotalBorder).Text("");
            table.Cell().Element(TotalBorder).AlignRight()
                .Text(model.Categories.Sum(r => r.TxnCount).ToString(CultureInfo.CurrentCulture)).Bold();
            table.Cell().Element(TotalBorder).AlignRight()
                .Text(model.Categories.Sum(r => r.Total).ToString("C2", CultureInfo.CurrentCulture)).Bold();
        });
    }

    private static IContainer HeaderBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor(HeadColor).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer BodyBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor("#ECECEC").PaddingVertical(3).PaddingHorizontal(4);

    private static IContainer TotalBorder(IContainer c) =>
        c.BorderTop(1).BorderColor(LineColor).PaddingVertical(3).PaddingHorizontal(4);
}
