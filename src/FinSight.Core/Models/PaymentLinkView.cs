namespace FinSight.Core.Models;

/// <summary>
/// A payment link with the details of both the checking-side and credit-card-side
/// transactions, used for display in the UI.
/// </summary>
public class PaymentLinkView
{
    public int PaymentLinkId { get; set; }
    public DateTime CreatedUtc { get; set; }

    public long CheckingTransactionId { get; set; }
    public DateTime CheckingDate { get; set; }
    public string CheckingDescription { get; set; } = string.Empty;
    public decimal CheckingAmount { get; set; }
    public string CheckingAccountName { get; set; } = string.Empty;

    public long CreditCardTransactionId { get; set; }
    public DateTime CreditCardDate { get; set; }
    public string CreditCardDescription { get; set; } = string.Empty;
    public decimal CreditCardAmount { get; set; }
    public string CreditCardAccountName { get; set; } = string.Empty;
}
