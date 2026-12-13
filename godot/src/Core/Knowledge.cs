using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Everest.Core;

/// <summary>
/// The knowledge base's numbers as today's game reads them (`KnowledgeBase`,
/// docs/conventions/knowledge-base.md), for the snow (#407) until the core's own reader comes over
/// to C# (#399): the records of every file of content/facts/, by id. A record's number is a
/// coefficient's value or the middle of its range, a fact's the middle of the range across its
/// sources. The files are read where they are, never copied: the game hands their text from the
/// core's <c>ContentFiles</c>, the tests from the repository.
/// </summary>
public sealed class Knowledge
{
    /// <summary>The lowest and the highest a number can be.</summary>
    public readonly record struct Span(double Min, double Max);

    private readonly Dictionary<string, JsonElement> _records = new(StringComparer.Ordinal);

    /// <summary>The knowledge base from the text of each of its files.</summary>
    public Knowledge(IEnumerable<string> files)
    {
        foreach (var file in files)
        {
            using var document = JsonDocument.Parse(file);
            foreach (var record in document.RootElement.GetProperty("facts").EnumerateArray())
            {
                _records[record.GetProperty("id").GetString()!] = record.Clone();
            }
        }
    }

    /// <summary>A record's number: a coefficient's value, or the middle of its range; a fact's, or
    /// the middle of the range across its sources where they disagree.</summary>
    public double Number(string id)
    {
        var (min, max) = Range(id);
        return (min + max) / 2;
    }

    /// <summary>The range a record's number lies in: from the lowest of its sources' numbers to the
    /// highest, a coefficient's own range, or a single value at both ends.</summary>
    public Span Range(string id)
    {
        if (!_records.TryGetValue(id, out var record))
        {
            throw new ArgumentException($"The knowledge base has no record {id}");
        }
        IEnumerable<JsonElement> measured = record.TryGetProperty("versions", out var versions) ? versions.EnumerateArray() : [record];
        var spans = measured.Select(Measured).OfType<Span>().ToList();
        if (spans.Count == 0)
        {
            throw new ArgumentException($"The record {id} has no number");
        }
        return new Span(spans.Min(span => span.Min), spans.Max(span => span.Max));
    }

    private static Span? Measured(JsonElement measured)
    {
        if (measured.TryGetProperty("value", out var value))
        {
            return new Span(value.GetDouble(), value.GetDouble());
        }
        if (measured.TryGetProperty("range", out var range))
        {
            return new Span(range.GetProperty("min").GetDouble(), range.GetProperty("max").GetDouble());
        }
        return null;
    }
}
