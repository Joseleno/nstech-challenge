using System.Globalization;
using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using OrderService.Application.Auth;

namespace OrderService.Api.Auth;

internal static class TokenClaims
{
    public const string Subject = JwtRegisteredClaimNames.Sub;

    public const string Role = "role";

    // The two claims the controllers read: one subject that is a Guid and one role the API knows.
    public static bool HaveOneGuidSubjectAndOneKnownRole(ClaimsPrincipal principal) =>
        principal.FindAll(Subject).ToList() is [var subject]
        && Guid.TryParse(subject.Value, CultureInfo.InvariantCulture, out _)
        && principal.FindAll(Role).ToList() is [var role]
        && role.Value is Roles.Customer or Roles.Admin;
}
