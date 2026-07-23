using FinSight.Core.Models;

namespace FinSight.Core.Abstractions;

public interface IAssetRepository
{
    // --- Asset types (dynamic, owner-scoped) ---
    Task<IReadOnlyList<AssetType>> GetTypesByOwnerAsync(int ownerUserId, CancellationToken ct = default);

    /// <summary>Seeds the starter asset types for an owner that has none yet.</summary>
    Task EnsureDefaultTypesAsync(int ownerUserId, CancellationToken ct = default);

    Task<int> UpsertTypeAsync(AssetType type, CancellationToken ct = default);

    /// <summary>Deletes an asset type. Returns false when the type is still in use by an asset.</summary>
    Task<bool> DeleteTypeAsync(int assetTypeId, int ownerUserId, CancellationToken ct = default);

    // --- Assets ---
    Task<IReadOnlyList<Asset>> GetByOwnerAsync(int ownerUserId, CancellationToken ct = default);
    Task<int> UpsertAsync(Asset asset, CancellationToken ct = default);
    Task<bool> DeleteAsync(int assetId, int ownerUserId, CancellationToken ct = default);

    /// <summary>Flags (or unflags) an asset as excluded from the overall division % analysis.</summary>
    Task SetExcludeFromDivisionAsync(int assetId, int ownerUserId, bool exclude, CancellationToken ct = default);

    // --- Division / assignments ---
    Task<IReadOnlyList<AssetAssignment>> GetAssignmentsByOwnerAsync(int ownerUserId, CancellationToken ct = default);

    /// <summary>Sets a user's percentage share of an asset; a percentage of zero removes the share.</summary>
    Task SetAssignmentAsync(int ownerUserId, int assetId, int userId, decimal percent, CancellationToken ct = default);

    /// <summary>Sets a user's share count for a share-based asset; zero removes the share assignment.</summary>
    Task SetAssignmentSharesAsync(int ownerUserId, int assetId, int userId, decimal shares, decimal percent, CancellationToken ct = default);

    // --- Asset growth tracking ---
    Task<IReadOnlyList<AssetGrowthEntry>> GetGrowthByAssetAsync(int ownerUserId, int assetId, CancellationToken ct = default);
    Task<int> UpsertGrowthEntryAsync(AssetGrowthEntry entry, CancellationToken ct = default);
    Task<bool> DeleteGrowthEntryAsync(int assetGrowthEntryId, int ownerUserId, CancellationToken ct = default);

    // --- Microsoft stock price tracking ---
    Task<IReadOnlyList<MicrosoftStockPrice>> GetMicrosoftStockPricesByOwnerAsync(int ownerUserId, CancellationToken ct = default);
    Task<int> UpsertMicrosoftStockPriceAsync(MicrosoftStockPrice entry, CancellationToken ct = default);
}
