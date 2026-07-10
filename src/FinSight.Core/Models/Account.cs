namespace FinSight.Core.Models;

public class Account
{
    public int AccountId { get; set; }
    public int OwnerUserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public AccountType AccountType { get; set; }
    public string? Institution { get; set; }
    public string? AccountNumberMasked { get; set; }
    public DateTime CreatedUtc { get; set; }
}
