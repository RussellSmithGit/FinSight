using FinSight.Core.Abstractions;
using FinSight.Core.Models;
using FinSight.Data.Internal;

namespace FinSight.Data.Repositories;

public sealed class CategoryRepository : ICategoryRepository
{
    private readonly ISqlConnectionFactory _factory;

    public CategoryRepository(ISqlConnectionFactory factory) => _factory = factory;

    public async Task<IReadOnlyList<Category>> GetByOwnerAsync(int ownerUserId, CancellationToken ct = default)
    {
        var result = new List<Category>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Category_GetByOwner")
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new Category
            {
                CategoryId = reader.GetInt("CategoryId"),
                OwnerUserId = reader.GetInt("OwnerUserId"),
                Name = reader.GetStringOrEmpty("Name"),
                Color = reader.GetNullableString("Color"),
                ParentCategoryId = reader.GetNullableInt("ParentCategoryId"),
                ParentCategoryName = reader.GetNullableString("ParentCategoryName"),
                CategoryTypeId = reader.GetNullableInt("CategoryTypeId"),
                CategoryTypeName = reader.GetNullableString("CategoryTypeName"),
                DefaultPurchaseKind = reader.GetNullableByte("DefaultPurchaseKind") is byte dpk ? (PurchaseKind)dpk : null,
                Mandatory = reader.GetBool("Mandatory"),
                PriorityLevel = reader.GetNullableByte("PriorityLevel") is byte pl ? (CategoryPriority)pl : null,
                Total = reader.GetDecimal("Total"),
                TransactionCount = reader.GetInt("TransactionCount"),
                AccountCount = reader.GetInt("AccountCount")
            });
        }

        return result;
    }

    public async Task<IReadOnlyList<CategoryType>> GetTypesAsync(CancellationToken ct = default)
    {
        var result = new List<CategoryType>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_CategoryType_GetAll");

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new CategoryType
            {
                CategoryTypeId = reader.GetInt("CategoryTypeId"),
                Name = reader.GetStringOrEmpty("Name")
            });
        }

        return result;
    }

    public async Task<int> UpsertAsync(Category category, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Category_Upsert")
            .AddParam("@CategoryId", category.CategoryId == 0 ? null : category.CategoryId)
            .AddParam("@OwnerUserId", category.OwnerUserId)
            .AddParam("@Name", category.Name)
            .AddParam("@Color", category.Color)
            .AddParam("@ParentCategoryId", category.ParentCategoryId)
            .AddParam("@CategoryTypeId", category.CategoryTypeId)
            .AddParam("@DefaultPurchaseKind", category.DefaultPurchaseKind is PurchaseKind dpk ? (byte)dpk : (byte?)null)
            .AddParam("@Mandatory", category.Mandatory)
            .AddParam("@PriorityLevel", category.PriorityLevel is CategoryPriority pl ? (byte)pl : (byte?)null);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            return reader.GetInt("CategoryId");
        }
        return category.CategoryId;
    }

    public async Task DeleteAsync(int categoryId, int ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Category_Delete")
            .AddParam("@CategoryId", categoryId)
            .AddParam("@OwnerUserId", ownerUserId);

        await cmd.ExecuteNonQueryAsync(ct);
    }
}
