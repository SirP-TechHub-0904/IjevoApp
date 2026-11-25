namespace Ijevo.Infrastructure.Plaid.Configuration;

public class PlaidOptions
{
    public const string SectionName = "Plaid";

    public string ClientId { get; set; } = string.Empty;
    public string Secret { get; set; } = string.Empty;
    public string Environment { get; set; } = "sandbox"; // sandbox | development | production
    public string ClientName { get; set; } = "Ijevo Technologies";
    public List<string> CountryCodes { get; set; } = ["GB", "US", "CA", "IE", "FR", "ES", "NL", "DE", "IT", "BE", "PT"];
    public List<string> Products { get; set; } = ["auth"];
    public string? RedirectUri { get; set; }

    public string BaseUrl => Environment.ToLowerInvariant() switch
    {
        "production" => "https://production.plaid.com",
        "development" => "https://development.plaid.com",
        _ => "https://sandbox.plaid.com"
    };
}
