using System.Security.Claims;
using Ijevo.Application.DTOs.Pin;
using Ijevo.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ijevo.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/users/me/pin")]
public class PinController : ControllerBase
{
    private readonly IPinService _pinService;
    private readonly ILogger<PinController> _logger;

    public PinController(
        IPinService pinService,
        ILogger<PinController> logger)
    {
        _pinService = pinService;
        _logger = logger;
    }

    private bool TryGetUserId(out Guid userId)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value;

        return Guid.TryParse(userIdClaim, out userId);
    }

    /// <summary>
    /// Check if the user has a transaction PIN configured and their current lockout status.
    /// </summary>
    [HttpGet("status")]
    [ProducesResponseType(typeof(PinStatusDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized(new { message = "Invalid user identity claims." });

        var status = await _pinService.GetPinStatusAsync(userId, cancellationToken);
        return Ok(status);
    }

    /// <summary>
    /// Set a 4-digit transaction PIN for wallet transfers and sensitive payouts.
    /// </summary>
    [HttpPost("set")]
    public async Task<IActionResult> SetPin([FromBody] SetPinRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized(new { message = "Invalid user identity claims." });

        var (success, message) = await _pinService.SetPinAsync(userId, request, cancellationToken);
        if (!success)
            return BadRequest(new { message });

        return Ok(new { success = true, message });
    }

    /// <summary>
    /// Change transaction PIN by verifying the current PIN and providing a new 4-digit PIN.
    /// </summary>
    [HttpPost("change")]
    public async Task<IActionResult> ChangePin([FromBody] ChangePinRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized(new { message = "Invalid user identity claims." });

        var (success, message) = await _pinService.ChangePinAsync(userId, request, cancellationToken);
        if (!success)
            return BadRequest(new { message });

        return Ok(new { success = true, message });
    }

    /// <summary>
    /// Verify the transaction PIN (used by mobile when confirming high-value operations or FaceID fallback).
    /// </summary>
    [HttpPost("verify")]
    [ProducesResponseType(typeof(VerifyPinResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> VerifyPin([FromBody] VerifyPinRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized(new { message = "Invalid user identity claims." });

        var result = await _pinService.VerifyPinAsync(userId, request.Pin, cancellationToken);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    /// <summary>
    /// Request an email OTP code to reset a forgotten or locked transaction PIN.
    /// </summary>
    [HttpPost("reset/request")]
    public async Task<IActionResult> RequestPinReset(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized(new { message = "Invalid user identity claims." });

        var (success, message) = await _pinService.RequestPinResetOtpAsync(userId, cancellationToken);
        return Ok(new { success, message });
    }

    /// <summary>
    /// Confirm PIN reset using the 6-digit email OTP and choose a new 4-digit PIN.
    /// </summary>
    [HttpPost("reset/confirm")]
    public async Task<IActionResult> ConfirmPinReset([FromBody] ConfirmPinResetDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized(new { message = "Invalid user identity claims." });

        var (success, message) = await _pinService.ConfirmPinResetAsync(userId, request, cancellationToken);
        if (!success)
            return BadRequest(new { message });

        return Ok(new { success = true, message });
    }
}
