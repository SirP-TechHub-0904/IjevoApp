using System.Security.Claims;

namespace Ijevo.Shared.Security;

public interface ITokenService
{
    string GenerateAccessToken(Guid userId, string email, string role, string fullName);
    string GenerateRefreshToken();
    ClaimsPrincipal? GetPrincipalFromExpiredToken(string token);
}
