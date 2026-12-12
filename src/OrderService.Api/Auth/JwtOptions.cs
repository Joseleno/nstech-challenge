using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace OrderService.Api.Auth;

internal sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public const int MinimumSigningKeyBytes = 32;

    // The default of docker-compose.yml, published with the repository so the demo runs with one command.
    public const string DemonstrationSigningKey = "demo-only-signing-key-change-me-0123456789";

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    public string SigningKey { get; set; } = string.Empty;

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}
