using FinSight.Core.Abstractions;
using FinSight.Core.Models;
using FinSight.Data.Internal;

namespace FinSight.Data.Repositories;

public sealed class PaymentLinkRepository : IPaymentLinkRepository
{
    private readonly ISqlConnectionFactory _factory;

    public PaymentLinkRepository(ISqlConnectionFactory factory) => _factory = factory;

    public async Task<IReadOnlyList<PaymentLinkView>> GetByOwnerAsync(int ownerUserId, CancellationToken ct = default)
    {
        var result = new List<PaymentLinkView>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_PaymentLink_GetByOwner")
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new PaymentLinkView
            {
                PaymentLinkId = reader.GetInt("PaymentLinkId"),
                CreatedUtc = reader.GetDateTime("CreatedUtc"),
                CheckingTransactionId = reader.GetLong("CheckingTransactionId"),
                CheckingDate = reader.GetDateTime("CheckingDate"),
                CheckingDescription = reader.GetStringOrEmpty("CheckingDescription"),
                CheckingAmount = reader.GetDecimal("CheckingAmount"),
                CheckingAccountName = reader.GetStringOrEmpty("CheckingAccountName"),
                CreditCardTransactionId = reader.GetLong("CreditCardTransactionId"),
                CreditCardDate = reader.GetDateTime("CreditCardDate"),
                CreditCardDescription = reader.GetStringOrEmpty("CreditCardDescription"),
                CreditCardAmount = reader.GetDecimal("CreditCardAmount"),
                CreditCardAccountName = reader.GetStringOrEmpty("CreditCardAccountName")
            });
        }

        return result;
    }

    public async Task<IReadOnlyList<Transaction>> GetUnlinkedByAccountAsync(int accountId, int ownerUserId, int top = 500, CancellationToken ct = default)
    {
        var result = new List<Transaction>();

        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_PaymentLink_GetUnlinkedByAccount")
            .AddParam("@AccountId", accountId)
            .AddParam("@OwnerUserId", ownerUserId)
            .AddParam("@Top", top);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new Transaction
            {
                TransactionId = reader.GetLong("TransactionId"),
                AccountId = reader.GetInt("AccountId"),
                PostedDate = reader.GetDateTime("PostedDate"),
                Description = reader.GetStringOrEmpty("Description"),
                Amount = reader.GetDecimal("Amount"),
                CategoryId = reader.GetNullableInt("CategoryId"),
                CategoryName = reader.GetNullableString("CategoryName"),
                ImportBatchId = reader.GetNullableString("ImportBatchId"),
                CreatedUtc = reader.GetDateTime("CreatedUtc")
            });
        }

        return result;
    }

    public async Task<string> CreateAsync(long checkingTransactionId, long creditCardTransactionId, int ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_PaymentLink_Create")
            .AddParam("@CheckingTransactionId", checkingTransactionId)
            .AddParam("@CreditCardTransactionId", creditCardTransactionId)
            .AddParam("@OwnerUserId", ownerUserId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            return reader.GetStringOrEmpty("Status");
        }
        return "Unknown";
    }

    public async Task DeleteAsync(int paymentLinkId, int ownerUserId, CancellationToken ct = default)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        await using var cmd = conn.StoredProc("dbo.usp_PaymentLink_Delete")
            .AddParam("@PaymentLinkId", paymentLinkId)
            .AddParam("@OwnerUserId", ownerUserId);

        await cmd.ExecuteNonQueryAsync(ct);
    }
}
