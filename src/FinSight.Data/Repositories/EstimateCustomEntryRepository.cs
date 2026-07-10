using FinSight.Core.Abstractions;
using FinSight.Core.Models;
using FinSight.Data.Internal;

namespace FinSight.Data.Repositories;

public sealed class EstimateCustomEntryRepository : IEstimateCustomEntryRepository
{
    private readonly ISqlConnectionFactory _factory;

    public EstimateCustomEntryRepository(ISqlConnectionFactory factory) => _factory = factory;

    public async Task<IReadOnlyList<EstimateCustomEntry>> GetByOwnerAsync(int ownerUserId, CancellationToken ct = default)
    {
        var result = new List<EstimateCustomEntry>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_EstimateCustomEntry_GetByOwner")
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new EstimateCustomEntry
            {
                CustomEntryId = reader.GetInt("CustomEntryId"),
                OwnerUserId = reader.GetInt("OwnerUserId"),
                IsIncome = reader.GetBool("IsIncome"),
                IsTransfer = reader.GetBool("IsTransfer"),
                Description = reader.GetStringOrEmpty("Description"),
                AnnualAmount = reader.GetDecimal("AnnualAmount"),
                Bucket = reader.GetNullableByte("Bucket"),
                ForKind = (TransactionForKind)reader.GetByteValue("ForKind"),
                ForUserId = reader.GetNullableInt("ForUserId"),
                FromUserId = reader.GetNullableInt("FromUserId"),
                ToUserId = reader.GetNullableInt("ToUserId")
            });
        }

        return result;
    }

    public async Task<int> UpsertAsync(EstimateCustomEntry entry, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_EstimateCustomEntry_Upsert")
            .AddParam("@CustomEntryId", entry.CustomEntryId == 0 ? null : entry.CustomEntryId)
            .AddParam("@OwnerUserId", entry.OwnerUserId)
            .AddParam("@IsIncome", entry.IsIncome)
            .AddParam("@IsTransfer", entry.IsTransfer)
            .AddParam("@Description", entry.Description)
            .AddParam("@AnnualAmount", entry.AnnualAmount)
            .AddParam("@Bucket", entry.Bucket)
            .AddParam("@ForKind", (byte)entry.ForKind)
            .AddParam("@ForUserId", entry.ForUserId)
            .AddParam("@FromUserId", entry.FromUserId)
            .AddParam("@ToUserId", entry.ToUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? reader.GetInt("CustomEntryId") : entry.CustomEntryId;
    }

    public async Task DeleteAsync(int customEntryId, int ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_EstimateCustomEntry_Delete")
            .AddParam("@CustomEntryId", customEntryId)
            .AddParam("@OwnerUserId", ownerUserId);

        await cmd.ExecuteNonQueryAsync(ct);
    }
}
