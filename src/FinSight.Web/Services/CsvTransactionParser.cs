using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
using FinSight.Core.Models;

namespace FinSight.Web.Services;

/// <summary>
/// Parses bank/credit-card CSV exports into transactions. Header names vary by
/// institution, so parsing is two-phase: read the raw rows + headers, then build
/// transactions from a user-confirmed column mapping.
/// </summary>
public sealed class CsvTransactionParser
{
    private static readonly string[] DateHeaderHints =
        { "date", "posted", "posting date", "transaction date", "trans date" };
    private static readonly string[] DescriptionHeaderHints =
        { "description", "payee", "memo", "name", "details" };
    private static readonly string[] AmountHeaderHints =
        { "amount", "transaction amount" };
    private static readonly string[] DebitHeaderHints =
        { "debit", "withdrawal", "withdrawals" };
    private static readonly string[] CreditHeaderHints =
        { "credit", "deposit", "deposits" };
    private static readonly string[] TypeHeaderHints =
        { "type", "transaction type", "trans type" };
    private static readonly string[] CategoryHeaderHints =
        { "category", "categories" };
    private static readonly string[] ParentCategoryHeaderHints =
        { "parent category", "parent", "category group", "group", "supercategory" };
    private static readonly string[] OwnerHeaderHints =
        { "owner", "for whom", "for who", "for", "who", "person", "assigned to" };
    private static readonly string[] FrequencyHeaderHints =
        { "frequency", "freq", "recurrence", "recurring", "schedule", "cadence" };

    public async Task<CsvData> ReadAsync(Stream stream, CancellationToken ct = default)
    {
        using var reader = new StreamReader(stream);
        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            MissingFieldFound = null,
            BadDataFound = null,
            TrimOptions = TrimOptions.Trim,
        };
        using var csv = new CsvReader(reader, config);

        await csv.ReadAsync();
        csv.ReadHeader();
        var headers = (csv.HeaderRecord ?? Array.Empty<string>())
            .Where(h => !string.IsNullOrWhiteSpace(h))
            .ToArray();

