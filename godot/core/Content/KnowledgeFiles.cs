namespace Everest.Content;

/// <summary>
/// Every file of content/facts/, for the game and anything else that hands the rules their numbers,
/// so all of them read the same knowledge base. Today's game names each file, for a Worker has no
/// way to find them by a pattern; here they're built into the library by one
/// (<see cref="ContentFiles"/>), so a new file is read without a word changed.
/// </summary>
public static class KnowledgeFiles
{
    private const string Folder = "facts/";

    /// <summary>The files' paths under content/, in order.</summary>
    public static IReadOnlyList<string> Paths { get; } =
    [
        .. ContentFiles.Paths.Where(path =>
            path.StartsWith(Folder, StringComparison.Ordinal)
            && path.EndsWith(".json", StringComparison.Ordinal)
            && !path[Folder.Length..].Contains('/', StringComparison.Ordinal)),
    ];

    private static readonly Lazy<IReadOnlyList<KnowledgeFile>> Files = new(() => [.. Paths.Select(ContentFiles.Read<KnowledgeFile>)]);

    /// <summary>Every file, read once.</summary>
    public static IReadOnlyList<KnowledgeFile> All => Files.Value;
}
