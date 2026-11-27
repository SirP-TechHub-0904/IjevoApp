using System.Security.Claims;
using Ijevo.Application.DTOs.Recipients;
using Ijevo.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ijevo.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class RecipientsController : ControllerBase
{
    private readonly IRecipientService _recipientService;

    public RecipientsController(IRecipientService recipientService)
    {
        _recipientService = recipientService;
    }

    private Guid GetUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : Guid.Empty;
    }

    /// <summary>
    /// Lists all saved bank and mobile money recipients for the user.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetRecipients(CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var recipients = await _recipientService.GetUserRecipientsAsync(userId, cancellationToken);
        return Ok(recipients);
    }

    /// <summary>
    /// Gets a single recipient by ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetRecipient(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var recipient = await _recipientService.GetRecipientByIdAsync(userId, id, cancellationToken);
        if (recipient == null) return NotFound(new { message = "Recipient not found." });

        return Ok(recipient);
    }

    /// <summary>
    /// Saves a new payout recipient (bank account or mobile money).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateRecipient([FromBody] CreateRecipientRequestDto request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        try
        {
            var recipient = await _recipientService.CreateRecipientAsync(userId, request, cancellationToken);
            return CreatedAtAction(nameof(GetRecipient), new { id = recipient.Id }, recipient);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Deletes a recipient from the user's address book.
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteRecipient(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var success = await _recipientService.DeleteRecipientAsync(userId, id, cancellationToken);
        if (!success) return NotFound(new { message = "Recipient not found." });

        return Ok(new { message = "Recipient successfully deleted." });
    }

    /// <summary>
    /// Returns supported commercial banks and mobile money institutions by country (e.g. NG, KE, GH).
    /// </summary>
    [AllowAnonymous]
    [HttpGet("banks")]
    public async Task<IActionResult> GetBanks([FromQuery] string country = "NG", CancellationToken cancellationToken = default)
    {
        var banks = await _recipientService.GetSupportedBanksAsync(country, cancellationToken);
        return Ok(banks);
    }
}
