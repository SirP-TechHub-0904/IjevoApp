using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ijevo.Application.DTOs.Plaid;
using Ijevo.Application.Interfaces;
using Ijevo.Infrastructure.Plaid.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ijevo.Infrastructure.Plaid.Services;

public class PlaidService : IPlaidService
{
    private readonly HttpClient _httpClient;
    private readonly PlaidOptions _options;
    private readonly ILogger<PlaidService> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    public PlaidService(
        HttpClient httpClient,
        IOptions<PlaidOptions> options,
        ILogger<PlaidService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
        _httpClient.BaseAddress = new Uri(_options.BaseUrl);

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
    }

    public async Task<CreateLinkTokenResponseDto> CreateLinkTokenAsync(
        string userId,
        string? redirectUri = null,
        string? paymentId = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Creating Plaid link token for User: {UserId}", userId);

        var requestBody = new Dictionary<string, object?>
        {
            ["client_id"] = _options.ClientId,
            ["secret"] = _options.Secret,
            ["client_name"] = _options.ClientName,
            ["country_codes"] = _options.CountryCodes,
            ["language"] = "en",
            ["user"] = new Dictionary<string, string> { ["client_user_id"] = userId },
            ["products"] = _options.Products
        };

        var uriToUse = redirectUri ?? _options.RedirectUri;
        if (!string.IsNullOrWhiteSpace(uriToUse))
        {
            requestBody["redirect_uri"] = uriToUse;
        }

        if (!string.IsNullOrWhiteSpace(paymentId))
        {
            requestBody["payment_initiation"] = new Dictionary<string, string> { ["payment_id"] = paymentId };
        }

        var response = await _httpClient.PostAsJsonAsync("/link/token/create", requestBody, _jsonOptions, cancellationToken);
        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Plaid /link/token/create failed. Status: {StatusCode}, Response: {Response}", response.StatusCode, responseContent);
            throw new HttpRequestException($"Plaid link token creation failed ({response.StatusCode}): {responseContent}");
        }

        using var doc = JsonDocument.Parse(responseContent);
        var root = doc.RootElement;

        var linkToken = root.GetProperty("link_token").GetString() ?? string.Empty;
        var expiration = root.GetProperty("expiration").GetDateTime();
        var requestId = root.GetProperty("request_id").GetString() ?? string.Empty;

