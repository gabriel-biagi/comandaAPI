using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace comandaAPI.Services.Interfaces;

public interface ITokenService
{
    JwtSecurityToken GenerateAccessToken(IEnumerable<Claim> claims, IConfiguration config);
    string GenerateRefreshToken();
    string HashRefreshToken(string refreshToken);
    ClaimsPrincipal GetPrincipalFromExpiredToken(string token, IConfiguration config);
}