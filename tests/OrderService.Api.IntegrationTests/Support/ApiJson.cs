using System.Text.Json;
using System.Text.Json.Serialization;

namespace OrderService.Api.IntegrationTests.Support;

// The API writes enums as text, so reading its responses needs the same converter.
internal static class ApiJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
}
