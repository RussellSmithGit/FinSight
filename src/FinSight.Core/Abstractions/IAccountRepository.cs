using FinSight.Core.Models;

namespace FinSight.Core.Abstractions;

public interface IAccountRepository
{
    Task<IReadOnlyList<Account>> GetByOwnerAsync(int ownerUserId, CancellationToken ct = default);
    Task<int> CreateAsync(Account account, CancellationToken ct = default);
}
