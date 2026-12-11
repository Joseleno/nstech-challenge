namespace OrderService.Application.Auth;

// Who is calling, as the token says. The single place that decides which customers a caller may act for.
public sealed record Requester(Guid UserId, bool IsAdmin)
{
    // The customer a search is restricted to: the caller, or none for an admin.
    public Guid? CustomerScope => IsAdmin ? null : UserId;

    public bool CanActFor(Guid customerId) => IsAdmin || customerId == UserId;
}
