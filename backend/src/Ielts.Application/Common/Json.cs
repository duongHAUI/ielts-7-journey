using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ielts.Application.Common;

public static class Json
{
    /// <summary>Options for JSON stored in jsonb columns (camelCase, enums as strings).</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
