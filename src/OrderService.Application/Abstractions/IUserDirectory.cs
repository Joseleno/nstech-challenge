using OrderService.Application.Auth;

namespace OrderService.Application.Abstractions;

public interface IUserDirectory
{
    AuthenticatedUser? FindByCredentials(string username, string password);
}
