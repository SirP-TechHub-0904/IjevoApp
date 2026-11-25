using Ijevo.Application.DTOs.Plaid;
using Ijevo.Application.Interfaces;
using Ijevo.Domain.Entities;
using Ijevo.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ijevo.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PlaidController : ControllerBase
{
    private readonly IPlaidService _plaidService;
    private readonly IjevoDbContext _dbContext;
    private readonly ILogger<PlaidController> _logger;

    public PlaidController(
        IPlaidService plaidService,
        IjevoDbContext dbContext,
        ILogger<PlaidController> logger)
    {
        _plaidService = plaidService;
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Generates a Plaid Link Token required by the mobile app (Flutter) to launch Plaid Link UI.
    /// </summary>
    [HttpPost("link-token")]
    public async Task<IActionResult> CreateLinkToken(
        [FromBody] CreateLinkTokenRequestDto request,
        [FromQuery] Guid? userId,
        CancellationToken cancellationToken)
    {
        // Use provided userId or fallback to a demo/default user ID
        var clientUserId = userId?.ToString() ?? "demo_user_ijevo";

        try
        {
            var result = await _plaidService.CreateLinkTokenAsync(
                clientUserId,
                request.RedirectUri,
                request.PaymentId,
                cancellationToken);

            return Ok(result);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to create Plaid link token");
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Plaid API error", details = ex.Message });
        }
    }

    /// <summary>
    /// Exchanges a public_token from the mobile app for a permanent access_token and saves the linked bank account.
    /// </summary>
    [HttpPost("exchange-public-token")]
    public async Task<IActionResult> ExchangePublicToken(
        [FromBody] ExchangePublicTokenRequestDto request,
        [FromQuery] Guid? userId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.PublicToken))
        {
            return BadRequest(new { error = "public_token is required." });
        }

        try
        {
            // 1. Exchange public token for access token and item ID
            var (itemId, accessToken) = await _plaidService.ExchangePublicTokenAsync(request.PublicToken, cancellationToken);

            // 2. Fetch the accounts under this item
            var accounts = await _plaidService.GetAccountsWithBalanceAsync(accessToken, cancellationToken: cancellationToken);

            // 3. Resolve or create user if needed
            User? targetUser = null;
            if (userId.HasValue)
            {
                targetUser = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId.Value, cancellationToken);
            }

            if (targetUser == null)
            {
                // Fallback to first user or demo user
                targetUser = await _dbContext.Users.FirstOrDefaultAsync(cancellationToken);
                if (targetUser == null)
                {
                    targetUser = new User
                    {
                        Id = userId ?? Guid.NewGuid(),
                        Email = "demo@ijevosend.com",
                        FirstName = "Ijevo",
                        LastName = "Customer",
                        PhoneNumber = "+447000000000"
                    };
                    _dbContext.Users.Add(targetUser);
                    await _dbContext.SaveChangesAsync(cancellationToken);
                }
            }

            // 4. Persist linked bank accounts in database
            var savedAccounts = new List<LinkedBankAccount>();
            foreach (var acc in accounts)
            {
                var existing = await _dbContext.LinkedBankAccounts.FirstOrDefaultAsync(
                    b => b.UserId == targetUser.Id && b.PlaidAccountId == acc.AccountId,
                    cancellationToken);

                if (existing != null)
                {
                    existing.PlaidAccessToken = accessToken;
                    existing.PlaidItemId = itemId;
                    existing.InstitutionId = request.InstitutionId;
                    existing.InstitutionName = request.InstitutionName ?? existing.InstitutionName;
                    existing.AccountName = acc.Name;
                    existing.AccountMask = acc.Mask;
                    existing.AccountType = acc.Type;
                    existing.AccountSubtype = acc.Subtype;
                    existing.Currency = acc.Currency;
                    existing.IsActive = true;
                    existing.LastVerifiedAtUtc = DateTime.UtcNow;
                    savedAccounts.Add(existing);
                }
                else
                {
                    var newAccount = new LinkedBankAccount
                    {
                        UserId = targetUser.Id,
                        PlaidItemId = itemId,
                        PlaidAccountId = acc.AccountId,
                        PlaidAccessToken = accessToken, // Automatically encrypted by DbContext converter
                        InstitutionId = request.InstitutionId,
                        InstitutionName = request.InstitutionName ?? "Bank Account",
                        AccountName = acc.Name,
                        AccountMask = acc.Mask,
                        AccountType = acc.Type,
                        AccountSubtype = acc.Subtype,
                        Currency = acc.Currency,
                        IsActive = true,
                        CreatedAtUtc = DateTime.UtcNow,
                        LastVerifiedAtUtc = DateTime.UtcNow
                    };
                    _dbContext.LinkedBankAccounts.Add(newAccount);
                    savedAccounts.Add(newAccount);
                }
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            return Ok(new ExchangePublicTokenResponseDto(itemId, accounts));
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to exchange Plaid public token");
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Plaid token exchange failed", details = ex.Message });
        }
    }

    /// <summary>
    /// Gets all active linked bank accounts for a user.
    /// </summary>
    [HttpGet("accounts")]
    public async Task<IActionResult> GetLinkedAccounts([FromQuery] Guid? userId, CancellationToken cancellationToken)
    {
        var query = _dbContext.LinkedBankAccounts.Where(b => b.IsActive);
        if (userId.HasValue)
        {
            query = query.Where(b => b.UserId == userId.Value);
        }

        var accounts = await query
            .Select(b => new
            {
                b.Id,
                b.UserId,
                b.InstitutionId,
                b.InstitutionName,
                b.AccountName,
                b.AccountMask,
                b.AccountType,
                b.AccountSubtype,
                b.Currency,
                b.CreatedAtUtc,
                b.LastVerifiedAtUtc
            })
            .ToListAsync(cancellationToken);

        return Ok(accounts);
    }

    /// <summary>
    /// Checks real-time available and current balance for a linked bank account.
    /// </summary>
    [HttpGet("accounts/{id:guid}/balance")]
    public async Task<IActionResult> GetAccountBalance(Guid id, CancellationToken cancellationToken)
    {
        var account = await _dbContext.LinkedBankAccounts.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (account == null)
        {
            return NotFound(new { error = "Linked bank account not found." });
        }

        try
        {
            var balances = await _plaidService.GetAccountsWithBalanceAsync(
                account.PlaidAccessToken,
                [account.PlaidAccountId],
                cancellationToken);

            var accountBalance = balances.FirstOrDefault(b => b.AccountId == account.PlaidAccountId);
            if (accountBalance == null)
            {
                return NotFound(new { error = "Balance details not available for this account." });
            }

            return Ok(accountBalance);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch balance for account {AccountId}", id);
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Failed to query Plaid balance", details = ex.Message });
        }
    }

    /// <summary>
    /// Verifies if the linked bank account has sufficient funds for a transfer before initiating payment.
    /// </summary>
    [HttpGet("accounts/{id:guid}/verify-funds")]
    public async Task<IActionResult> VerifyFunds(
        Guid id,
        [FromQuery] decimal requiredAmount,
        CancellationToken cancellationToken)
    {
        var account = await _dbContext.LinkedBankAccounts.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (account == null)
        {
            return NotFound(new { error = "Linked bank account not found." });
        }

        try
        {
            var result = await _plaidService.VerifySufficientFundsAsync(
                account.PlaidAccessToken,
                account.PlaidAccountId,
                requiredAmount,
                cancellationToken);

            return Ok(result);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to verify funds for account {AccountId}", id);
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Failed to verify funds", details = ex.Message });
        }
    }

    /// <summary>
    /// Creates a payment recipient in the UK for Open Banking payment initiation.
    /// </summary>
    [HttpPost("payments/recipients")]
    public async Task<IActionResult> CreatePaymentRecipient(
        [FromBody] CreatePaymentRecipientRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _plaidService.CreatePaymentRecipientAsync(request, cancellationToken);
            return Ok(response);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to create payment recipient");
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Recipient creation failed", details = ex.Message });
        }
    }

    /// <summary>
    /// Initiates an Open Banking instant payment (UK Faster Payments).
    /// </summary>
    [HttpPost("payments/initiate")]
    public async Task<IActionResult> InitiatePayment(
        [FromBody] CreatePaymentRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _plaidService.CreatePaymentAsync(request, cancellationToken);
            return Ok(response);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to initiate payment");
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Payment initiation failed", details = ex.Message });
        }
    }

    /// <summary>
    /// Gets the current status of a Plaid Open Banking payment.
    /// </summary>
    [HttpGet("payments/{paymentId}/status")]
    public async Task<IActionResult> GetPaymentStatus(string paymentId, CancellationToken cancellationToken)
    {
        try
        {
            var status = await _plaidService.GetPaymentStatusAsync(paymentId, cancellationToken);
            return Ok(new { paymentId, status });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to get payment status for {PaymentId}", paymentId);
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "Status query failed", details = ex.Message });
        }
    }
}
