namespace Ijevo.Domain.Entities;

public class LinkedBankAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    // Plaid Item & Account Identifiers
    public string PlaidItemId { get; set; } = string.Empty;
    public string PlaidAccountId { get; set; } = string.Empty;

    // Encrypted access token for calling Plaid APIs
    public string PlaidAccessToken { get; set; } = string.Empty;

    // Bank Institution Info
    public string? InstitutionId { get; set; }
    public string InstitutionName { get; set; } = string.Empty;

    // Account Details
    public string AccountName { get; set; } = string.Empty; // e.g. "Premier Current Account"
    public string? AccountMask { get; set; } // e.g. "4589" (Last 4 digits)
    public string? AccountType { get; set; } // e.g. "depository"
    public string? AccountSubtype { get; set; } // e.g. "checking", "savings"
    public string Currency { get; set; } = "GBP";

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastVerifiedAtUtc { get; set; }
}
