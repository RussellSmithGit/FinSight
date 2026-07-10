using FinSight.Core.Models;

namespace FinSight.Core.Abstractions;

public interface ISecurityRepository
{
    Task<IReadOnlyList<SecurityLevel>> GetSecurityLevelsAsync(CancellationToken ct = default);
    Task<int> UpsertSecurityLevelAsync(SecurityLevel level, CancellationToken ct = default);
    Task<IReadOnlyList<PagePermission>> GetPagePermissionsAsync(int securityLevelId, CancellationToken ct = default);
    Task SetPagePermissionAsync(int securityLevelId, string pageKey, bool canView, CancellationToken ct = default);

    Task<IReadOnlyList<AppUser>> GetAllUsersAsync(CancellationToken ct = default);
    Task<IReadOnlyList<int>> GetUserSecurityLevelIdsAsync(int userId, CancellationToken ct = default);
    Task AddUserSecurityLevelAsync(int userId, int securityLevelId, CancellationToken ct = default);
    Task RemoveUserSecurityLevelAsync(int userId, int securityLevelId, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetAllowedPageKeysAsync(int userId, CancellationToken ct = default);
}
