using System.Text.Json;
using System.Text.Json.Serialization;

namespace Everest.Simulation;

/// <summary>
/// Plain data, as today's game keeps it in JSON: a rule's state, a scenario, a save, an action.
/// Every rule saves and loads through these options, so a save has the same shape in both games
/// (#399): the names in camelCase, a choice from a few words in kebab-case (<c>ice-tool</c>,
/// <c>base-camp</c>), and a field left out where it's null, as TypeScript leaves out what's
/// undefined. A field that's written even when null says so with
/// <c>[JsonIgnore(Condition = JsonIgnoreCondition.Never)]</c>.
/// </summary>
public static class JsonState
{
    public static readonly JsonSerializerOptions Options = Make();

    /// <summary><paramref name="value"/> as plain data.</summary>
    public static JsonElement From<T>(T value) => JsonSerializer.SerializeToElement(value, Options);

    /// <summary>Plain data read back as a <typeparamref name="T"/>.</summary>
    public static T To<T>(JsonElement state) =>
        state.Deserialize<T>(Options) ?? throw new JsonException($"No {typeof(T).Name} in {state.GetRawText()}");

    /// <summary>JSON text read as plain data.</summary>
    public static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    /// <summary>Plain data as JSON text.</summary>
    public static string Text<T>(T value) => JsonSerializer.Serialize(value, Options);

    private static JsonSerializerOptions Make()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            AllowOutOfOrderMetadataProperties = true,
            NumberHandling = JsonNumberHandling.Strict,
            IncludeFields = false,
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower, allowIntegerValues: false));
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
