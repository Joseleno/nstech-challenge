namespace OrderService.Application.Auth;

public sealed record AccessToken(string Token, int ExpiresInSeconds);
