using Microsoft.AspNetCore.Mvc;

namespace Ijevo.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LegalController : ControllerBase
{
    /// <summary>
    /// Returns current version and publication date of legal documents.
    /// </summary>
    [HttpGet("meta")]
    public IActionResult GetLegalMetadata()
    {
        return Ok(new
        {
            companyName = "Ijevo Technologies Ltd",
            companyNumber = "14298192",
            jurisdiction = "United Kingdom",
            version = "2.4",
            lastUpdated = "2026-11-25T00:00:00Z",
            documents = new[]
            {
                new { slug = "terms", title = "User Agreement & Terms of Service", url = "https://ijevosend.com/terms" },
                new { slug = "privacy", title = "Privacy Policy & GDPR Compliance", url = "https://ijevosend.com/privacy" },
                new { slug = "cookies", title = "Cookie & Tracking Policy", url = "https://ijevosend.com/cookies" }
            }
        });
    }

    /// <summary>
    /// Returns live legal policy content by slug.
    /// </summary>
    [HttpGet("{slug}")]
    public IActionResult GetLegalContent(string slug)
    {
        var normalized = slug.ToLowerInvariant().Trim();

        return normalized switch
        {
            "terms" => Ok(new
            {
                slug = "terms",
                title = "User Agreement & Terms of Service",
                version = "2.4",
                effectiveDate = "November 2026",
                content = "This User Agreement governs your access to and use of the Ijevo mobile application, website, multi-currency wallets, and international payment services provided by Ijevo Technologies Ltd. All client funds are safeguarded at Tier-1 UK financial institutions."
            }),
            "privacy" => Ok(new
            {
                slug = "privacy",
                title = "Privacy Policy & GDPR Compliance",
                version = "2.4",
                effectiveDate = "November 2026",
                content = "Ijevo Technologies Ltd processes personal data in accordance with the UK General Data Protection Regulation (UK GDPR). Personal financial records and identity documents are encrypted at rest with AES-256."
            }),
            "cookies" => Ok(new
            {
                slug = "cookies",
                title = "Cookie & Tracking Policy",
                version = "2.4",
                effectiveDate = "November 2026",
                content = "Ijevo Technologies Ltd uses essential authentication cookies and performance telemetry to guarantee security and session integrity."
            }),
            _ => NotFound(new { message = "Legal document not found." })
        };
    }
}
