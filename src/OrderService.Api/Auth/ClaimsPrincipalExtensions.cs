using System.Globalization;
using System.Security.Claims;
using OrderService.Application.Auth;

namespace OrderService.Api.Auth;

internal static class ClaimsPrincipalExtensions
{
    // Token validation refuses a token without one Guid subject and one known role: the parse cannot fail,
    // and IsInRole looks at a single role.
    public static Requester ToRequester(this ClaimsPrincipal user) =>
        new(Guid.Parse(user.FindFirstValue(TokenClaims.Subject)!, CultureInfo.InvariantCulture), user.IsInRole(Roles.Admin));
}
