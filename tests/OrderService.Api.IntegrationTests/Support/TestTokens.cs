using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace OrderService.Api.IntegrationTests.Support;

internal static class TestTokens
{
    public static string Create(Guid subject, string role, DateTimeOffset? expiresAt = null, string signingKey = ApiFactory.JwtSigningKey)
    {
        var expires = expiresAt ?? DateTimeOffset.UtcNow.AddMinutes(60);
        var issuedAt = expires.AddMinutes(-60);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = ApiFactory.JwtIssuer,
            Audience = ApiFactory.JwtAudience,
            IssuedAt = issuedAt.UtcDateTime,
            NotBefore = issuedAt.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = subject.ToString(),
                ["role"] = role,
            },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                SecurityAlgorithms.HmacSha256),
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
