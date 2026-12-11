using System.Globalization;
using System.Security.Claims;
using OrderService.Application.Auth;

namespace OrderService.Api.Auth;

internal static class ClaimsPrincipalExtensions
{
    // Only tokens this API signed get this far, and their subject is always a Guid.
    public static Requester ToRequester(this ClaimsPrincipal user) =>
        new(Guid.Parse(user.FindFirstValue(TokenClaims.Subject)!, CultureInfo.InvariantCulture), user.IsInRole(Roles.Admin));
}
