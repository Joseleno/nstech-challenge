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

        return user is not null && PasswordMatches(user.Password, password)
            ? new AuthenticatedUser(user.Subject, user.Role)
            : null;
    }

    private static bool PasswordMatches(string expected, string actual) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(actual));
}
