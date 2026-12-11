using OrderService.Domain.Common;

namespace OrderService.Application.Auth;

public static class AuthErrors
{
    public static readonly Error InvalidCredentials =
        new("Auth.InvalidCredentials", "The username or password is invalid.", ErrorType.Unauthorized);

    public static readonly Error Forbidden =
        new("Auth.Forbidden", "A customer can only act on their own orders.", ErrorType.Forbidden);
}
