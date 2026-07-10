using FinSight.Core.Models;

namespace FinSight.Core.Abstractions;

public interface IPaymentLinkRepository
{
    Task<IReadOnlyList<PaymentLinkView>> GetByOwnerAsync(int ownerUserId, CancellationToken ct = default);

    Task<IReadOnlyList<Transaction>> GetUnlinkedByAccountAsync(int accountId, int ownerUserId, int top = 500, CancellationToken ct = default);

    /// <summary>Creates a link and returns a status string ('OK', 'AlreadyLinked', 'InvalidChecking', 'InvalidCreditCard').</summary>
    Task<string> CreateAsync(long checkingTransactionId, long creditCardTransactionId, int ownerUserId, CancellationToken ct = default);

    Task DeleteAsync(int paymentLinkId, int ownerUserId, CancellationToken ct = default);
}
