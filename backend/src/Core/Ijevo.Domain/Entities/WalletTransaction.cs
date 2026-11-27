using Ijevo.Domain.Enums;

namespace Ijevo.Domain.Entities;

public class WalletTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    
    public Guid WalletId { get; set; }
    public Wallet Wallet { get; set; } = null!;

    public Guid? TransferId { get; set; }
    public Transfer? Transfer { get; set; }

    public string Reference { get; set; } = string.Empty; // e.g. "TXN-20261125-9831"
    public WalletTransactionType Type { get; set; }
    
    public decimal Amount { get; set; }
    public decimal BalanceBefore { get; set; }
    public decimal BalanceAfter { get; set; }
    
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
