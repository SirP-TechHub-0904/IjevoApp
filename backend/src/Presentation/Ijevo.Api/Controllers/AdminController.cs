using Ijevo.Application.DTOs.Admin;
using Ijevo.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ijevo.Api.Controllers;

[Authorize(Roles = "Admin,SuperAdmin")]
[ApiController]
[Route("api/[controller]")]
public class AdminController : ControllerBase
{
    private readonly IAdminService _adminService;

    public AdminController(IAdminService adminService)
    {
        _adminService = adminService;
    }

    /// <summary>
    /// Executive KPI analytics summary (Total volume, count, success rate, today's metrics, corridors).
    /// </summary>
    [HttpGet("analytics/summary")]
    public async Task<IActionResult> GetAnalytics(CancellationToken cancellationToken)
    {
        var summary = await _adminService.GetAnalyticsSummaryAsync(cancellationToken);
        return Ok(summary);
    }

    /// <summary>
    /// Global list of registered users / senders.
    /// </summary>
    [HttpGet("users")]
    public async Task<IActionResult> GetUsers(CancellationToken cancellationToken)
    {
        var users = await _adminService.GetAllUsersAsync(cancellationToken);
        return Ok(users);
    }

    /// <summary>
    /// KYC Compliance verification queue (Pending & Unverified senders).
    /// </summary>
    [HttpGet("kyc/queue")]
    public async Task<IActionResult> GetKycQueue(CancellationToken cancellationToken)
    {
        var queue = await _adminService.GetKycQueueAsync(cancellationToken);
        return Ok(queue);
    }

    /// <summary>
    /// Review and update a user's KYC compliance status (Verified or Rejected).
    /// </summary>
    [HttpPost("kyc/{userId:guid}/review")]
    public async Task<IActionResult> ReviewKyc(Guid userId, [FromBody] AdminKycReviewRequestDto request, CancellationToken cancellationToken)
    {
        var success = await _adminService.ReviewKycAsync(userId, request, cancellationToken);
        if (!success) return BadRequest(new { message = "Invalid KYC status or user not found." });

        return Ok(new { message = $"User KYC status successfully updated to {request.Status}." });
    }

    /// <summary>
    /// Global Ijevo Send transfer history across all customers.
    /// </summary>
    [HttpGet("transfers")]
    public async Task<IActionResult> GetTransfers([FromQuery] string? status, CancellationToken cancellationToken)
    {
        var transfers = await _adminService.GetAllTransfersAsync(status, cancellationToken);
        return Ok(transfers);
    }

    /// <summary>
    /// Lock or unlock a sender's account.
    /// </summary>
    [HttpPost("users/{userId:guid}/lockout")]
    public async Task<IActionResult> SetLockout(Guid userId, [FromQuery] bool lockout, CancellationToken cancellationToken)
    {
        var success = await _adminService.SetUserLockoutAsync(userId, lockout, cancellationToken);
        if (!success) return NotFound(new { message = "User not found." });

        return Ok(new { message = lockout ? "User account has been locked." : "User lockout has been cleared." });
    }

    /// <summary>
    /// Fully unlocks and restores a locked or suspended customer account.
    /// Resets all lockout and failure counters.
    /// </summary>
    [HttpPost("users/{userId:guid}/unlock")]
    public async Task<IActionResult> UnlockUser(Guid userId, CancellationToken cancellationToken)
    {
        var success = await _adminService.UnlockUserAsync(userId, cancellationToken);
        if (!success) return NotFound(new { message = "User not found." });

        return Ok(new { message = "User account has been successfully unlocked and restored." });
    }

    /// <summary>
    /// Security audit feed of all login attempts (successes, brute-force failures, lockouts, suspensions).
    /// </summary>
    [HttpGet("login-attempts")]
    public async Task<IActionResult> GetLoginAttempts(
        [FromQuery] string? email,
        [FromQuery] bool? isSuccess,
        [FromQuery] int take = 100,
        CancellationToken cancellationToken = default)
    {
        var attempts = await _adminService.GetLoginAttemptsAsync(email, isSuccess, take, cancellationToken);
        return Ok(attempts);
    }

    /// <summary>
    /// Audit trail of data modifications and system events.
    /// </summary>
    [HttpGet("audit-logs")]
    public async Task<IActionResult> GetAuditLogs([FromQuery] string? entityName, CancellationToken cancellationToken)
    {
        var logs = await _adminService.GetAuditLogsAsync(entityName, cancellationToken);
        return Ok(logs);
    }

    /// <summary>
    /// Promotes or demotes a user's role (User, Admin, SuperAdmin).
    /// Restricted to SuperAdmin only.
    /// </summary>
    [Authorize(Roles = "SuperAdmin")]
    [HttpPost("users/{userId:guid}/role")]
    public async Task<IActionResult> SetUserRole(Guid userId, [FromQuery] string role, CancellationToken cancellationToken)
    {
        var success = await _adminService.SetUserRoleAsync(userId, role, cancellationToken);
        if (!success)
            return BadRequest(new { message = "Invalid role or user not found. Allowed roles: User, Admin, SuperAdmin." });

        return Ok(new { message = $"User role successfully updated to {role}." });
    }
}
