using System.Text.Json;
using Xunit.Sdk;

namespace Everest.Simulation.Testing;

/// <summary>
/// What today's TypeScript game recorded of a rule (#412): its start state, its saves step after
/// step, and what it handed the rules beside it, played by the same steps as a C# test plays them,
/// in <c>core-tests/Simulation/Recorded/</c>. A save from either game loads in the other, and the
/// join holds whole climbs to today's step by step (#399), so a ported rule writes its saves as
/// today's do: the same keys in the same order, null where today's writes null, nothing where it
/// writes nothing, and each number the same to the last digit. It isn't game code: only tests use it.
/// </summary>
public static class Today
{
    /// <summary>The recording <paramref name="file"/>, read where it is.</summary>
    public static JsonElement Recorded(string file) =>
        JsonState.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../Simulation/Recorded", file)));

    /// <summary>Whether <paramref name="actual"/> is <paramref name="expected"/> as today's game
    /// writes it, key for key and digit for digit.</summary>
    public static void Same(JsonElement expected, JsonElement actual, string at = "$")
    {
        if (expected.ValueKind != actual.ValueKind)
        {
            throw new XunitException($"{at} is {actual.GetRawText()} where today's is {expected.GetRawText()}");
        }
        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                var want = expected.EnumerateObject().Select(field => field.Name).ToList();
                var got = actual.EnumerateObject().Select(field => field.Name).ToList();
                if (!want.SequenceEqual(got, StringComparer.Ordinal))
                {
                    throw new XunitException($"{at} has {string.Join(", ", got)} where today's has {string.Join(", ", want)}");
                }
                foreach (var field in expected.EnumerateObject())
                {
                    Same(field.Value, actual.GetProperty(field.Name), $"{at}.{field.Name}");
                }
                break;
            case JsonValueKind.Array:
                if (expected.GetArrayLength() != actual.GetArrayLength())
                {
                    throw new XunitException($"{at} has {actual.GetArrayLength()} where today's has {expected.GetArrayLength()}: {actual.GetRawText()}");
                }
                for (var index = 0; index < expected.GetArrayLength(); index += 1)
                {
                    Same(expected[index], actual[index], $"{at}[{index}]");
                }
                break;
            case JsonValueKind.Number:
                // Both games write a number's shortest round trip, so each reads back as its own double.
                if (expected.GetDouble() != actual.GetDouble())
                {
                    throw new XunitException($"{at} is {actual.GetRawText()} where today's is {expected.GetRawText()}");
                }
                break;
            case JsonValueKind.String:
                if (!string.Equals(expected.GetString(), actual.GetString(), StringComparison.Ordinal))
                {
                    throw new XunitException($"{at} is {actual.GetRawText()} where today's is {expected.GetRawText()}");
                }
                break;
            default:
                break;
        }
    }

    /// <summary>The recorded saves, in order.</summary>
    public static IReadOnlyList<JsonElement> Saves(JsonElement recording) => [.. recording.GetProperty("saves").EnumerateArray()];
}
