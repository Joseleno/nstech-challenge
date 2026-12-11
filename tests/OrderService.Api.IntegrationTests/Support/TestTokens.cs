using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace OrderService.Api.IntegrationTests.Support;

internal static class TestTokens
{
    public static string Create(
        Guid subject,
        string role,
        DateTimeOffset? expiresAt = null,
        string signingKey = ApiFactory.JwtSigningKey,
        string algorithm = SecurityAlgorithms.HmacSha256,
        string issuer = ApiFactory.JwtIssuer,
        string audience = ApiFactory.JwtAudience)
    {
        var descriptor = Describe(subject, role, expiresAt, issuer, audience);
        descriptor.SigningCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            algorithm);

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    // A token with alg "none", which anyone can forge.
    public static string CreateUnsigned(Guid subject, string role) =>
        new JsonWebTokenHandler().CreateToken(Describe(subject, role, expiresAt: null, ApiFactory.JwtIssuer, ApiFactory.JwtAudience));

    private static SecurityTokenDescriptor Describe(Guid subject, string role, DateTimeOffset? expiresAt, string issuer, string audience)
    {
        var expires = expiresAt ?? DateTimeOffset.UtcNow.AddMinutes(60);
        var issuedAt = expires.AddMinutes(-60);

        return new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = issuedAt.UtcDateTime,
            NotBefore = issuedAt.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = subject.ToString(),
                ["role"] = role,
            },
        };
    }
}
