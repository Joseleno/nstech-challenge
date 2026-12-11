using OrderService.Domain.Common;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.Domain.Tests;

// Code and type are the contract with the API: the type picks the HTTP status, and the code goes into the ProblemDetails.
public sealed class DomainErrorsTests
{
    private static readonly Guid ProductId = Guid.CreateVersion7();

    public static TheoryData<Error, string, ErrorType> Errors => new()
    {
        { OrderErrors.EmptyItems, "Order.EmptyItems", ErrorType.Rule },
        { OrderErrors.InvalidQuantity, "Order.InvalidQuantity", ErrorType.Rule },
        { OrderErrors.CurrencyMismatch(ProductId), "Order.CurrencyMismatch", ErrorType.Rule },
        { OrderErrors.InvalidTransition(OrderStatus.Canceled, OrderStatus.Confirmed), "Order.InvalidTransition", ErrorType.Conflict },
        { ProductErrors.NotFound(ProductId), "Product.NotFound", ErrorType.Rule },
        { StockErrors.Insufficient(ProductId), "Stock.Insufficient", ErrorType.Rule },
    };

    [Theory]
    [MemberData(nameof(Errors))]
    public void Error_FromEachFactory_HasExpectedCodeAndType(Error error, string code, ErrorType type)
    {
        error.Code.ShouldBe(code);
        error.Type.ShouldBe(type);
    }
}
