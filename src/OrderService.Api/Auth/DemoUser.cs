namespace OrderService.Api.Auth;

internal sealed class DemoUser
{
    public const string SectionName = "DemoUsers";

    public string Username { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    public string Role { get; init; } = string.Empty;

    public Guid Subject { get; init; }
}
