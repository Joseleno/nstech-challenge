using OrderService.Domain.Common;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.Domain.Tests;

// Code and type are the contract with the API: the type picks the HTTP status, and the code goes into the ProblemDetails.
public sealed class DomainErrorsTests
{
    private static readonly Guid Id = Guid.CreateVersion7();

    public static TheoryData<Error, string, ErrorType> Errors => new()
    {
        { OrderErrors.EmptyItems, "Order.EmptyItems", ErrorType.Rule },
        { OrderErrors.InvalidQuantity, "Order.InvalidQuantity", ErrorType.Rule },
        { OrderErrors.CurrencyMismatch(Id), "Order.CurrencyMismatch", ErrorType.Rule },
        { OrderErrors.InvalidTransition(OrderStatus.Canceled, OrderStatus.Confirmed), "Order.InvalidTransition", ErrorType.Conflict },
        { OrderErrors.NotFound(Id), "Order.NotFound", ErrorType.NotFound },
        { ProductErrors.NotFound(Id), "Product.NotFound", ErrorType.Rule },
        { StockErrors.Insufficient(Id), "Stock.Insufficient", ErrorType.Rule },
        { StockErrors.NoLongerAvailable(Id), "Stock.NoLongerAvailable", ErrorType.Conflict },
    };

    [Theory]
    [MemberData(nameof(Errors))]
    public void Error_FromEachFactory_HasExpectedCodeAndType(Error error, string code, ErrorType type)
    {
        error.Code.ShouldBe(code);
        error.Type.ShouldBe(type);
    }
}
