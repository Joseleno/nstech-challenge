using OrderService.Domain.Common;

namespace OrderService.Domain.Tests.Common;

public sealed class MoneyTests
{
    private static readonly Currency Brl = Currency.From("BRL");
    private static readonly Currency Usd = Currency.From("USD");

    [Fact]
    public void Constructor_WithZeroAmount_KeepsAmountAndCurrency()
    {
        var money = new Money(0m, Brl);

        money.Amount.ShouldBe(0m);
        money.Currency.ShouldBe(Brl);
    }

    [Fact]
    public void Constructor_WithPositiveAmount_KeepsAmountAndCurrency()
    {
        var money = new Money(10.50m, Brl);

        money.Amount.ShouldBe(10.50m);
        money.Currency.ShouldBe(Brl);
    }

    [Fact]
    public void Constructor_WithNegativeAmount_ThrowsArgumentOutOfRangeException()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new Money(-0.01m, Brl));
    }

    [Fact]
    public void Constructor_WithNullCurrency_ThrowsArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => new Money(10m, null!));
    }

    [Fact]
    public void Add_WithSameCurrency_SumsAmounts()
    {
        var sum = new Money(10.25m, Brl).Add(new Money(4.75m, Brl));

        sum.ShouldBe(new Money(15m, Brl));
    }

    [Fact]
    public void Add_WithDifferentCurrency_ThrowsInvalidOperationException()
    {
        var real = new Money(10m, Brl);

        Should.Throw<InvalidOperationException>(() => real.Add(new Money(10m, Usd)));
    }

    [Fact]
    public void Add_WithNull_ThrowsArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => new Money(10m, Brl).Add(null!));
    }

    [Fact]
    public void Multiply_ByQuantity_MultipliesAmountAndKeepsCurrency()
    {
        var lineTotal = new Money(349.90m, Brl).Multiply(3);

        lineTotal.ShouldBe(new Money(1049.70m, Brl));
    }

    [Fact]
    public void Multiply_ByNegativeQuantity_ThrowsArgumentOutOfRangeExceptionForTheQuantity()
    {
        var price = new Money(349.90m, Brl);

        var exception = Should.Throw<ArgumentOutOfRangeException>(() => price.Multiply(-1));

        exception.ParamName.ShouldBe("quantity");
    }

    [Fact]
    public void Equals_WithSameAmountAndCurrency_ReturnsTrue()
    {
        var first = new Money(10.50m, Brl);
        var second = new Money(10.50m, Brl);

        first.ShouldBe(second);
    }

    [Fact]
    public void Equals_WithDifferentAmountAndSameCurrency_ReturnsFalse()
    {
        var ten = new Money(10m, Brl);
        var eleven = new Money(11m, Brl);

        ten.ShouldNotBe(eleven);
    }

    [Fact]
    public void Equals_WithSameAmountAndDifferentCurrency_ReturnsFalse()
    {
        var real = new Money(10m, Brl);
        var dollar = new Money(10m, Usd);

        real.ShouldNotBe(dollar);
    }
}
