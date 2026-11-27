using System.Security.Claims;
using Ijevo.Application.DTOs.Referrals;
using Ijevo.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ijevo.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReferralsController : ControllerBase
{
    private readonly IReferralService _referralService;
    private readonly ILogger<ReferralsController> _logger;

    public ReferralsController(
        IReferralService referralService,
        ILogger<ReferralsController> logger)
    {
        _referralService = referralService;
        _logger = logger;
    }

    /// <summary>
    /// Gets the authenticated user's referral dashboard (code, total earnings, friends joined & rewarded).
    /// Used by Mobile App (Tab 3: Refer & Earn) and Web Portal.
    /// </summary>
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(ReferralDashboardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMyReferralDashboard(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value;

        if (!Guid.TryParse(userIdClaim, out var userId))
            return Unauthorized(new { message = "Invalid user identity claims." });

        try
        {
            var dashboard = await _referralService.GetUserReferralDashboardAsync(userId, cancellationToken);
            return Ok(dashboard);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Validates a referral / promo code before registration.
    /// Allows the signup form to show instant feedback and referrer name.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("validate/{code}")]
    [ProducesResponseType(typeof(ValidateReferralCodeResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ValidateReferralCode(string code, CancellationToken cancellationToken)
    {
        var result = await _referralService.ValidateReferralCodeAsync(code, cancellationToken);
        return Ok(result);
    }
}
