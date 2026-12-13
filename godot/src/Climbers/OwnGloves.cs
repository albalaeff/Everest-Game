using Everest.Core.Climbers;
using Godot;

namespace Everest.Climbers;

/// <summary>
/// The player's own hands as they see them (#403, today's <c>OwnHands</c> drawn): the scanned hand
/// in its liner glove and the suit's cuff on its wrist, open or closed round a rung, wherever a hand
/// of the figure's own would be drawn, the figure's own shrunk into its wrist for it. A child of the
/// player's own <see cref="Figure"/>, so each hand is placed in the figure's frame; placed after the
/// figure is posed and before it's drawn (<see cref="Place"/>), as the figure's hidden hands are
/// drawn with its bones.
/// </summary>
internal sealed partial class OwnGloves : Node3D
{
    /// <summary>Each hand's two looks, open and closed, the left then the right: its glove and its
    /// cuff, moved together.</summary>
    private readonly Node3D[,] _hands = new Node3D[2, 2];
    private readonly MeshInstance3D[] _parts = new MeshInstance3D[8];
    private OwnHands _own = null!;
    private bool _seen = true;

    /// <summary>How many triangles the hands are drawn with now.</summary>
    public int Triangles { get; private set; }

    /// <summary>The hands, open and closed, each glove in the glove's look and each cuff in the
    /// figure's cloth.</summary>
    public void Build(ClimberKit kit, OwnHands own)
    {
        _own = own;
        var glove = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/glove.gdshader") };
        glove.SetShaderParameter("colour", kit.GloveColour);
        glove.SetShaderParameter("relief", kit.GloveRelief);
        glove.SetShaderParameter("roughness", (float)kit.Hand.Roughness);
        // The cuff in the figure's own look, its first bone left still: drawn where its hand is.
        var cloth = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/figure.gdshader") };
        cloth.SetShaderParameter("fabric", kit.Fabric);
        cloth.SetShaderParameter("cloth", kit.Cloth);
        var still = new Vector4[ClimberRig.Count * 3];
        still[0] = new Vector4(1, 0, 0, 0);
        still[1] = new Vector4(0, 1, 0, 0);
        still[2] = new Vector4(0, 0, 1, 0);
        cloth.SetShaderParameter("bones", still);
        var part = 0;
        for (var closed = 0; closed < 2; closed++)
        {
            for (var side = 0; side < 2; side++)
            {
                var worn = closed == 1 ? own.Closed[side] : own.Open[side];
                var hand = new Node3D { Name = $"{(closed == 1 ? "Closed" : "Open")}{(side == 0 ? "Left" : "Right")}", Visible = false };
                AddChild(hand);
                _parts[part++] = Part(hand, FigureMeshes.Glove(worn.Glove), glove);
                _parts[part++] = Part(hand, FigureMeshes.Unbent(worn.Cuff), cloth);
                _hands[closed, side] = hand;
            }
        }
    }

    /// <summary>Once the figure is posed: each hand of its own that's drawn, ours in its place,
    /// open or closed as it <paramref name="grips"/>, 0 to 1.</summary>
    public void Place(FigurePose pose, Pair<double> grips)
    {
        Triangles = 0;
        for (var side = 0; side < 2; side++)
        {
            var shown = _own.Place(pose, side, grips[side]);
            var worn = _hands[shown.Closed ? 1 : 0, side];
            _hands[shown.Closed ? 0 : 1, side].Visible = false;
            worn.Visible = shown.Shown;
            if (!shown.Shown)
            {
                continue;
            }
            var frame = shown.Frame;
            worn.Transform = new Transform3D(new Basis(Vector(frame.Ax), Vector(frame.Ay), Vector(frame.Az)), Vector(frame.Origin));
            Triangles += _own.Each;
        }
    }

    /// <summary>Whether the hands are seen, or only their shadows, as the body they're on.</summary>
    public void Seen(bool seen)
    {
        if (seen == _seen)
        {
            return;
        }
        _seen = seen;
        foreach (var part in _parts)
        {
            part.CastShadow = seen ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
        }
    }

    private static MeshInstance3D Part(Node3D hand, Mesh mesh, Material material)
    {
        var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = material };
        hand.AddChild(part);
        return part;
    }

    private static Vector3 Vector(V3 v) => new((float)v.X, (float)v.Y, (float)v.Z);
}
