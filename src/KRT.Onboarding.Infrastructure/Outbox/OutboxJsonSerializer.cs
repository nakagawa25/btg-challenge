using System.Text.Json;
using System.Text.Json.Serialization;

namespace KRT.Onboarding.Infrastructure.Outbox;

internal static class OutboxJsonSerializer
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}
