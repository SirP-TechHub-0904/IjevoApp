using Ijevo.Application.DTOs.Transfers;
using Ijevo.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Ijevo.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class QuotesController : ControllerBase
{
    private readonly ITransferService _transferService;

    public QuotesController(ITransferService transferService)
    {
        _transferService = transferService;
    }

    /// <summary>
    /// Calculate guaranteed real-time FX exchange rate quote (15-min lock).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateQuote([FromBody] QuoteRequestDto request, CancellationToken cancellationToken)
    {
        try
        {
            var quote = await _transferService.CreateQuoteAsync(request, cancellationToken);
            return Ok(quote);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Gets quote details and checks expiration.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetQuote(Guid id, CancellationToken cancellationToken)
    {
        var quote = await _transferService.GetQuoteByIdAsync(id, cancellationToken);
        if (quote == null) return NotFound(new { message = "Quote not found." });

        return Ok(quote);
    }
}
