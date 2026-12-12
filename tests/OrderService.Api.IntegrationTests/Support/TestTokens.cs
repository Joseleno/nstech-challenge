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
        string audience = ApiFactory.JwtAudience) =>
        Sign(Describe(ClaimsOf(subject.ToString(), [role]), expiresAt, issuer, audience), signingKey, algorithm);

    // Signed with the API's key, so only the subject and the roles can make it invalid.
    public static string CreateWithClaims(string? subject, string[] roles) =>
        Sign(
            Describe(ClaimsOf(subject, roles), expiresAt: null, ApiFactory.JwtIssuer, ApiFactory.JwtAudience),
            ApiFactory.JwtSigningKey,
            SecurityAlgorithms.HmacSha256);

    // A token with alg "none", which anyone can forge.
    public static string CreateUnsigned(Guid subject, string role) =>
        new JsonWebTokenHandler().CreateToken(
            Describe(ClaimsOf(subject.ToString(), [role]), expiresAt: null, ApiFactory.JwtIssuer, ApiFactory.JwtAudience));

    private static string Sign(SecurityTokenDescriptor descriptor, string signingKey, string algorithm)
    {
        descriptor.SigningCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            algorithm);

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    // One role is written as a single value, like the API's own tokens; more than one, as a JSON array.
    private static Dictionary<string, object> ClaimsOf(string? subject, string[] roles)
    {
        var claims = new Dictionary<string, object>();

        if (subject is not null)
        {
            claims[JwtRegisteredClaimNames.Sub] = subject;
        }

        if (roles is [var role])
        {
            claims["role"] = role;
        }
        else if (roles.Length > 1)
        {
            claims["role"] = roles;
        }

        return claims;
    }

    private static SecurityTokenDescriptor Describe(
        Dictionary<string, object> claims,
        DateTimeOffset? expiresAt,
        string issuer,
        string audience)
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
            Claims = claims,
        };
    }
}
