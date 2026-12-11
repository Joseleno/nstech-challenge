namespace OrderService.Application.Auth;

public sealed record AccessToken(string Value, int ExpiresInSeconds);
