using System.Globalization;

namespace Everest.Content;

/// <summary>The lowest and the highest a number can be.</summary>
public sealed record KnowledgeRange(double Min, double Max);

/// <summary>Where a version of a fact comes from.</summary>
public sealed record KnowledgeSource(string Title, string Url);

/// <summary>What one source says of a fact: a value, or the range it lies in, or a claim in words
/// alone.</summary>
public sealed record KnowledgeVersion(
    double? Value = null,
    KnowledgeRange? Range = null,
    string? Note = null,
    KnowledgeSource? Source = null,
    string? Checked = null);

/// <summary>A record of content/facts/ (docs/conventions/knowledge-base.md): a fact, with a version
/// for each source; a coefficient, with its own number; or a question, with none.</summary>
/// <param name="Date">An accident's day, <c>YYYY-MM-DD</c>.</param>
public sealed record KnowledgeRecord(
    string Id,
    string Kind,
    string? Status = null,
    IReadOnlyList<KnowledgeVersion>? Versions = null,
    string? Date = null,
    double? Value = null,
    KnowledgeRange? Range = null);

/// <summary>One file of content/facts/.</summary>
public sealed record KnowledgeFile(IReadOnlyList<KnowledgeRecord> Facts);

/// <summary>
/// The knowledge base as the game reads it, to hand the rules their numbers (conventions.md → Data,
/// not literals): the records of every file, by id.
/// </summary>
public sealed class KnowledgeBase
{
    private readonly Dictionary<string, KnowledgeRecord> _records = new(StringComparer.Ordinal);

    public KnowledgeBase(IEnumerable<KnowledgeFile> files)
    {
        // A later record of the same id takes an earlier one's place, as a Map built from them does.
        foreach (var record in files.SelectMany(file => file.Facts))
        {
            _records[record.Id] = record;
        }
    }

    /// <summary>A record's number: a coefficient's value, or the middle of its range; a fact's, or
    /// the middle of the range across its sources where they disagree (knowledge-base.md → A
    /// fact).</summary>
    public double Number(string id)
    {
        var (min, max) = Range(id);
        return (min + max) / 2;
    }

    /// <summary>The range a record's number lies in: from the lowest of its sources' numbers to the
    /// highest, a coefficient's own range, or a single value at both ends.</summary>
    public KnowledgeRange Range(string id)
    {
        if (!_records.TryGetValue(id, out var record))
        {
            throw new ArgumentException($"The knowledge base has no record {id}");
        }
        IEnumerable<KnowledgeRange?> measured = record.Versions is null
            ? [Span(record.Value, record.Range)]
            : record.Versions.Select(version => Span(version.Value, version.Range));
        var spans = measured.OfType<KnowledgeRange>().ToList();
        if (spans.Count == 0)
        {
            throw new ArgumentException($"The record {id} has no number");
        }
        return new KnowledgeRange(spans.Min(span => span.Min), spans.Max(span => span.Max));
    }

    /// <summary>The year of a dated record, an accident's (#212).</summary>
    public int Year(string id)
    {
        if (_records.TryGetValue(id, out var record)
            && record.Date is { } date
            && int.TryParse(date.Length > 4 ? date[..4] : date, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var year))
        {
            return year;
        }
        throw new ArgumentException($"The knowledge base has no dated record {id}");
    }

    /// <summary>A number as a record or a version keeps it: a value at both ends, its range, or
    /// none.</summary>
    private static KnowledgeRange? Span(double? value, KnowledgeRange? range) =>
        value is { } single ? new KnowledgeRange(single, single) : range;
}
