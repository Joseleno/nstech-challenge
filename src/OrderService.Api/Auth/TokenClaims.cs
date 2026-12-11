using Microsoft.IdentityModel.JsonWebTokens;

namespace OrderService.Api.Auth;

internal static class TokenClaims
{
    public const string Subject = JwtRegisteredClaimNames.Sub;

    public const string Role = "role";
}