        return new CreateLinkTokenResponseDto(linkToken, expiration, requestId);
    }

    public async Task<(string ItemId, string AccessToken)> ExchangePublicTokenAsync(
        string publicToken,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Exchanging Plaid public token for permanent access token");

        var requestBody = new Dictionary<string, string>
        {
            ["client_id"] = _options.ClientId,
            ["secret"] = _options.Secret,
            ["public_token"] = publicToken
        };

        var response = await _httpClient.PostAsJsonAsync("/item/public_token/exchange", requestBody, _jsonOptions, cancellationToken);
        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Plaid public token exchange failed. Status: {StatusCode}, Response: {Response}", response.StatusCode, responseContent);
            throw new HttpRequestException($"Plaid token exchange failed ({response.StatusCode}): {responseContent}");
        }

        using var doc = JsonDocument.Parse(responseContent);
        var root = doc.RootElement;

        var accessToken = root.GetProperty("access_token").GetString() ?? string.Empty;
        var itemId = root.GetProperty("item_id").GetString() ?? string.Empty;

        return (itemId, accessToken);
    }

    public async Task<List<PlaidAccountDetailsDto>> GetAccountsWithBalanceAsync(
        string accessToken,
        List<string>? accountIds = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Fetching Plaid accounts and balances");

        var requestBody = new Dictionary<string, object?>
        {
            ["client_id"] = _options.ClientId,
            ["secret"] = _options.Secret,
            ["access_token"] = accessToken
        };

        if (accountIds != null && accountIds.Count > 0)
        {
            requestBody["options"] = new Dictionary<string, object> { ["account_ids"] = accountIds };
        }

        var response = await _httpClient.PostAsJsonAsync("/accounts/balance/get", requestBody, _jsonOptions, cancellationToken);
        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Plaid /accounts/balance/get failed. Status: {StatusCode}, Response: {Response}", response.StatusCode, responseContent);
            throw new HttpRequestException($"Plaid balance query failed ({response.StatusCode}): {responseContent}");
        }

        using var doc = JsonDocument.Parse(responseContent);
        var root = doc.RootElement;
        var accountsList = new List<PlaidAccountDetailsDto>();

        if (root.TryGetProperty("accounts", out var accountsElem) && accountsElem.ValueKind == JsonValueKind.Array)
        {
            foreach (var acc in accountsElem.EnumerateArray())
            {
                var id = acc.GetProperty("account_id").GetString() ?? string.Empty;
                var name = acc.GetProperty("name").GetString() ?? string.Empty;
                var mask = acc.TryGetProperty("mask", out var m) ? m.GetString() : null;
                var type = acc.TryGetProperty("type", out var t) ? t.GetString() : null;
                var subtype = acc.TryGetProperty("subtype", out var st) ? st.GetString() : null;

                decimal? available = null;
                decimal? current = null;
                string currency = "GBP";

                if (acc.TryGetProperty("balances", out var bal))
                {
                    if (bal.TryGetProperty("available", out var a) && a.ValueKind == JsonValueKind.Number)
                        available = a.GetDecimal();
                    if (bal.TryGetProperty("current", out var c) && c.ValueKind == JsonValueKind.Number)
                        current = c.GetDecimal();
                    if (bal.TryGetProperty("iso_currency_code", out var curr) && curr.ValueKind == JsonValueKind.String)
                        currency = curr.GetString() ?? "GBP";
                }

                accountsList.Add(new PlaidAccountDetailsDto(id, name, mask, type, subtype, currency, available, current));
            }
        }

        return accountsList;
    }

    public async Task<PlaidBalanceCheckResultDto> VerifySufficientFundsAsync(
        string accessToken,
        string accountId,
        decimal requiredAmount,
        CancellationToken cancellationToken = default)
    {
        var accounts = await GetAccountsWithBalanceAsync(accessToken, [accountId], cancellationToken);
        var account = accounts.FirstOrDefault(a => a.AccountId == accountId)
            ?? throw new InvalidOperationException($"Plaid account with ID '{accountId}' not found.");

        var usableBalance = account.AvailableBalance ?? account.CurrentBalance ?? 0m;
        var hasFunds = usableBalance >= requiredAmount;

        return new PlaidBalanceCheckResultDto(
            account.AccountId,
            account.Name,
            account.AvailableBalance,
            account.CurrentBalance,
            account.Currency,
            hasFunds
        );
    }

    public async Task<CreatePaymentRecipientResponseDto> CreatePaymentRecipientAsync(
        CreatePaymentRecipientRequestDto request,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Creating Plaid UK payment recipient for: {Name}", request.Name);

        var requestBody = new Dictionary<string, object?>
        {
            ["client_id"] = _options.ClientId,
            ["secret"] = _options.Secret,
            ["name"] = request.Name
        };

        if (!string.IsNullOrWhiteSpace(request.Iban))
        {
            requestBody["iban"] = request.Iban;
        }
        else if (!string.IsNullOrWhiteSpace(request.Bban))
        {
            requestBody["bban"] = request.Bban;
        }
        else if (!string.IsNullOrWhiteSpace(request.SortCode) && !string.IsNullOrWhiteSpace(request.AccountNumber))
        {
            requestBody["bban"] = $"{request.SortCode.Replace("-", "").Trim()}{request.AccountNumber.Trim()}";
        }

        var response = await _httpClient.PostAsJsonAsync("/payment_initiation/recipient/create", requestBody, _jsonOptions, cancellationToken);
        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Plaid recipient creation failed: {Response}", responseContent);
            throw new HttpRequestException($"Plaid recipient creation failed: {responseContent}");
        }

        using var doc = JsonDocument.Parse(responseContent);
        var root = doc.RootElement;
        var recipientId = root.GetProperty("recipient_id").GetString() ?? string.Empty;
        var requestId = root.GetProperty("request_id").GetString() ?? string.Empty;

        return new CreatePaymentRecipientResponseDto(recipientId, requestId);
    }

    public async Task<CreatePaymentResponseDto> CreatePaymentAsync(
        CreatePaymentRequestDto request,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Creating Plaid payment. Ref: {Reference}, Amount: {Amount} {Currency}", request.Reference, request.Amount, request.Currency);

        var requestBody = new Dictionary<string, object?>
        {
            ["client_id"] = _options.ClientId,
            ["secret"] = _options.Secret,
            ["recipient_id"] = request.RecipientId,
            ["reference"] = request.Reference,
            ["amount"] = new Dictionary<string, object>
            {
                ["currency"] = request.Currency,
                ["value"] = request.Amount
            }
        };

        var response = await _httpClient.PostAsJsonAsync("/payment_initiation/payment/create", requestBody, _jsonOptions, cancellationToken);
        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Plaid payment initiation failed: {Response}", responseContent);
            throw new HttpRequestException($"Plaid payment creation failed: {responseContent}");
        }

        using var doc = JsonDocument.Parse(responseContent);
        var root = doc.RootElement;
        var paymentId = root.GetProperty("payment_id").GetString() ?? string.Empty;
        var status = root.GetProperty("status").GetString() ?? "INPUT_NEEDED";

        return new CreatePaymentResponseDto(
            paymentId,
            status,
            request.Reference,
            request.Amount,
            request.Currency,
            DateTime.UtcNow
        );
    }

    public async Task<string> GetPaymentStatusAsync(
        string paymentId,
        CancellationToken cancellationToken = default)
    {
        var requestBody = new Dictionary<string, string>
        {
            ["client_id"] = _options.ClientId,
            ["secret"] = _options.Secret,
            ["payment_id"] = paymentId
        };

        var response = await _httpClient.PostAsJsonAsync("/payment_initiation/payment/get", requestBody, _jsonOptions, cancellationToken);
        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Plaid payment status query failed: {Response}", responseContent);
            throw new HttpRequestException($"Plaid payment query failed: {responseContent}");
        }

        using var doc = JsonDocument.Parse(responseContent);
        return doc.RootElement.GetProperty("status").GetString() ?? "UNKNOWN";
    }
}
