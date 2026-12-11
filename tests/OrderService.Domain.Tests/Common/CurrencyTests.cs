using OrderService.Domain.Common;

namespace OrderService.Domain.Tests.Common;

public sealed class CurrencyTests
{
    [Fact]
    public void From_WithThreeUppercaseLetters_KeepsCode()
    {
        var currency = Currency.From("BRL");

        currency.Code.ShouldBe("BRL");
    }

    [Theory]
    [InlineData("")]
    [InlineData("BR")]
    [InlineData("BRLX")]
    [InlineData("brl")]
    [InlineData("B1L")]
    [InlineData("BR ")]
    [InlineData("ÁBC")]
    public void From_WithInvalidCode_ThrowsArgumentException(string code)
    {
        Should.Throw<ArgumentException>(() => Currency.From(code));
    }

    [Fact]
    public void From_WithNullCode_ThrowsArgumentException()
    {
        Should.Throw<ArgumentException>(() => Currency.From(null!));
    }

    [Fact]
    public void Equals_WithSameCode_ReturnsTrue()
    {
        var first = Currency.From("BRL");
        var second = Currency.From("BRL");

        first.ShouldBe(second);
    }
}
