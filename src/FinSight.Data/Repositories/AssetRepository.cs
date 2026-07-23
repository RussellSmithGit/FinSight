using FinSight.Core.Abstractions;
using FinSight.Core.Models;
using FinSight.Data.Internal;

namespace FinSight.Data.Repositories;

public sealed class AssetRepository : IAssetRepository
{
    private readonly ISqlConnectionFactory _factory;

    public AssetRepository(ISqlConnectionFactory factory) => _factory = factory;

    public async Task<IReadOnlyList<AssetType>> GetTypesByOwnerAsync(int ownerUserId, CancellationToken ct = default)
    {
        var result = new List<AssetType>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_AssetType_GetByOwner")
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new AssetType
            {
                AssetTypeId = reader.GetInt("AssetTypeId"),
                OwnerUserId = reader.GetInt("OwnerUserId"),
                Name = reader.GetStringOrEmpty("Name"),
                IsLiquidDefault = reader.GetBool("IsLiquidDefault")
            });
        }

        return result;
    }

    public async Task EnsureDefaultTypesAsync(int ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_AssetType_EnsureDefaults")
            .AddParam("@OwnerUserId", ownerUserId);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<int> UpsertTypeAsync(AssetType type, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_AssetType_Upsert")
            .AddParam("@AssetTypeId", type.AssetTypeId == 0 ? null : type.AssetTypeId)
            .AddParam("@OwnerUserId", type.OwnerUserId)
            .AddParam("@Name", type.Name)
            .AddParam("@IsLiquidDefault", type.IsLiquidDefault);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? reader.GetInt("AssetTypeId") : type.AssetTypeId;
    }

    public async Task<bool> DeleteTypeAsync(int assetTypeId, int ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_AssetType_Delete")
            .AddParam("@AssetTypeId", assetTypeId)
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) && reader.GetBool("Deleted");
    }

    public async Task<IReadOnlyList<Asset>> GetByOwnerAsync(int ownerUserId, CancellationToken ct = default)
    {
        var result = new List<Asset>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Asset_GetByOwner")
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var hasValueKind = reader.HasColumn("ValueKind");
        var hasLiquidityKind = reader.HasColumn("LiquidityKind");
        var hasShareQuantity = reader.HasColumn("ShareQuantity");
        var hasSharePrice = reader.HasColumn("SharePrice");
        var hasSharePriceAsOf = reader.HasColumn("SharePriceAsOf");
        var hasIsUnvestedStock = reader.HasColumn("IsUnvestedStock");
        var hasGrantDate = reader.HasColumn("GrantDate");
        var hasExpectedVestingDate = reader.HasColumn("ExpectedVestingDate");
        var hasExpectedDivorceDate = reader.HasColumn("ExpectedDivorceDate");
        var hasTotalGrantedShares = reader.HasColumn("TotalGrantedShares");
        var hasTotalUnvestedShares = reader.HasColumn("TotalUnvestedShares");
        var hasExcludeFromDivision = reader.HasColumn("ExcludeFromDivision");
        while (await reader.ReadAsync(ct))
        {
            result.Add(new Asset
            {
                AssetId = reader.GetInt("AssetId"),
                OwnerUserId = reader.GetInt("OwnerUserId"),
                AssetTypeId = reader.GetNullableInt("AssetTypeId"),
                AssetTypeName = reader.GetNullableString("AssetTypeName"),
                Name = reader.GetStringOrEmpty("Name"),
                Description = reader.GetNullableString("Description"),
                IsLiquid = reader.GetBool("IsLiquid"),
                LiquidityKind = hasLiquidityKind
                    ? (AssetLiquidityKind)reader.GetByteValue("LiquidityKind")
                    : (reader.GetBool("IsLiquid") ? AssetLiquidityKind.Liquid : AssetLiquidityKind.RealProperty),
                ValueKind = hasValueKind ? (AssetValueKind)reader.GetByteValue("ValueKind") : AssetValueKind.Dollar,
                Value = reader.GetDecimal("Value"),
                ValueAsOf = reader.GetNullableDateTime("ValueAsOf"),
                ShareQuantity = hasShareQuantity ? reader.GetNullableDecimal("ShareQuantity") : null,
                SharePrice = hasSharePrice ? reader.GetNullableDecimal("SharePrice") : null,
                SharePriceAsOf = hasSharePriceAsOf ? reader.GetNullableDateTime("SharePriceAsOf") : null,
                IsUnvestedStock = hasIsUnvestedStock && reader.GetBool("IsUnvestedStock"),
                GrantDate = hasGrantDate ? reader.GetNullableDateTime("GrantDate") : null,
                ExpectedVestingDate = hasExpectedVestingDate ? reader.GetNullableDateTime("ExpectedVestingDate") : null,
                ExpectedDivorceDate = hasExpectedDivorceDate ? reader.GetNullableDateTime("ExpectedDivorceDate") : null,
                TotalGrantedShares = hasTotalGrantedShares ? reader.GetNullableDecimal("TotalGrantedShares") : null,
                TotalUnvestedShares = hasTotalUnvestedShares ? reader.GetNullableDecimal("TotalUnvestedShares") : null,
                CreatedUtc = reader.GetDateTime("CreatedUtc"),
                ExcludeFromDivision = hasExcludeFromDivision && reader.GetBool("ExcludeFromDivision")
            });
        }

        return result;
    }

    public async Task<int> UpsertAsync(Asset asset, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Asset_Upsert")
            .AddParam("@AssetId", asset.AssetId == 0 ? null : asset.AssetId)
            .AddParam("@OwnerUserId", asset.OwnerUserId)
            .AddParam("@AssetTypeId", asset.AssetTypeId)
            .AddParam("@Name", asset.Name)
            .AddParam("@Description", asset.Description)
            .AddParam("@IsLiquid", asset.IsLiquid)
            .AddParam("@LiquidityKind", (byte)asset.LiquidityKind)
            .AddParam("@ValueKind", (byte)asset.ValueKind)
            .AddParam("@Value", asset.Value)
            .AddParam("@ValueAsOf", asset.ValueAsOf)
            .AddParam("@ShareQuantity", asset.ShareQuantity)
            .AddParam("@SharePrice", asset.SharePrice)
            .AddParam("@SharePriceAsOf", asset.SharePriceAsOf)
            .AddParam("@IsUnvestedStock", asset.IsUnvestedStock)
            .AddParam("@GrantDate", asset.GrantDate)
            .AddParam("@ExpectedVestingDate", asset.ExpectedVestingDate)
            .AddParam("@ExpectedDivorceDate", asset.ExpectedDivorceDate)
            .AddParam("@TotalGrantedShares", asset.TotalGrantedShares)
            .AddParam("@TotalUnvestedShares", asset.TotalUnvestedShares);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? reader.GetInt("AssetId") : asset.AssetId;
    }

    public async Task<bool> DeleteAsync(int assetId, int ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Asset_Delete")
            .AddParam("@AssetId", assetId)
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) && reader.GetBool("Deleted");
    }

    public async Task SetExcludeFromDivisionAsync(int assetId, int ownerUserId, bool exclude, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Asset_SetExcludeFromDivision")
            .AddParam("@AssetId", assetId)
            .AddParam("@OwnerUserId", ownerUserId)
            .AddParam("@ExcludeFromDivision", exclude);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<AssetAssignment>> GetAssignmentsByOwnerAsync(int ownerUserId, CancellationToken ct = default)
    {
        var result = new List<AssetAssignment>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_AssetAssignment_GetByOwner")
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new AssetAssignment
            {
                AssetAssignmentId = reader.GetInt("AssetAssignmentId"),
                AssetId = reader.GetInt("AssetId"),
                UserId = reader.GetInt("UserId"),
                UserName = reader.GetNullableString("UserName"),
                Percent = reader.GetDecimal("Percent"),
                ShareQuantity = reader.GetNullableDecimal("ShareQuantity")
            });
        }

        return result;
    }

    public async Task SetAssignmentAsync(int ownerUserId, int assetId, int userId, decimal percent, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_AssetAssignment_Set")
            .AddParam("@OwnerUserId", ownerUserId)
            .AddParam("@AssetId", assetId)
            .AddParam("@UserId", userId)
            .AddParam("@Percent", percent);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task SetAssignmentSharesAsync(int ownerUserId, int assetId, int userId, decimal shares, decimal percent, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_AssetAssignment_SetShares")
            .AddParam("@OwnerUserId", ownerUserId)
            .AddParam("@AssetId", assetId)
            .AddParam("@UserId", userId)
            .AddParam("@ShareQuantity", shares)
            .AddParam("@Percent", percent);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<AssetGrowthEntry>> GetGrowthByAssetAsync(int ownerUserId, int assetId, CancellationToken ct = default)
    {
        var result = new List<AssetGrowthEntry>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_AssetGrowth_GetByAsset")
            .AddParam("@OwnerUserId", ownerUserId)
            .AddParam("@AssetId", assetId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new AssetGrowthEntry
            {
                AssetGrowthEntryId = reader.GetInt("AssetGrowthEntryId"),
                AssetId = reader.GetInt("AssetId"),
                OwnerUserId = reader.GetInt("OwnerUserId"),
                Year = reader.GetInt("Year"),
                StartingBalance = reader.GetDecimal("StartingBalance"),
                MyContribution = reader.GetDecimal("MyContribution"),
                EmployerContribution = reader.GetDecimal("EmployerContribution"),
                ChangeInValue = reader.GetDecimal("ChangeInValue"),
                Dividends = reader.GetDecimal("Dividends")
            });
        }

        return result;
    }

    public async Task<int> UpsertGrowthEntryAsync(AssetGrowthEntry entry, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_AssetGrowth_Upsert")
            .AddParam("@AssetGrowthEntryId", entry.AssetGrowthEntryId == 0 ? null : entry.AssetGrowthEntryId)
            .AddParam("@OwnerUserId", entry.OwnerUserId)
            .AddParam("@AssetId", entry.AssetId)
            .AddParam("@Year", entry.Year)
            .AddParam("@StartingBalance", entry.StartingBalance)
            .AddParam("@MyContribution", entry.MyContribution)
            .AddParam("@EmployerContribution", entry.EmployerContribution)
            .AddParam("@ChangeInValue", entry.ChangeInValue)
            .AddParam("@Dividends", entry.Dividends);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? reader.GetInt("AssetGrowthEntryId") : entry.AssetGrowthEntryId;
    }

    public async Task<bool> DeleteGrowthEntryAsync(int assetGrowthEntryId, int ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_AssetGrowth_Delete")
            .AddParam("@AssetGrowthEntryId", assetGrowthEntryId)
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) && reader.GetBool("Deleted");
    }

    public async Task<IReadOnlyList<MicrosoftStockPrice>> GetMicrosoftStockPricesByOwnerAsync(int ownerUserId, CancellationToken ct = default)
    {
        var result = new List<MicrosoftStockPrice>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_MicrosoftStockPrice_GetByOwner")
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new MicrosoftStockPrice
            {
                MicrosoftStockPriceId = reader.GetInt("MicrosoftStockPriceId"),
                OwnerUserId = reader.GetInt("OwnerUserId"),
                Year = reader.GetInt("Year"),
                AsOfDate = reader.GetDateTime("AsOfDate"),
                Price = reader.GetDecimal("Price")
            });
        }

        return result;
    }

    public async Task<int> UpsertMicrosoftStockPriceAsync(MicrosoftStockPrice entry, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_MicrosoftStockPrice_Upsert")
            .AddParam("@MicrosoftStockPriceId", entry.MicrosoftStockPriceId == 0 ? null : entry.MicrosoftStockPriceId)
            .AddParam("@OwnerUserId", entry.OwnerUserId)
            .AddParam("@Year", entry.Year)
            .AddParam("@AsOfDate", entry.AsOfDate)
            .AddParam("@Price", entry.Price);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? reader.GetInt("MicrosoftStockPriceId") : entry.MicrosoftStockPriceId;
    }
}
