using System.Security.Claims;
using Ijevo.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ijevo.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly IAuthService _authService;

    public UsersController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Get currently authenticated user's profile and KYC status.
    /// </summary>
    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentUserProfile(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value 
            ?? User.FindFirst("sub")?.Value;

        if (!Guid.TryParse(userIdClaim, out var userId))
            return Unauthorized(new { message = "Invalid user identity claims." });

        var profile = await _authService.GetUserProfileAsync(userId, cancellationToken);
        if (profile == null)
            return NotFound(new { message = "User not found." });

        return Ok(profile);
    }

    /// <summary>
    /// Closes and anonymizes the user account (Fintech Soft Delete).
    /// </summary>
    [HttpDelete("me")]
    public async Task<IActionResult> DeleteAccount([FromQuery] string? reason, CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value 
            ?? User.FindFirst("sub")?.Value;

        if (!Guid.TryParse(userIdClaim, out var userId))
            return Unauthorized(new { message = "Invalid user identity claims." });

        var (success, message) = await _authService.DeleteAccountAsync(userId, reason, cancellationToken);
        if (!success)
            return BadRequest(new { message });

        return Ok(new { message });
    }
}
