using System.ComponentModel.DataAnnotations;

namespace OrderService.Api.Contracts;

public sealed record PlaceOrderItemRequest(
    [Required, NotEmptyId] Guid? ProductId,
    [Range(1, 10_000)] int Quantity);
