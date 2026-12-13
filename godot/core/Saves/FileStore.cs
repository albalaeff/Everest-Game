using System.Text.Json;
using Everest.Simulation;

namespace Everest.Saves;

/// <summary>
/// The solo expedition in a file: one slot, the climb in progress, saved by the game as it goes
/// and resumed when the player comes back, so nobody starts the ascent over for having closed the
/// game (#28). Where the browser game had IndexedDB, the Godot game hands this its own folder for
/// saves (<c>user://</c>). The file is today's save as JSON, so a save from either game loads in
/// the other (#399). A folder that refuses it keeps nothing: the game then starts anew each time,
/// and never fails for it; and a save is written whole or not at all, so a game stopped halfway
/// through writing one finds the one before.
/// </summary>
/// <param name="folder">The folder the saves go in.</param>
/// <param name="slot">The climb it keeps: the player's own, or the god mode's (#245), beside it.</param>
public sealed class FileStore(string folder, string slot = FileStore.Solo) : IExpeditionStore
{
    public const string Solo = "solo";
    /// <summary>The god mode's climb, beside the player's own, which it never touches (#245).</summary>
    public const string God = "god";

    private string File => Path.Combine(folder, $"{slot}.json");

    public ExpeditionSave? Load()
    {
        try
        {
            return System.IO.File.Exists(File)
                ? JsonSerializer.Deserialize<ExpeditionSave>(System.IO.File.ReadAllText(File), JsonState.Options)
                : null;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return null;
        }
    }

    public void Store(ExpeditionSave save)
    {
        var writing = $"{File}.{Environment.ProcessId}.writing";
        try
        {
            Directory.CreateDirectory(folder);
            System.IO.File.WriteAllText(writing, JsonState.Text(save));
            System.IO.File.Move(writing, File, overwrite: true);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            // A folder that keeps nothing: the climb goes on, unsaved.
            TryDelete(writing);
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            System.IO.File.Delete(file);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
        }
    }
}
