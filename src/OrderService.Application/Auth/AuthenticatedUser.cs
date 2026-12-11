namespace OrderService.Application.Auth;

public sealed record AuthenticatedUser(Guid Subject, string Role);
