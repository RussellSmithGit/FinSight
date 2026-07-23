using System.Globalization;
using FinSight.Core.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FinSight.Web.Services;

/// <summary>
/// Renders the grouped Category Summary report to a real PDF (server-side, via QuestPDF).
/// </summary>
public sealed class CategorySummaryPdfService
{
    private const string HeadColor = "#3E4967";
    private const string ZebraColor = "#F3F4F6";
    private const string LineColor = "#D0D0D0";
    private const int SectionColumnCount = 5;

    public byte[] Generate(CategorySummaryPdfModel model)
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

    private static void ComposeHeader(IContainer container, CategorySummaryPdfModel model)
    {
        var rowCount = model.Sections.Sum(s => s.Rows.Count);
        var context = string.IsNullOrWhiteSpace(model.ReportContext)
            ? $"{rowCount} categories · {model.OwnerName} · Expense year {model.ExpenseYear}"
            : model.ReportContext!;
        container.Column(col =>
        {
            col.Item().Text(model.ReportTitle).FontSize(18).Bold().FontColor(HeadColor);
            col.Item().Text(context)
                .FontSize(9).FontColor("#666666");
            col.Item().Text($"Generated {DateTime.Now:yyyy-MM-dd HH:mm}").FontSize(8).FontColor("#999999");
            col.Item().PaddingTop(6).LineHorizontal(1).LineColor(LineColor);
        });
    }

    private static void ComposeContent(IContainer container, CategorySummaryPdfModel model)
    {
        if (model.Sections.All(s => s.Rows.Count == 0))
        {
            container.Text("No categories to report.").Italic().FontColor("#888888");
            return;
        }

        container.Column(col =>
        {
            foreach (var section in model.Sections)
            {
                col.Item().PaddingTop(4).Text(section.Title).FontSize(13).SemiBold().FontColor(HeadColor);
                if (!string.IsNullOrWhiteSpace(section.Subtitle))
                {
                    col.Item().Text(section.Subtitle).FontSize(9).FontColor("#666666");
                }
                col.Item().PaddingTop(2).Element(c => ComposeSectionTable(c, section, model));
            }
        });
    }

