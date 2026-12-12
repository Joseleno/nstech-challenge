using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using OrderService.Domain.Orders;

namespace OrderService.Application.Orders.Commands.PlaceOrder;

// SHA-256 of what the request asks for: customer, currency and the consolidated items. Items in another order or split
// in repeated lines give the same fingerprint; any other customer, currency or quantity gives another.
internal static class RequestFingerprint
{
    public static byte[] Of(PlaceOrderCommand command)
    {
        var items = RequestedItem.Consolidate(command.Items)
            .Select(item => string.Create(CultureInfo.InvariantCulture, $"{item.ProductId:D}:{item.Quantity}"));
        var text = string.Create(CultureInfo.InvariantCulture, $"{command.CustomerId:D}|{command.Currency.Code}|{string.Join(',', items)}");

        return SHA256.HashData(Encoding.UTF8.GetBytes(text));
    }
}
