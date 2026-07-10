using FinSight.Core.Models;

namespace FinSight.Core.Abstractions;

public interface IEstimateCustomEntryRepository
{
    Task<IReadOnlyList<EstimateCustomEntry>> GetByOwnerAsync(int ownerUserId, CancellationToken ct = default);

    /// <summary>Inserts (when <c>CustomEntryId == 0</c>) or updates an entry and returns its id.</summary>
    Task<int> UpsertAsync(EstimateCustomEntry entry, CancellationToken ct = default);

    Task DeleteAsync(int customEntryId, int ownerUserId, CancellationToken ct = default);
}
