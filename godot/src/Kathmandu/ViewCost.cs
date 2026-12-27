using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu;

/// <summary>For the picture tool and the lab: how much a view draws, and what each kind of thing adds to it. What lies hidden
/// behind the houses is still drawn for some frames after the camera has jumped, so it is counted once that is over.</summary>
internal static class ViewCost
{
    private const int Settled = 12;

    internal static (long Calls, long Faces) Drawn() =>
        ((long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame), (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame));

    /// <summary>Kinds are hidden one after another. What they share, such as the sun's shadows, counts with whichever is hidden.</summary>
    internal static async Task Report(Node root, string view, bool kinds)
    {
        async Task<(long Calls, long Faces)> Draw(int frames)
        {
            for (int i = 0; i < frames; i++) await root.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            return Drawn();
        }
        var (calls, faces) = await Draw(Settled);
        GD.Print($"COST {view}: draws={calls} tris={faces}");
        if (!kinds) return;
        foreach (var kind in root.GetChildren().OfType<Node3D>().Where(n => n.Visible && n is not (Camera3D or StaticBody3D)).GroupBy(Kind).ToList())
        {
            foreach (var node in kind) node.Visible = false;
            var rest = await Draw(2);
            foreach (var node in kind) node.Visible = true;
            if (calls - rest.Calls > 5) GD.Print($"COST {view} {kind.Key} ({kind.Count()}): draws={calls - rest.Calls} tris={faces - rest.Faces}");
            (calls, faces) = await Draw(2);
        }
    }

    // By the shader for a single mesh, else by the script, or by the name without its number.
    private static string Kind(Node3D node)
    {
        var material = node switch
        {
            MultiMeshInstance3D many => many.MaterialOverride ?? many.Multimesh?.Mesh?.SurfaceGetMaterial(0),
            MeshInstance3D one => one.MaterialOverride ?? one.Mesh?.SurfaceGetMaterial(0),
            _ => null
        };
        if (material is ShaderMaterial { Shader: { } shader }) return shader.ResourcePath.GetFile();
        if (node.GetScript().AsGodotObject() is Script script) return script.ResourcePath.GetFile();
        return $"{node.GetClass()} {node.Name.ToString().TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9')}".Split('@')[0];
    }
}