        var rows = new List<IReadOnlyDictionary<string, string>>();
        while (await csv.ReadAsync())
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var header in headers)
            {
                dict[header] = csv.GetField(header) ?? string.Empty;
            }
            rows.Add(dict);
        }

        return new CsvData { Headers = headers, Rows = rows };
    }

    /// <summary>Best-effort auto-detection of the column mapping from the headers.</summary>
    public CsvColumnMapping GuessMapping(IReadOnlyList<string> headers)
    {
        var mapping = new CsvColumnMapping
        {
            DateColumn = Match(headers, DateHeaderHints),
            DescriptionColumn = Match(headers, DescriptionHeaderHints),
            AmountColumn = Match(headers, AmountHeaderHints),
            DebitColumn = Match(headers, DebitHeaderHints),
            CreditColumn = Match(headers, CreditHeaderHints),
            TypeColumn = Match(headers, TypeHeaderHints),
            ParentCategoryColumn = Match(headers, ParentCategoryHeaderHints),
            CategoryColumn = Match(headers, CategoryHeaderHints),
            OwnerColumn = Match(headers, OwnerHeaderHints),
            FrequencyColumn = Match(headers, FrequencyHeaderHints),
        };

        // "Parent Category" also contains the word "category"; make sure a single column
        // is not auto-mapped to both Category and Parent Category at once.
        if (mapping.CategoryColumn is not null &&
            string.Equals(mapping.CategoryColumn, mapping.ParentCategoryColumn, StringComparison.OrdinalIgnoreCase))
        {
            mapping.CategoryColumn = null;
        }

        // Likewise, the Owner hint "for" can collide with a Type/other column; ensure Owner
        // is distinct from the Type column it might have matched.
        if (mapping.OwnerColumn is not null &&
            string.Equals(mapping.OwnerColumn, mapping.TypeColumn, StringComparison.OrdinalIgnoreCase))
        {
            mapping.OwnerColumn = null;
        }

        return mapping;
    }

    public CsvBuildResult Build(CsvData data, CsvColumnMapping mapping)
    {
        var result = new CsvBuildResult();

        if (string.IsNullOrWhiteSpace(mapping.DateColumn) ||
            string.IsNullOrWhiteSpace(mapping.DescriptionColumn))
        {
            result.Errors.Add("Date and Description columns must be mapped.");
            return result;
        }

        var hasAmount = !string.IsNullOrWhiteSpace(mapping.AmountColumn);
        var hasDebitCredit = !string.IsNullOrWhiteSpace(mapping.DebitColumn) ||
                             !string.IsNullOrWhiteSpace(mapping.CreditColumn);
        if (!hasAmount && !hasDebitCredit)
        {
            result.Errors.Add("Map either an Amount column, or Debit/Credit columns.");
            return result;
        }

        var rowNumber = 1;
        foreach (var row in data.Rows)
        {
            rowNumber++;

            if (!TryGetDate(row, mapping.DateColumn!, out var date))
            {
                result.Errors.Add($"Row {rowNumber}: could not parse date '{Get(row, mapping.DateColumn!)}'.");
                continue;
            }

            var description = Get(row, mapping.DescriptionColumn!);

            if (!TryGetAmount(row, mapping, out var amount))
            {
                result.Errors.Add($"Row {rowNumber}: could not parse amount.");
                continue;
            }

            // When a Type column is mapped, normalize the sign by type so the data is
            // consistent regardless of how the source file signed the amount:
            // a "payment" is positive, everything else is negative.
            var hasType = !string.IsNullOrWhiteSpace(mapping.TypeColumn);
            if (hasType)
            {
                var typeText = Get(row, mapping.TypeColumn!);
                amount = IsPaymentType(typeText, mapping.PaymentTypeValues)
                    ? Math.Abs(amount)
                    : -Math.Abs(amount);
            }

            if (mapping.NegateAmount)
            {
                amount = -amount;
            }

            var categoryName = string.IsNullOrWhiteSpace(mapping.CategoryColumn)
                ? null
                : Get(row, mapping.CategoryColumn!).Trim();

            var parentCategoryName = string.IsNullOrWhiteSpace(mapping.ParentCategoryColumn)
                ? null
                : Get(row, mapping.ParentCategoryColumn!).Trim();

            var purchaseKind = string.IsNullOrWhiteSpace(mapping.FrequencyColumn)
                ? PurchaseKind.None
                : ParseFrequency(Get(row, mapping.FrequencyColumn!));

            var (forKind, ownerText) = string.IsNullOrWhiteSpace(mapping.OwnerColumn)
                ? (TransactionForKind.None, null)
                : ParseOwner(Get(row, mapping.OwnerColumn!));

            result.Transactions.Add(new Transaction
            {
                PostedDate = date,
                Description = string.IsNullOrWhiteSpace(description) ? "(no description)" : description,
                Amount = amount,
                CategoryName = string.IsNullOrWhiteSpace(categoryName) ? null : categoryName,
                ParentCategoryName = string.IsNullOrWhiteSpace(parentCategoryName) ? null : parentCategoryName,
                PurchaseKind = purchaseKind,
                ForKind = forKind,
                // For a specific user the raw name is stashed here and resolved to a UserId
                // during import (ResolveOwnersAsync); cleared for the non-user kinds.
                ForUserName = forKind == TransactionForKind.User ? ownerText : null,
            });
        }

        return result;
    }

    /// <summary>Maps a free-text frequency value to a <see cref="PurchaseKind"/>; defaults to None
    /// (unset) so the category's default purchase kind can be inherited at import.</summary>
    private static PurchaseKind ParseFrequency(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return PurchaseKind.None;
        var t = text.Trim().ToLowerInvariant();

        if (t.Contains("one") || t.Contains("once") || t.Contains("single")) return PurchaseKind.OneTime;
        if (t.Contains("year") || t.Contains("annual") || t.Contains("yearly")) return PurchaseKind.Annual;
        if (t.Contains("quarter")) return PurchaseKind.Quarterly;
        if (t.Contains("month")) return PurchaseKind.Monthly;
        if (t.Contains("spor") || t.Contains("irregular") || t.Contains("random")) return PurchaseKind.Sporadic;
        if (t.Contains("regular") || t.Contains("recurring")) return PurchaseKind.Regular;
        return PurchaseKind.None;
    }

    /// <summary>
    /// Maps a free-text owner value to a <see cref="TransactionForKind"/>. Recognized keywords map to
    /// None/All/Both/50-50; any other non-empty value is treated as a specific user name (returned so the
    /// import step can fuzzy-match it to an app user). The returned text is null unless the kind is User.
    /// </summary>
    private static (TransactionForKind Kind, string? Text) ParseOwner(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return (TransactionForKind.None, null);
        var raw = text.Trim();
        var t = raw.ToLowerInvariant();

        if (t is "none" or "n/a" or "na" or "-") return (TransactionForKind.None, null);
        if (t is "all" or "everyone" or "everybody") return (TransactionForKind.All, null);
        if (t is "both") return (TransactionForKind.Both, null);
        if (t is "50/50" or "5050" or "50-50" or "50 50" or "split" or "half") return (TransactionForKind.Split5050, null);

        return (TransactionForKind.User, raw);
    }

    private static bool IsPaymentType(string? typeText, string? paymentValues)
    {
        if (string.IsNullOrWhiteSpace(typeText)) return false;

        var keywords = (paymentValues ?? string.Empty)
            .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (keywords.Length == 0) keywords = new[] { "Payment" };

        foreach (var keyword in keywords)
        {
            if (typeText.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static bool TryGetAmount(IReadOnlyDictionary<string, string> row, CsvColumnMapping mapping, out decimal amount)
    {
        if (!string.IsNullOrWhiteSpace(mapping.AmountColumn))
        {
            return TryParseMoney(Get(row, mapping.AmountColumn!), out amount);
        }

        amount = 0m;
        var debitText = mapping.DebitColumn is null ? "" : Get(row, mapping.DebitColumn);
        var creditText = mapping.CreditColumn is null ? "" : Get(row, mapping.CreditColumn);

        if (!string.IsNullOrWhiteSpace(debitText) && TryParseMoney(debitText, out var debit))
        {
            amount = -Math.Abs(debit);
            return true;
        }
        if (!string.IsNullOrWhiteSpace(creditText) && TryParseMoney(creditText, out var credit))
        {
            amount = Math.Abs(credit);
            return true;
        }
        return false;
    }

    private static bool TryParseMoney(string? text, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var negative = false;
        text = text.Trim();
        // Accounting-style negatives: (123.45)
        if (text.StartsWith('(') && text.EndsWith(')'))
        {
            negative = true;
            text = text[1..^1];
        }
        text = text.Replace("$", "").Replace(",", "").Replace(" ", "").Trim();

        if (!decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value))
        {
            return false;
        }
        if (negative) value = -value;
        return true;
    }

    private static bool TryGetDate(IReadOnlyDictionary<string, string> row, string column, out DateTime date)
    {
        var text = Get(row, column).Trim();
        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
            || DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out date);
    }

    private static string Get(IReadOnlyDictionary<string, string> row, string column) =>
        row.TryGetValue(column, out var v) ? v : string.Empty;

    private static string? Match(IReadOnlyList<string> headers, string[] hints)
    {
        // Prefer exact (case-insensitive) match, then a contains match.
        foreach (var hint in hints)
        {
            var exact = headers.FirstOrDefault(h => string.Equals(h, hint, StringComparison.OrdinalIgnoreCase));
            if (exact is not null) return exact;
        }
        foreach (var hint in hints)
        {
            var contains = headers.FirstOrDefault(h => h.Contains(hint, StringComparison.OrdinalIgnoreCase));
            if (contains is not null) return contains;
        }
        return null;
    }
}
