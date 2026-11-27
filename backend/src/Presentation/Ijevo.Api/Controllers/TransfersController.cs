using System.Security.Claims;
using Ijevo.Application.DTOs.Transfers;
using Ijevo.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ijevo.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class TransfersController : ControllerBase
{
    private readonly ITransferService _transferService;

    public TransfersController(ITransferService transferService)
    {
        _transferService = transferService;
    }

    private Guid GetUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : Guid.Empty;
    }

    /// <summary>
    /// Create and initiate a new international money transfer.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateTransfer([FromBody] CreateTransferRequestDto request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        try
        {
            var transfer = await _transferService.CreateTransferAsync(userId, request, cancellationToken);
            return Ok(transfer);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Get all money transfers for the logged-in user.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetTransfers(CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var transfers = await _transferService.GetUserTransfersAsync(userId, cancellationToken);
        return Ok(transfers);
    }

    /// <summary>
    /// Get details of a specific transfer by ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetTransfer(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var transfer = await _transferService.GetTransferByIdAsync(userId, id, cancellationToken);
        if (transfer == null) return NotFound(new { message = "Transfer not found." });

        return Ok(transfer);
    }
}
