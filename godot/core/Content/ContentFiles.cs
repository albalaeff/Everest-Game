using System.Reflection;
using System.Text.Json;
using Everest.Simulation;

namespace Everest.Content;

/// <summary>
/// The files of <c>content/</c> (the knowledge base, the route, the texts), read where they are:
/// built into this library from <c>content/</c> at build time, never copied, so the two games read
/// the same files while both live (#399). A path is relative to <c>content/</c>, with forward
/// slashes: <c>"facts/body.json"</c>, <c>"route/icefall.json"</c>, <c>"menu.json"</c>.
/// </summary>
public static class ContentFiles
{
    private const string Folder = "content/";
    private static readonly Assembly Library = typeof(ContentFiles).Assembly;

    /// <summary>Each file's path under content/, by the name it's built in under: a build on
    /// Windows writes the folders with back slashes.</summary>
    private static readonly Dictionary<string, string> Resources = Library.GetManifestResourceNames()
        .Select(name => (path: name.Replace('\\', '/'), name))
        .Where(resource => resource.path.StartsWith(Folder, StringComparison.Ordinal))
        .ToDictionary(resource => resource.path[Folder.Length..], resource => resource.name, StringComparer.Ordinal);

    /// <summary>Every file's path, in order.</summary>
    public static IReadOnlyList<string> Paths { get; } = [.. Resources.Keys.Order(StringComparer.Ordinal)];

    /// <summary>The text of the file at <paramref name="path"/>.</summary>
    public static string Text(string path)
    {
        if (!Resources.TryGetValue(path, out var name))
        {
            throw new ArgumentException($"content/ has no file {path}");
        }
        using var stream = Library.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>The file at <paramref name="path"/>, as plain data.</summary>
    public static JsonElement Json(string path) => JsonState.Parse(Text(path));

    /// <summary>The file at <paramref name="path"/>, read as a <typeparamref name="T"/>.</summary>
    public static T Read<T>(string path) => JsonState.To<T>(Json(path));
}
