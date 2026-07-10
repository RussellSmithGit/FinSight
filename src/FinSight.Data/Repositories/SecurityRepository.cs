using FinSight.Core.Abstractions;
using FinSight.Core.Models;
using FinSight.Data.Internal;

namespace FinSight.Data.Repositories;

public sealed class SecurityRepository : ISecurityRepository
{
    private readonly ISqlConnectionFactory _factory;

    public SecurityRepository(ISqlConnectionFactory factory) => _factory = factory;

    public async Task<IReadOnlyList<SecurityLevel>> GetSecurityLevelsAsync(CancellationToken ct = default)
    {
        var result = new List<SecurityLevel>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_SecurityLevel_GetAll");

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new SecurityLevel
            {
                SecurityLevelId = reader.GetInt("SecurityLevelId"),
                Name = reader.GetStringOrEmpty("Name"),
                Description = reader.GetNullableString("Description"),
                Rank = reader.GetInt("Rank")
            });
        }

        return result;
    }

    public async Task<int> UpsertSecurityLevelAsync(SecurityLevel level, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_SecurityLevel_Upsert")
            .AddParam("@SecurityLevelId", level.SecurityLevelId == 0 ? null : level.SecurityLevelId)
            .AddParam("@Name", level.Name)
            .AddParam("@Description", level.Description)
            .AddParam("@Rank", level.Rank);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            return reader.GetInt("SecurityLevelId");
        }
        return level.SecurityLevelId;
    }

    public async Task<IReadOnlyList<PagePermission>> GetPagePermissionsAsync(int securityLevelId, CancellationToken ct = default)
    {
        var result = new List<PagePermission>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_PagePermission_GetByLevel")
            .AddParam("@SecurityLevelId", securityLevelId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new PagePermission
            {
                PagePermissionId = reader.GetInt("PagePermissionId"),
                SecurityLevelId = reader.GetInt("SecurityLevelId"),
                PageKey = reader.GetStringOrEmpty("PageKey"),
                CanView = reader.GetBool("CanView")
            });
        }

        return result;
    }

    public async Task SetPagePermissionAsync(int securityLevelId, string pageKey, bool canView, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_PagePermission_Set")
            .AddParam("@SecurityLevelId", securityLevelId)
            .AddParam("@PageKey", pageKey)
            .AddParam("@CanView", canView);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<AppUser>> GetAllUsersAsync(CancellationToken ct = default)
    {
        var result = new List<AppUser>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_User_GetAll");

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new AppUser
            {
                UserId = reader.GetInt("UserId"),
                UserName = reader.GetStringOrEmpty("UserName"),
                FullName = reader.GetStringOrEmpty("FullName"),
                Email = reader.GetStringOrEmpty("Email"),
                IsActive = reader.GetBool("IsActive"),
                CreatedUtc = reader.GetDateTime("CreatedUtc")
            });
        }

        return result;
    }

    public async Task<IReadOnlyList<int>> GetUserSecurityLevelIdsAsync(int userId, CancellationToken ct = default)
    {
        var result = new List<int>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_UserSecurityLevel_GetByUser")
            .AddParam("@UserId", userId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(reader.GetInt("SecurityLevelId"));
        }

        return result;
    }

    public async Task AddUserSecurityLevelAsync(int userId, int securityLevelId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_UserSecurityLevel_Add")
            .AddParam("@UserId", userId)
            .AddParam("@SecurityLevelId", securityLevelId);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task RemoveUserSecurityLevelAsync(int userId, int securityLevelId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_UserSecurityLevel_Remove")
            .AddParam("@UserId", userId)
            .AddParam("@SecurityLevelId", securityLevelId);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetAllowedPageKeysAsync(int userId, CancellationToken ct = default)
    {
        var result = new List<string>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_PagePermission_GetAllowedPageKeys")
            .AddParam("@UserId", userId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(reader.GetStringOrEmpty("PageKey"));
        }

        return result;
    }
}
