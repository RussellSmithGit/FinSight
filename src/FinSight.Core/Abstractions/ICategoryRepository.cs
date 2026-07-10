using FinSight.Core.Models;

namespace FinSight.Core.Abstractions;

public interface ICategoryRepository
{
    Task<IReadOnlyList<Category>> GetByOwnerAsync(int ownerUserId, CancellationToken ct = default);
    Task<IReadOnlyList<CategoryType>> GetTypesAsync(CancellationToken ct = default);
    Task<int> UpsertAsync(Category category, CancellationToken ct = default);
    Task DeleteAsync(int categoryId, int ownerUserId, CancellationToken ct = default);
}
