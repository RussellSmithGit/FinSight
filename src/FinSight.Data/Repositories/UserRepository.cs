using FinSight.Core.Abstractions;
using FinSight.Core.Models;
using FinSight.Data.Internal;

namespace FinSight.Data.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly ISqlConnectionFactory _factory;

    public UserRepository(ISqlConnectionFactory factory) => _factory = factory;

    public async Task<AppUser?> ValidateCredentialsAsync(string userName, string password, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_User_ValidateCredentials")
            .AddParam("@UserName", userName)
            .AddParam("@Password", password);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await ReadUserWithLevelsAsync(reader, ct);
    }

    public async Task<AppUser?> GetByUserNameAsync(string userName, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_User_GetByUserName")
            .AddParam("@UserName", userName);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await ReadUserWithLevelsAsync(reader, ct);
    }

    public async Task<AppUser?> GetByIdAsync(int userId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_User_GetById")
            .AddParam("@UserId", userId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await ReadUserWithLevelsAsync(reader, ct);
    }

    public async Task<IReadOnlyList<AppUser>> GetAllAsync(CancellationToken ct = default)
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
                CreatedUtc = reader.GetDateTime("CreatedUtc"),
                DateOfBirth = reader.GetNullableDateTime("DateOfBirth")
            });
        }

        return result;
    }

    public async Task<int?> CreateAsync(string userName, string fullName, string email, string password, int? securityLevelId, DateTime? dateOfBirth, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_User_Create")
            .AddParam("@UserName", userName)
            .AddParam("@FullName", fullName)
            .AddParam("@Email", email)
            .AddParam("@Password", password)
            .AddParam("@SecurityLevelId", securityLevelId)
            .AddParam("@DateOfBirth", dateOfBirth);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct) && reader.GetBool("Created"))
        {
            return reader.GetNullableInt("UserId");
        }
        return null;
    }

    public async Task<bool> UpdateDateOfBirthAsync(int userId, DateTime? dateOfBirth, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_User_SetDateOfBirth")
            .AddParam("@UserId", userId)
            .AddParam("@DateOfBirth", dateOfBirth);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) && reader.GetBool("Success");
    }

    public async Task<UserDeleteResult> DeleteAsync(int userId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_User_Delete")
            .AddParam("@UserId", userId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var status = await reader.ReadAsync(ct) ? reader.GetStringOrEmpty("Status") : "Error";
        return status switch
        {
            "Deleted" => UserDeleteResult.Deleted,
            "NotFound" => UserDeleteResult.NotFound,
            "OwnsData" => UserDeleteResult.OwnsData,
            _ => UserDeleteResult.Error
        };
    }

    public async Task<bool> ChangePasswordAsync(int userId, string currentPassword, string newPassword, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_User_ChangePassword")
            .AddParam("@UserId", userId)
            .AddParam("@CurrentPassword", currentPassword)
            .AddParam("@NewPassword", newPassword);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            return reader.GetBool("Success");
        }
        return false;
    }

    public async Task<bool> UpdateProfileAsync(int userId, string fullName, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_User_UpdateProfile")
            .AddParam("@UserId", userId)
            .AddParam("@FullName", fullName);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            return reader.GetBool("Success");
        }
        return false;
    }

    public async Task<int> AddPasskeyAsync(PasskeyCredential credential, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Passkey_Add")
            .AddParam("@UserId", credential.UserId)
            .AddParam("@CredentialId", credential.CredentialId)
            .AddParam("@PublicKey", credential.PublicKey)
            .AddParam("@UserHandle", credential.UserHandle)
            .AddParam("@SignCount", credential.SignCount)
            .AddParam("@AaGuid", credential.AaGuid)
            .AddParam("@Transports", credential.Transports)
            .AddParam("@DisplayName", credential.DisplayName);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? reader.GetInt("PasskeyId") : 0;
    }

    public async Task<IReadOnlyList<PasskeyCredential>> GetPasskeysByUserAsync(int userId, CancellationToken ct = default)
    {
        var result = new List<PasskeyCredential>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Passkey_GetByUser")
            .AddParam("@UserId", userId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(MapPasskey(reader));
        }

        return result;
    }

    public async Task<PasskeyCredential?> GetPasskeyByCredentialIdAsync(byte[] credentialId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Passkey_GetByCredentialId")
            .AddParam("@CredentialId", credentialId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? MapPasskey(reader) : null;
    }

    public async Task<byte[]?> GetPasskeyUserHandleAsync(int userId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Passkey_GetUserHandle")
            .AddParam("@UserId", userId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? reader.GetBytes("UserHandle") : null;
    }

    public async Task UpdatePasskeySignCountAsync(byte[] credentialId, long signCount, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Passkey_UpdateSignCount")
            .AddParam("@CredentialId", credentialId)
            .AddParam("@SignCount", signCount);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<bool> DeletePasskeyAsync(int passkeyId, int userId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Passkey_Delete")
            .AddParam("@PasskeyId", passkeyId)
            .AddParam("@UserId", userId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) && reader.GetBool("Deleted");
    }

    private static PasskeyCredential MapPasskey(Microsoft.Data.SqlClient.SqlDataReader reader) => new()
    {
        PasskeyId = reader.GetInt("PasskeyId"),
        UserId = reader.GetInt("UserId"),
        CredentialId = reader.GetBytes("CredentialId"),
        PublicKey = reader.GetBytes("PublicKey"),
        UserHandle = reader.GetBytes("UserHandle"),
        SignCount = reader.GetLong("SignCount"),
        AaGuid = reader.GetNullableGuid("AaGuid"),
        Transports = reader.GetNullableString("Transports"),
        DisplayName = reader.GetNullableString("DisplayName"),
        CreatedUtc = reader.GetDateTime("CreatedUtc"),
        LastUsedUtc = reader.GetNullableDateTime("LastUsedUtc")
    };

    private static async Task<AppUser?> ReadUserWithLevelsAsync(Microsoft.Data.SqlClient.SqlDataReader reader, CancellationToken ct)
    {
        AppUser? user = null;

        // First result set: the user row.
        if (await reader.ReadAsync(ct))
        {
            user = new AppUser
            {
                UserId = reader.GetInt("UserId"),
                UserName = reader.GetStringOrEmpty("UserName"),
                FullName = reader.GetStringOrEmpty("FullName"),
                Email = reader.GetStringOrEmpty("Email"),
                IsActive = reader.GetBool("IsActive"),
                CreatedUtc = reader.GetDateTime("CreatedUtc"),
                DateOfBirth = reader.GetNullableDateTime("DateOfBirth")
            };
        }

        if (user is null)
        {
            return null;
        }

        // Second result set: the user's security levels.
        if (await reader.NextResultAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                user.SecurityLevels.Add(new SecurityLevel
                {
                    SecurityLevelId = reader.GetInt("SecurityLevelId"),
                    Name = reader.GetStringOrEmpty("Name"),
                    Description = reader.GetNullableString("Description"),
                    Rank = reader.GetInt("Rank")
                });
            }
        }

        return user;
    }
}
