namespace Ijevo.Domain.Entities;

public class Wallet
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string Currency { get; set; } = "GBP"; // GBP, NGN, KES, USD, EUR, CAD
    public decimal Balance { get; set; } = 0.00m;
    public decimal LockedBalance { get; set; } = 0.00m; // Pending transfer disbursement
    
    public decimal AvailableBalance => Balance - LockedBalance;
    
    public bool IsActive { get; set; } = true;
    
    // Concurrency check (optimistic locking preventing race conditions)
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<WalletTransaction> Transactions { get; set; } = new List<WalletTransaction>();
}
