using System.Security.Claims;
using Ijevo.Application.DTOs.Wallets;
using Ijevo.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ijevo.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class WalletsController : ControllerBase
{
    private readonly IWalletService _walletService;

    public WalletsController(IWalletService walletService)
    {
        _walletService = walletService;
    }

    private Guid GetUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : Guid.Empty;
    }

    /// <summary>
    /// Gets all active multi-currency wallets for the logged-in user.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetWallets(CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var wallets = await _walletService.GetUserWalletsAsync(userId, cancellationToken);
        return Ok(wallets);
    }

    /// <summary>
    /// Gets a single wallet by currency (e.g. GBP, NGN).
    /// </summary>
    [HttpGet("{currency}")]
    public async Task<IActionResult> GetWalletByCurrency(string currency, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var wallet = await _walletService.GetWalletByCurrencyAsync(userId, currency, cancellationToken);
        if (wallet == null) return NotFound(new { message = $"Wallet for {currency} not found." });

        return Ok(wallet);
    }

    /// <summary>
    /// Creates or activates a new currency wallet (e.g. USD, EUR, KES).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateWallet([FromQuery] string currency, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var wallet = await _walletService.CreateWalletAsync(userId, currency, cancellationToken);
        return Ok(wallet);
    }

    /// <summary>
    /// Top-up / deposit funds into the user's wallet.
    /// </summary>
    [HttpPost("deposit")]
    public async Task<IActionResult> Deposit([FromBody] DepositRequestDto request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        try
        {
            var wallet = await _walletService.DepositAsync(userId, request, cancellationToken);
            return Ok(wallet);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Convert funds between wallets (e.g. GBP to NGN) at guaranteed live exchange rate.
    /// </summary>
    [HttpPost("convert")]
    public async Task<IActionResult> ConvertCurrency([FromBody] ConvertCurrencyRequestDto request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        try
        {
            var result = await _walletService.ConvertCurrencyAsync(userId, request, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Gets transaction history for user's wallets.
    /// </summary>
    [HttpGet("transactions")]
    public async Task<IActionResult> GetTransactions([FromQuery] Guid? walletId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var txns = await _walletService.GetWalletTransactionsAsync(userId, walletId, cancellationToken);
        return Ok(txns);
    }
}
