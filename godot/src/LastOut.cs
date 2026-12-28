using Godot;

namespace Everest;

/// <summary>Lets the game close while the graphics card's programs are still being prepared. Godot 4.8 prepares them on its
/// worker threads, a few at a time, and the rest wait in a line. If anything still waits there when the engine shuts down, the
/// workers with nothing to do go back to sleep uncounted, nobody wakes them again, and the engine waits for them for ever: the
/// window stays, frozen. This node leaves the tree last, whichever way the game ends, and sees the line out before it goes.</summary>
public partial class LastOut : Node
{
    /// <summary>Puts one beside whatever place is shown. It stays from one place to the next.</summary>
    public static void Wait(SceneTree tree)
    {
        if (!tree.Root.HasNode(nameof(LastOut))) tree.Root.CallDeferred(Node.MethodName.AddChild, new LastOut { Name = nameof(LastOut) });
    }

    // Whoever joins the line at its end is served when all the others have been.
    public override void _ExitTree() => WorkerThreadPool.WaitForTaskCompletion(WorkerThreadPool.AddTask(Callable.From(() => { }), false, nameof(LastOut)));
}
