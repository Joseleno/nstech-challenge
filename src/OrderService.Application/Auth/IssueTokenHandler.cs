using OrderService.Application.Abstractions;
using OrderService.Domain.Common;

namespace OrderService.Application.Auth;

public sealed class IssueTokenHandler(IUserDirectory users, ITokenIssuer tokens)
{
    public Result<AccessToken> Handle(IssueTokenCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var user = users.FindByCredentials(command.Username, command.Password);

        return user is null
            ? Result.Failure<AccessToken>(AuthErrors.InvalidCredentials)
            : Result.Success(tokens.Issue(user));
    }
}
