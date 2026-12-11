using System.Security.Cryptography;
using System.Text;
using OrderService.Application.Abstractions;
using OrderService.Application.Auth;

namespace OrderService.Api.Auth;

// Demo users from configuration stand in for an identity provider.
internal sealed class ConfigurationUserDirectory(IReadOnlyList<DemoUser> users) : IUserDirectory
{
    public AuthenticatedUser? FindByCredentials(string username, string password)
    {
        var user = users.FirstOrDefault(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase));

        // The comparison runs even for an unknown username, over hashes of fixed size, so neither the
        // response time nor the password length tells whether a username exists.
        var passwordMatches = CryptographicOperations.FixedTimeEquals(Hash(user?.Password ?? string.Empty), Hash(password));

        return user is not null && passwordMatches
            ? new AuthenticatedUser(user.Subject, user.Role)
            : null;
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
