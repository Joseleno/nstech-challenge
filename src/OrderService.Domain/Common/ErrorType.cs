namespace OrderService.Domain.Common;

public enum ErrorType
{
    Rule,
    Conflict,
    NotFound,
    Forbidden,
    Unauthorized,
}
