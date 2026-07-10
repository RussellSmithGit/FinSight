using FinSight.Core.Abstractions;
using FinSight.Core.Models;
using FinSight.Data.Internal;

namespace FinSight.Data.Repositories;

public sealed class AccountRepository : IAccountRepository
{
    private readonly ISqlConnectionFactory _factory;

    public AccountRepository(ISqlConnectionFactory factory) => _factory = factory;

    public async Task<IReadOnlyList<Account>> GetByOwnerAsync(int ownerUserId, CancellationToken ct = default)
    {
        var result = new List<Account>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Account_GetByOwner")
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new Account
            {
                AccountId = reader.GetInt("AccountId"),
                OwnerUserId = reader.GetInt("OwnerUserId"),
                Name = reader.GetStringOrEmpty("Name"),
                AccountType = (AccountType)reader.GetByteValue("AccountType"),
                Institution = reader.GetNullableString("Institution"),
                AccountNumberMasked = reader.GetNullableString("AccountNumberMasked"),
                CreatedUtc = reader.GetDateTime("CreatedUtc")
            });
        }

        return result;
    }

    public async Task<int> CreateAsync(Account account, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Account_Create")
            .AddParam("@OwnerUserId", account.OwnerUserId)
            .AddParam("@Name", account.Name)
            .AddParam("@AccountType", (byte)account.AccountType)
            .AddParam("@Institution", account.Institution)
            .AddParam("@AccountNumberMasked", account.AccountNumberMasked);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            return reader.GetInt("AccountId");
        }
        return 0;
    }
}
