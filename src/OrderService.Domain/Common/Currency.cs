namespace OrderService.Domain.Common;

public sealed record Currency
{
    private Currency(string code) => Code = code;

    public string Code { get; }

    public static Currency From(string code)
    {
        if (code is not { Length: 3 } || !code.All(char.IsAsciiLetterUpper))
        {
            throw new ArgumentException($"'{code}' is not an ISO 4217 code with three uppercase letters.", nameof(code));
        }

        return new Currency(code);
    }
}
