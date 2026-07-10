using FinSight.Core.Models;

namespace FinSight.Web.Services;

public sealed class CsvData
{
    public IReadOnlyList<string> Headers { get; init; } = Array.Empty<string>();
    public IReadOnlyList<IReadOnlyDictionary<string, string>> Rows { get; init; } =
        Array.Empty<IReadOnlyDictionary<string, string>>();
}

public sealed class CsvBuildResult
{
    public List<Transaction> Transactions { get; } = new();
    public List<string> Errors { get; } = new();
}