    private static void ComposeSectionTable(IContainer container, CategorySummaryPdfSection section, CategorySummaryPdfModel model)
    {
        if (section.Rows.Count == 0)
        {
            container.PaddingVertical(4).Text("No rows in this section.").Italic().FontColor("#888888");
            return;
        }

        var ordered = section.Rows
            .OrderBy(r => PrioritySortOrder(r.Priority))
            .ThenBy(r => r.Category, StringComparer.OrdinalIgnoreCase)
            .ToList();

        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(4);    // Category
                c.RelativeColumn(1.4f); // Txns
                c.RelativeColumn(2);    // Total
                c.RelativeColumn(2);    // Person 1
                c.RelativeColumn(2);    // Person 2
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderBorder).Text("Category").Bold();
                header.Cell().Element(HeaderBorder).AlignRight().Text("# of Txns").Bold();
                header.Cell().Element(HeaderBorder).AlignRight().Text("Total $").Bold();
                header.Cell().Element(HeaderBorder).AlignRight().Text(model.Person1Label).Bold();
                header.Cell().Element(HeaderBorder).AlignRight().Text(model.Person2Label).Bold();
            });

            var zebra = false;
            foreach (var priorityGroup in ordered.GroupBy(r => r.Priority).OrderBy(g => PrioritySortOrder(g.Key)))
            {
                table.Cell().ColumnSpan(SectionColumnCount).Element(PriorityBorder)
                    .Text($"Priority: {PriorityLabel(priorityGroup.Key)}").SemiBold();

                foreach (var row in priorityGroup)
                {
                    var bg = zebra ? ZebraColor : "#FFFFFF";
                    table.Cell().Background(bg).Element(BodyBorder).Text(row.Category);
                    table.Cell().Background(bg).Element(BodyBorder).AlignRight()
                        .Text(row.TxnCount.ToString(CultureInfo.CurrentCulture));
                    table.Cell().Background(bg).Element(BodyBorder).AlignRight()
                        .Text(row.Total.ToString("C2", CultureInfo.CurrentCulture));
                    table.Cell().Background(bg).Element(BodyBorder).AlignRight()
                        .Text(row.Person1Total.ToString("C2", CultureInfo.CurrentCulture));
                    table.Cell().Background(bg).Element(BodyBorder).AlignRight()
                        .Text(row.Person2Total.ToString("C2", CultureInfo.CurrentCulture));
                    zebra = !zebra;
                }

                table.Cell().Element(SubtotalBorder)
                    .Text($"{PriorityLabel(priorityGroup.Key)} total".ToUpperInvariant())
                    .SemiBold().FontColor(HeadColor);
                table.Cell().Element(SubtotalBorder).AlignRight()
                    .Text(priorityGroup.Sum(r => r.TxnCount).ToString(CultureInfo.CurrentCulture))
                    .SemiBold().FontColor(HeadColor);
                table.Cell().Element(SubtotalBorder).AlignRight()
                    .Text(priorityGroup.Sum(r => r.Total).ToString("C2", CultureInfo.CurrentCulture))
                    .SemiBold().FontColor(HeadColor);
                table.Cell().Element(SubtotalBorder).AlignRight()
                    .Text(priorityGroup.Sum(r => r.Person1Total).ToString("C2", CultureInfo.CurrentCulture))
                    .SemiBold().FontColor(HeadColor);
                table.Cell().Element(SubtotalBorder).AlignRight()
                    .Text(priorityGroup.Sum(r => r.Person2Total).ToString("C2", CultureInfo.CurrentCulture))
                    .SemiBold().FontColor(HeadColor);
            }

            table.Cell().Element(TotalBorder).Text($"{section.Title} total").Bold();
            table.Cell().Element(TotalBorder).AlignRight()
                .Text(section.Rows.Sum(r => r.TxnCount).ToString(CultureInfo.CurrentCulture)).Bold();
            table.Cell().Element(TotalBorder).AlignRight()
                .Text(section.Rows.Sum(r => r.Total).ToString("C2", CultureInfo.CurrentCulture)).Bold();
            table.Cell().Element(TotalBorder).AlignRight()
                .Text(section.Rows.Sum(r => r.Person1Total).ToString("C2", CultureInfo.CurrentCulture)).Bold();
            table.Cell().Element(TotalBorder).AlignRight()
                .Text(section.Rows.Sum(r => r.Person2Total).ToString("C2", CultureInfo.CurrentCulture)).Bold();
        });
    }

    private static IContainer HeaderBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor(HeadColor).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer BodyBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor("#ECECEC").PaddingVertical(3).PaddingHorizontal(4);

    private static IContainer PriorityBorder(IContainer c) =>
        c.BorderBottom(1).BorderColor("#E2E5EC").Background("#EEF2F8").PaddingVertical(3).PaddingHorizontal(4);

    private static IContainer SubtotalBorder(IContainer c) =>
        c.BorderTop(1).BorderBottom(1).BorderColor("#C5D1E1").Background("#EAF1FB").PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer TotalBorder(IContainer c) =>
        c.BorderTop(1).BorderColor(LineColor).PaddingVertical(3).PaddingHorizontal(4);

    private static int PrioritySortOrder(CategoryPriority? priority) => priority switch
    {
        CategoryPriority.Required => 1,
        CategoryPriority.NeedToHave => 2,
        CategoryPriority.NiceToHave => 3,
        CategoryPriority.WantToHave => 4,
        CategoryPriority.Luxury => 5,
        _ => 6
    };

    private static string PriorityLabel(CategoryPriority? priority) => priority switch
    {
        CategoryPriority.Required => "Required",
        CategoryPriority.NeedToHave => "Need to have",
        CategoryPriority.NiceToHave => "Nice to have",
        CategoryPriority.WantToHave => "Want to have",
        CategoryPriority.Luxury => "Luxury",
        _ => "Unassigned"
    };
}
