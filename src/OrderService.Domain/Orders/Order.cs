using OrderService.Domain.Common;
using OrderService.Domain.Products;

namespace OrderService.Domain.Orders;

public sealed class Order
{
    private readonly List<OrderItem> _items = [];

    private Order(Guid id, Guid customerId, List<OrderItem> items, Money total, DateTimeOffset createdAt)
    {
        Id = id;
        CustomerId = customerId;
        Status = OrderStatus.Placed;
        _items = items;
        Total = total;
        CreatedAt = createdAt;
    }

    // Used by EF Core, which cannot pass a complex property such as Total through a constructor
    // and fills every property and the items after creating the instance.
    private Order()
    {
        Total = null!;
    }

    public Guid Id { get; }

    public Guid CustomerId { get; }

    public OrderStatus Status { get; private set; }

    // Calculated once from the items and stored, so a listing reads it without adding up items.
    public Money Total { get; }

    // The order has one currency, the total's, and every item is in it.
    public Currency Currency => Total.Currency;

    public DateTimeOffset CreatedAt { get; }

    public IReadOnlyList<OrderItem> Items => _items.AsReadOnly();

    public static Result<Order> Place(
        Guid id,
        Guid customerId,
        Currency currency,
        IReadOnlyCollection<RequestedItem> items,
        IReadOnlyCollection<Product> products,
        DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Order id must not be empty.", nameof(id));
        }

        if (customerId == Guid.Empty)
        {
            throw new ArgumentException("Customer id must not be empty.", nameof(customerId));
        }

        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(products);

        if (items.Count == 0)
        {
            return Result.Failure<Order>(OrderErrors.EmptyItems);
        }

        if (items.Any(item => item.Quantity <= 0))
        {
            return Result.Failure<Order>(OrderErrors.InvalidQuantity);
        }

        var consolidated = Consolidate(items);
        var productsById = products.ToDictionary(product => product.Id);

        var missing = consolidated.FirstOrDefault(item => !productsById.ContainsKey(item.ProductId));
        if (missing is not null)
        {
            return Result.Failure<Order>(ProductErrors.NotFound(missing.ProductId));
        }

        var inAnotherCurrency = consolidated.FirstOrDefault(item => productsById[item.ProductId].UnitPrice.Currency != currency);
        if (inAnotherCurrency is not null)
        {
            return Result.Failure<Order>(OrderErrors.CurrencyMismatch(inAnotherCurrency.ProductId));
        }

        // An early check against the stock read now: nothing is reserved, the stock is taken on confirmation.
        var aboveStock = consolidated.FirstOrDefault(item => item.Quantity > productsById[item.ProductId].AvailableQuantity);
        if (aboveStock is not null)
        {
            return Result.Failure<Order>(StockErrors.Insufficient(aboveStock.ProductId));
        }

        var orderItems = new List<OrderItem>();
        var total = new Money(0m, currency);

        foreach (var item in consolidated)
        {
            var unitPrice = productsById[item.ProductId].UnitPrice;
            orderItems.Add(new OrderItem(item.ProductId, unitPrice.Amount, item.Quantity));
            total = total.Add(unitPrice.Multiply(item.Quantity));
        }

        return Result.Success(new Order(id, customerId, orderItems, total, TruncateToMicroseconds(createdAt)));
    }

    public Result<StatusTransition> Confirm() => Status switch
    {
        OrderStatus.Placed => MoveTo(OrderStatus.Confirmed),
        OrderStatus.Confirmed => Result.Success(new StatusTransition(Status, Status)),
        _ => Result.Failure<StatusTransition>(OrderErrors.InvalidTransition(Status, OrderStatus.Confirmed)),
    };

    public Result<StatusTransition> Cancel() => Status switch
    {
        OrderStatus.Placed or OrderStatus.Confirmed => MoveTo(OrderStatus.Canceled),
        OrderStatus.Canceled => Result.Success(new StatusTransition(Status, Status)),
        _ => Result.Failure<StatusTransition>(OrderErrors.InvalidTransition(Status, OrderStatus.Canceled)),
    };

    private Result<StatusTransition> MoveTo(OrderStatus target)
    {
        var transition = new StatusTransition(Status, target);
        Status = target;

        return Result.Success(transition);
    }

    private static List<RequestedItem> Consolidate(IEnumerable<RequestedItem> items) =>
        [.. items
            .GroupBy(item => item.ProductId)
            .Select(group => new RequestedItem(group.Key, group.Sum(item => item.Quantity)))];

    // PostgreSQL keeps microseconds: truncating here makes the order returned on creation equal to the one read back.
    private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset value)
    {
        var utc = value.ToUniversalTime();

        return utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
