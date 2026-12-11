using System.ComponentModel.DataAnnotations;

namespace OrderService.Api.Contracts;

// Format only: an empty item list passes here and is refused by the domain rule, with 422.
public sealed record PlaceOrderRequest(
    [Required, NotEmptyId] Guid? CustomerId,
    [Required, RegularExpression("^[A-Z]{3}$", ErrorMessage = "The Currency field must be an ISO 4217 code: three uppercase letters.")] string Currency,
    [Required, MaxLength(100), NoNullElements] IReadOnlyList<PlaceOrderItemRequest> Items);
