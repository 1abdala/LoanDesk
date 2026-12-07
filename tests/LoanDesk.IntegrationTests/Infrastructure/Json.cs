using System.Text.Json;
using System.Text.Json.Serialization;

namespace LoanDesk.IntegrationTests.Infrastructure;

/// <summary>Same JSON settings as the API (camelCase, enums as text).</summary>
public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
