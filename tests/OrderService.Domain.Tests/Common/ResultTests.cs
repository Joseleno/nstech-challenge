using OrderService.Domain.Common;

namespace OrderService.Domain.Tests.Common;

public sealed class ResultTests
{
    private static readonly Error SomeError = new("Test.Failed", "Something failed.", ErrorType.Rule);

    [Fact]
    public void Success_WithoutValue_IsSuccessWithoutError()
    {
        var result = Result.Success();

        result.IsSuccess.ShouldBeTrue();
        result.Error.ShouldBeNull();
    }

    [Fact]
    public void Failure_WithoutValue_KeepsError()
    {
        var result = Result.Failure(SomeError);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(SomeError);
    }

    [Fact]
    public void Success_WithValue_KeepsValue()
    {
        var result = Result.Success(42);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(42);
    }

    [Fact]
    public void Success_WithNullValue_ThrowsArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => Result.Success<string>(null!));
    }

    [Fact]
    public void Failure_WithValueType_KeepsError()
    {
        var result = Result.Failure<int>(SomeError);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(SomeError);
    }

    [Fact]
    public void Value_OfFailure_ThrowsInvalidOperationException()
    {
        var result = Result.Failure<int>(SomeError);

        Should.Throw<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Failure_WithNullError_ThrowsArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => Result.Failure<int>(null!));
    }
}
