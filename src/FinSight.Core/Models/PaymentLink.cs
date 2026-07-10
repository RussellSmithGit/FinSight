namespace FinSight.Core.Models;

/// <summary>
/// Links a checking-account payment transaction to the matching credit-card payment transaction.
/// </summary>
public class PaymentLink
{
    public int PaymentLinkId { get; set; }
    public long CheckingTransactionId { get; set; }
    public long CreditCardTransactionId { get; set; }
    public DateTime CreatedUtc { get; set; }
}
