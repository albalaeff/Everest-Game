namespace Everest.Tests;

/// <summary>Files of the repository the tests read where they are: today's style sheet and the
/// words in content/, which the Godot game shares with today's.</summary>
internal static class Repository
{
    /// <summary>The text of <paramref name="path"/>, from the repository's root.</summary>
    public static string Text(string path) => File.ReadAllText(Path.Combine(Root, path));

    /// <summary>The bytes of <paramref name="path"/>, from the repository's root.</summary>
    public static byte[] Bytes(string path) => File.ReadAllBytes(Path.Combine(Root, path));

    /// <summary>Writes <paramref name="path"/>, from the repository's root: a file a test keeps the same as what the code makes.</summary>
    public static void Write(string path, string text) => File.WriteAllText(Path.Combine(Root, path), text);

    private static string Root { get; } = FindRoot();

    private static string FindRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "src", "style.css")) && Directory.Exists(Path.Combine(folder.FullName, "content")))
            {
                return folder.FullName;
            }
        }
        throw new DirectoryNotFoundException("The tests run outside the repository");
    }
}
