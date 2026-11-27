using System.Security.Claims;
using Ijevo.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ijevo.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class TransactionsController : ControllerBase
{
    private readonly IWalletService _walletService;

    public TransactionsController(IWalletService walletService)
    {
        _walletService = walletService;
    }

    private Guid GetUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : Guid.Empty;
    }

    /// <summary>
    /// Returns activity feed and ledger transaction history for user's account.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetActivity([FromQuery] Guid? walletId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var history = await _walletService.GetWalletTransactionsAsync(userId, walletId, cancellationToken);
        return Ok(history);
    }
}
