using OrderService.Domain.Common;

namespace OrderService.Application.Auth;

public static class AuthErrors
{
    public static readonly Error InvalidCredentials =
        new("Auth.InvalidCredentials", "The username or password is invalid.", ErrorType.Unauthorized);
}
