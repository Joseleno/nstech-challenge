namespace OrderService.Api.Contracts;

public sealed record TokenResponse(string AccessToken, int ExpiresIn);
