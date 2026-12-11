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
