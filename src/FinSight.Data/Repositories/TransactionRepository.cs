using System.Data;
using FinSight.Core.Abstractions;
using FinSight.Core.Models;
using FinSight.Data.Internal;
using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlClient.Server;

namespace FinSight.Data.Repositories;

public sealed class TransactionRepository : ITransactionRepository
{
    private readonly ISqlConnectionFactory _factory;

    public TransactionRepository(ISqlConnectionFactory factory) => _factory = factory;

    public async Task<ImportResult> BulkImportAsync(int accountId, string importBatchId, IReadOnlyList<Transaction> transactions, CancellationToken ct = default)
    {
        if (transactions.Count == 0)
        {
            return new ImportResult();
        }

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Transaction_BulkImport")
            .AddParam("@AccountId", accountId)
            .AddParam("@ImportBatchId", importBatchId);

        var tvp = cmd.Parameters.AddWithValue("@Rows", ToRecords(transactions));
        tvp.SqlDbType = SqlDbType.Structured;
        tvp.TypeName = "dbo.TransactionImportType";

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var result = new ImportResult();
        if (await reader.ReadAsync(ct))
        {
            result.InsertedCount = reader.GetInt("InsertedCount");
            result.SubmittedCount = reader.GetInt("SubmittedCount");
            result.SkippedCount = reader.GetInt("SkippedCount");
        }
        return result;
    }

    public Task<IReadOnlyList<Transaction>> GetByAccountAsync(int accountId, int top = 100, CancellationToken ct = default) =>
        GetByAccountAsync(new TransactionQuery { AccountId = accountId, Top = top }, ct);

    public async Task<IReadOnlyList<Transaction>> GetByAccountAsync(TransactionQuery query, CancellationToken ct = default)
    {
        var result = new List<Transaction>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Transaction_GetByAccount")
            .AddParam("@AccountId", query.AccountId)
            .AddParam("@OwnerUserId", query.OwnerUserId)
            .AddParam("@FromDate", query.FromDate)
            .AddParam("@ToDate", query.ToDate)
            .AddParam("@CategoryId", query.CategoryId)
            .AddParam("@UncategorizedOnly", query.UncategorizedOnly)
            .AddParam("@MinAmount", query.MinAmount)
            .AddParam("@MaxAmount", query.MaxAmount)
            .AddParam("@Top", query.Top);

        // Up to three sort columns are passed to the proc; any beyond the third are ignored.
        for (var i = 0; i < 3; i++)
        {
            var sort = i < query.Sorts.Count ? query.Sorts[i] : (TransactionSort?)null;
            cmd.AddParam($"@Sort{i + 1}Column", sort?.Column.ToString());
            cmd.AddParam($"@Sort{i + 1}Desc", sort?.Descending ?? false);
        }

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(MapTransaction(reader));
        }

