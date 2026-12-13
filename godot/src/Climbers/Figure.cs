using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Godot;

namespace Everest.Climbers;

/// <summary>A real head for a figure: its mesh, its maps, and how weathered its skin is.</summary>
internal sealed record Face(ArrayMesh Mesh, Texture2D Skin, Texture2D Relief, Texture2D Oil, Vector3 Tint);

/// <summary>
/// A climber in 3D (#403), as today's game draws one (<c>ClimberFigure</c>): the sculpted body and
/// its gear in one mesh, the real jacket and trousers over it, and a real head, all bent by the
/// same bones in their shaders (<c>shaders/skin.gdshaderinc</c>), posed each frame through
/// <see cref="Pose"/>: placed, given a stance, then drawn (<see cref="Draw"/>). Near, it's the fine mesh in
/// its garments; far off, a coarse one. The player's own body is the same figure seen from its own
/// eyes: its head and neck drawn only into the shadow.
/// </summary>
internal sealed partial class Figure : Node3D
{
    /// <summary>The webbing of the pack's shoulder straps and chest strap, as the sculpt's.</summary>
    private const int Strap = 0x16171c;

    /// <summary>The trousers' colour map's mean, in linear light: the outfit's colour for the legs
    /// over it is the tint they're drawn with.</summary>
    private static readonly Vector3 TrousersMean = new(0.0149f, 0.01377f, 0.0202f);

    private readonly float[] _skin = new float[ClimberRig.Count * 12];
    private readonly Vector4[] _bones = new Vector4[ClimberRig.Count * 3];
    private readonly List<ShaderMaterial> _materials = [];
    private MeshInstance3D _near = null!;
    private MeshInstance3D? _far;
    private MeshInstance3D? _worn;
    private MeshInstance3D? _axe;
    private bool _nearShown = true;
    private bool _seen = true;

    /// <summary>The figure's skeleton and where it stands: place it and pose it, then show it.</summary>
    public FigurePose Pose { get; } = new();

    /// <summary>How many triangles the figure draws near.</summary>
    public int Triangles { get; private set; }

    /// <summary>The figure made from <paramref name="built"/> (near and, if it's ever seen far off,
    /// far), in the garments and with the face it wears.</summary>
    public void Build(ClimberKit kit, Outfit outfit, Built near, Built? far, Face? face)
    {
        var shader = GD.Load<Shader>("res://shaders/figure.gdshader");
        var body = Material(shader);
        body.SetShaderParameter("fabric", kit.Fabric);
        body.SetShaderParameter("cloth", kit.Cloth);
        _near = Part(FigureMeshes.Body(near.Body), body);
        Triangles = near.Triangles;
        if (near.Axe is { } axe)
        {
            _axe = Part(FigureMeshes.Body(axe), body);
        }
        if (near.Head is { } head)
        {
            // The player's own head, seen from its own eyes: only its shadow.
            Part(FigureMeshes.Body(head), body).CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
        }
        if (far is not null)
        {
            _far = Part(FigureMeshes.Body(far.Body), body);
            _far.Visible = false;
        }
        var garment = Material(GD.Load<Shader>("res://shaders/garment.gdshader"));
        var shell = Linear(outfit.Suit);
        var legs = Linear(outfit.Legs);
        var rest = ClimberRig.Rest();
        garment.SetShaderParameter("jacket_relief", kit.JacketRelief);
        garment.SetShaderParameter("trouser_colour", kit.TrouserColour);
        garment.SetShaderParameter("trouser_relief", kit.TrouserRelief);
        garment.SetShaderParameter("shell", shell);
        garment.SetShaderParameter("lining", shell * 0.55f);
        garment.SetShaderParameter("rib", Linear(outfit.Panels).Lerp(Linear(0x3a3b40), 0.35f));
        garment.SetShaderParameter("zip", Linear(outfit.Panels));
        garment.SetShaderParameter("strap", Linear(Strap));
        garment.SetShaderParameter("belt", Linear(outfit.PackTrim));
        garment.SetShaderParameter("chest", Vector(rest.Places[ClimberRig.Chest]));
        garment.SetShaderParameter("pelvis", Vector(rest.Places[ClimberRig.Pelvis]));
        garment.SetShaderParameter("trouser_tint", legs / TrousersMean);
        _worn = Part(kit.Garments, garment);
        Triangles += kit.GarmentGeometry.Triangles;
        if (face is not null)
        {
            var skin = Material(GD.Load<Shader>("res://shaders/face.gdshader"));
            skin.SetShaderParameter("skin", face.Skin);
            skin.SetShaderParameter("relief", face.Relief);
            skin.SetShaderParameter("oil", face.Oil);
            skin.SetShaderParameter("tint", face.Tint);
            Part(face.Mesh, skin);
            Triangles += face.Mesh.GetFaces().Length / 3;
        }
    }

    /// <summary>The figure as it's posed now: in its place, bent by its bones.</summary>
    public void Draw()
    {
        var root = Pose.Root;
        Transform = new Transform3D(new Basis(Vector(root.Ax), Vector(root.Ay), Vector(root.Az)), Vector(root.Origin));
        Pose.Skin(_skin);
        for (var row = 0; row < _bones.Length; row++)
        {
            _bones[row] = new Vector4(_skin[row * 4], _skin[row * 4 + 1], _skin[row * 4 + 2], _skin[row * 4 + 3]);
        }
        foreach (var material in _materials)
        {
            material.SetShaderParameter("bones", _bones);
        }
    }

    /// <summary>The fine figure, near, or the coarse one, far.</summary>
    public void Detail(bool near)
    {
        if (_far is null || near == _nearShown)
        {
            return;
        }
        _nearShown = near;
        _near.Visible = near;
        _far.Visible = !near;
        if (_worn is not null)
        {
            _worn.Visible = near;
        }
    }

    /// <summary>Whether the body is seen, or only its shadow: the player's own, turned from where
    /// they look so far that their eyes would be inside it.</summary>
    public void Seen(bool seen)
    {
        if (seen == _seen)
        {
            return;
        }
        _seen = seen;
        var casting = seen ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
        _near.CastShadow = casting;
        if (_worn is not null)
        {
            _worn.CastShadow = casting;
        }
        if (_axe is not null)
        {
            _axe.CastShadow = casting;
        }
    }

    private ShaderMaterial Material(Shader shader)
    {
        var material = new ShaderMaterial { Shader = shader };
        _materials.Add(material);
        return material;
    }

    private MeshInstance3D Part(Mesh mesh, Material material)
    {
        var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = material };
        AddChild(part);
        return part;
    }

    private static Vector3 Linear(int hex)
    {
        var linear = Colours.Linear(hex);
        return new Vector3((float)linear.X, (float)linear.Y, (float)linear.Z);
    }

    private static Vector3 Vector(V3 v) => new((float)v.X, (float)v.Y, (float)v.Z);
}
