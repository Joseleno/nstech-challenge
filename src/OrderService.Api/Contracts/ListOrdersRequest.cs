using System.ComponentModel.DataAnnotations;
using OrderService.Domain.Orders;

namespace OrderService.Api.Contracts;

public sealed record ListOrdersRequest : IValidatableObject
{
    public const int MaxPageSize = 100;

    // Keeps (page - 1) * pageSize within an int.
    public const int MaxPage = int.MaxValue / MaxPageSize;

    [NotEmptyId]
    public Guid? CustomerId { get; init; }

    public OrderStatus? Status { get; init; }

    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }

    [Range(1, MaxPage)]
    public int Page { get; init; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = 20;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From > To)
        {
            yield return new ValidationResult("The From field must not be later than the To field.", [nameof(From)]);
        }
    }
}