        return result;
    }

    public async Task<IReadOnlyList<Transaction>> GetByCategoryAsync(int ownerUserId, int categoryId, CancellationToken ct = default)
    {
        var result = new List<Transaction>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Transaction_GetByCategory")
            .AddParam("@OwnerUserId", ownerUserId)
            .AddParam("@CategoryId", categoryId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(MapTransaction(reader));
        }

        return result;
    }

    public async Task<IReadOnlyList<Transaction>> GetByForUserAsync(int forUserId, CancellationToken ct = default)
    {
        var result = new List<Transaction>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Transaction_GetByForUser")
            .AddParam("@ForUserId", forUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(MapTransaction(reader));
        }

        return result;
    }

    public async Task<TransactionFilterStats> GetFilterStatsAsync(int? accountId, int? ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Transaction_GetFilterStats")
            .AddParam("@AccountId", accountId)
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            return new TransactionFilterStats
            {
                MinAmount = reader.GetNullableDecimal("MinAmount"),
                MaxAmount = reader.GetNullableDecimal("MaxAmount"),
                MinDate = reader.GetNullableDateTime("MinDate"),
                MaxDate = reader.GetNullableDateTime("MaxDate"),
                TransactionCount = reader.GetInt("TransactionCount")
            };
        }

        return new TransactionFilterStats();
    }

    public async Task<IReadOnlyList<DashboardCell>> GetDashboardMatrixAsync(
        int ownerUserId, DateTime? fromDate, DateTime? toDate,
        TransactionForKind? forKind, int? forUserId, PurchaseKind? purchaseKind,
        CancellationToken ct = default)
    {
        var result = new List<DashboardCell>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Dashboard_GetMatrix")
            .AddParam("@OwnerUserId", ownerUserId)
            .AddParam("@FromDate", fromDate)
            .AddParam("@ToDate", toDate)
            .AddParam("@ForKind", forKind is null ? null : (byte)forKind.Value)
            .AddParam("@ForUserId", forKind == TransactionForKind.User ? forUserId : null)
            .AddParam("@PurchaseKind", purchaseKind is null ? null : (byte)purchaseKind.Value);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new DashboardCell
            {
                AccountId = reader.GetInt("AccountId"),
                CategoryId = reader.GetNullableInt("CategoryId"),
                ForKind = (TransactionForKind)reader.GetByteValue("ForKind"),
                ForUserId = reader.GetNullableInt("ForUserId"),
                Debit = reader.GetDecimal("Debit"),
                Credit = reader.GetDecimal("Credit")
            });
        }

        return result;
    }

    public async Task<IReadOnlyList<ReportCategoryCell>> GetReportCategoryMatrixAsync(
        int ownerUserId, DateTime? fromDate, DateTime? toDate, CancellationToken ct = default)
    {
        var result = new List<ReportCategoryCell>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Report_CategoryForMatrix")
            .AddParam("@OwnerUserId", ownerUserId)
            .AddParam("@FromDate", fromDate)
            .AddParam("@ToDate", toDate);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new ReportCategoryCell
            {
                CategoryId = reader.GetNullableInt("CategoryId"),
                CategoryName = reader.GetNullableString("CategoryName"),
                ForKind = (TransactionForKind)reader.GetByteValue("ForKind"),
                ForUserId = reader.GetNullableInt("ForUserId"),
                FromUserId = reader.GetNullableInt("FromUserId"),
                ToUserId = reader.GetNullableInt("ToUserId"),
                PurchaseKind = (PurchaseKind)reader.GetByteValue("PurchaseKind"),
                TxnCount = reader.GetInt("TxnCount"),
                Amount = reader.GetDecimal("Amount"),
                MinDate = reader.GetNullableDateTime("MinDate"),
                MaxDate = reader.GetNullableDateTime("MaxDate")
            });
        }

        return result;
    }

    private static Transaction MapTransaction(SqlDataReader reader) => new()
    {
        TransactionId = reader.GetLong("TransactionId"),
        AccountId = reader.GetInt("AccountId"),
        PostedDate = reader.GetDateTime("PostedDate"),
        Description = reader.GetStringOrEmpty("Description"),
        Amount = reader.GetDecimal("Amount"),
        CategoryId = reader.GetNullableInt("CategoryId"),
        CategoryName = reader.GetNullableString("CategoryName"),
        AccountName = reader.GetNullableString("AccountName"),
        PurchaseKind = (PurchaseKind)reader.GetByteValue("PurchaseKind"),
        ForKind = (TransactionForKind)reader.GetByteValue("ForKind"),
        ForUserId = reader.GetNullableInt("ForUserId"),
        ForUserName = reader.GetNullableString("ForUserName"),
        FromUserId = reader.GetNullableInt("FromUserId"),
        FromUserName = reader.GetNullableString("FromUserName"),
        ToUserId = reader.GetNullableInt("ToUserId"),
        ToUserName = reader.GetNullableString("ToUserName"),
        ImportBatchId = reader.GetNullableString("ImportBatchId"),
        CreatedUtc = reader.GetDateTime("CreatedUtc")
    };

    public async Task<PurchaseKind> SetCategoryAsync(long transactionId, int? categoryId, int ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Transaction_SetCategory")
            .AddParam("@TransactionId", transactionId)
            .AddParam("@CategoryId", categoryId)
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            return (PurchaseKind)reader.GetByteValue("PurchaseKind");
        }
        return PurchaseKind.None;
    }

    public async Task SetPurchaseKindAsync(long transactionId, PurchaseKind purchaseKind, int ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Transaction_SetPurchaseKind")
            .AddParam("@TransactionId", transactionId)
            .AddParam("@PurchaseKind", (byte)purchaseKind)
            .AddParam("@OwnerUserId", ownerUserId);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task SetForWhomAsync(long transactionId, TransactionForKind forKind, int? forUserId, int ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Transaction_SetForWhom")
            .AddParam("@TransactionId", transactionId)
            .AddParam("@ForKind", (byte)forKind)
            .AddParam("@ForUserId", forKind == TransactionForKind.User ? forUserId : null)
            .AddParam("@OwnerUserId", ownerUserId);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task SetTransferAsync(long transactionId, int? fromUserId, int? toUserId, int ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_Transaction_SetTransfer")
            .AddParam("@TransactionId", transactionId)
            .AddParam("@FromUserId", fromUserId)
            .AddParam("@ToUserId", toUserId)
            .AddParam("@OwnerUserId", ownerUserId);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static IEnumerable<SqlDataRecord> ToRecords(IReadOnlyList<Transaction> transactions)
    {
        var metaData = new[]
        {
            new SqlMetaData("PostedDate", SqlDbType.Date),
            new SqlMetaData("Description", SqlDbType.NVarChar, 400),
            new SqlMetaData("Amount", SqlDbType.Decimal, 19, 4),
            new SqlMetaData("CategoryId", SqlDbType.Int),
            new SqlMetaData("PurchaseKind", SqlDbType.TinyInt),
            new SqlMetaData("ForKind", SqlDbType.TinyInt),
            new SqlMetaData("ForUserId", SqlDbType.Int),
        };

        foreach (var tx in transactions)
        {
            var record = new SqlDataRecord(metaData);
            record.SetDateTime(0, tx.PostedDate);
            record.SetString(1, tx.Description.Length > 400 ? tx.Description[..400] : tx.Description);
            record.SetDecimal(2, tx.Amount);
            if (tx.CategoryId.HasValue)
                record.SetInt32(3, tx.CategoryId.Value);
            else
                record.SetDBNull(3);
            record.SetByte(4, (byte)tx.PurchaseKind);
            record.SetByte(5, (byte)tx.ForKind);
            if (tx.ForKind == TransactionForKind.User && tx.ForUserId.HasValue)
                record.SetInt32(6, tx.ForUserId.Value);
            else
                record.SetDBNull(6);
            yield return record;
        }
    }
}
