using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Godot;
using ShadowCasting = Godot.GeometryInstance3D.ShadowCastingSetting;

namespace Everest.Climbers;

/// <summary>A real head for a figure: its mesh, its maps, and how weathered its skin is.</summary>
internal sealed record Face(ArrayMesh Mesh, Texture2D Skin, Texture2D Relief, Texture2D Oil, Vector3 Tint);

/// <summary>
/// A climber in 3D (#403), as today's game draws one (<c>ClimberFigure</c>): the sculpted body and
/// its gear in one mesh, the real jacket and trousers over it, and a real head, all bent by the
/// same bones in their shaders (<c>shaders/skin.gdshaderinc</c>), posed each frame through
/// <see cref="Pose"/>: placed, given a stance, then drawn (<see cref="Draw"/>). Near, it's the fine mesh in
/// its garments; far off, a coarse one. The player's own body is the same figure seen from its own
/// eyes: its head and neck drawn only into the shadow. The sun's shadow is cast by the coarse mesh
/// (<see cref="Build"/>'s <c>caster</c>, or the far one), not the fine one and its garments: it's
/// drawn into two splits of the shadow map, and the headlamp's too, where the fine mesh's detail is
/// lost; the frame's dearest pass for the figures on the laptop before (#403).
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
    /// <summary>The fine figure's parts, drawn near and seen: the body, its garments, its face.</summary>
    private readonly List<MeshInstance3D> _fine = [];
    private MeshInstance3D? _far;
    private MeshInstance3D? _axe;
    private MeshInstance3D? _head;
    private MeshInstance3D? _caster;
    private ShaderMaterial? _casting;
    private float[]? _wholeSkin;
    private Vector4[]? _wholeBones;
    private bool _nearShown = true;
    private bool _seen = true;

    /// <summary>The figure's skeleton and where it stands: place it and pose it, then show it.</summary>
    public FigurePose Pose { get; } = new();

    /// <summary>How many triangles the figure draws near.</summary>
    public int Triangles { get; private set; }

    /// <summary>The figure made from <paramref name="near"/> and, if it's ever seen far off,
    /// <paramref name="far"/>, in the garments and with the face it wears. Its shadow is cast by the
    /// far one, or by <paramref name="caster"/>, a coarse figure never seen, its hands whole where
    /// others are drawn in their places (the player's own gloves): then the near one casts none.</summary>
    public void Build(ClimberKit kit, Outfit outfit, Built near, Built? far, Face? face, Built? caster = null)
    {
        var shader = GD.Load<Shader>("res://shaders/figure.gdshader");
        var body = Material(shader);
        body.SetShaderParameter("fabric", kit.Fabric);
        body.SetShaderParameter("cloth", kit.Cloth);
        _fine.Add(Part(FigureMeshes.Body(near.Body), body));
        Triangles = near.Triangles;
        if (near.Axe is { } axe)
        {
            _axe = Part(FigureMeshes.Body(axe), body);
        }
        if (caster is not null)
        {
            // Its own bones, the hands whole: drawn with a material of its own.
            _casting = new ShaderMaterial { Shader = shader };
            _wholeSkin = new float[_skin.Length];
            _wholeBones = new Vector4[_bones.Length];
            _caster = Part(FigureMeshes.Body(caster.Body), _casting);
        }
        else if (near.Head is { } head)
        {
            // The player's own head, seen from its own eyes: only its shadow.
            _head = Part(FigureMeshes.Body(head), body);
        }
        if (far is not null)
        {
            _far = Part(FigureMeshes.Body(far.Body), body);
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
        _fine.Add(Part(kit.Garments, garment));
        Triangles += kit.GarmentGeometry.Triangles;
        if (face is not null)
        {
            var skin = Material(GD.Load<Shader>("res://shaders/face.gdshader"));
            skin.SetShaderParameter("skin", face.Skin);
            skin.SetShaderParameter("relief", face.Relief);
            skin.SetShaderParameter("oil", face.Oil);
            skin.SetShaderParameter("tint", face.Tint);
            _fine.Add(Part(face.Mesh, skin));
            Triangles += face.Mesh.GetFaces().Length / 3;
        }
        Arrange();
    }

    /// <summary>The figure as it's posed now: in its place, bent by its bones.</summary>
    public void Draw()
    {
        var root = Pose.Root;
        Transform = new Transform3D(new Basis(Vector(root.Ax), Vector(root.Ay), Vector(root.Az)), Vector(root.Origin));
        Pose.Skin(_skin);
        Rows(_skin, _bones);
        foreach (var material in _materials)
        {
            material.SetShaderParameter("bones", _bones);
        }
        if (_casting is not null)
        {
            Pose.Skin(_wholeSkin!, whole: true);
            Rows(_wholeSkin!, _wholeBones!);
            _casting.SetShaderParameter("bones", _wholeBones!);
        }
    }

    /// <summary>Whether the axe is strapped on the pack, or out of it, in the hand (the ice tools', #456).</summary>
    public void AxeOnPack(bool on)
    {
        if (_axe is not null)
        {
            _axe.Visible = on;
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
        Arrange();
    }

    /// <summary>Whether the body is seen, or only its shadow: the player's own, turned from where
    /// they look so far that their eyes would be inside it; Pemba, with the player's eyes inside him.</summary>
    public void Seen(bool seen)
    {
        if (seen == _seen)
        {
            return;
        }
        _seen = seen;
        Arrange();
    }

    /// <summary>Each part shown or not, and casting the shadow or not, as the figure is drawn now:
    /// near or far, seen or not; with a coarse figure for its shadow or without one.</summary>
    private void Arrange()
    {
        var fine = _seen && _nearShown;
        // What casts the shadow while the fine figure is drawn: the coarse one, unseen.
        var stand = _caster ?? _far;
        foreach (var part in _fine)
        {
            part.Visible = stand is null ? _nearShown : fine;
            part.CastShadow = stand is not null ? ShadowCasting.Off : (_seen ? ShadowCasting.On : ShadowCasting.ShadowsOnly);
        }
        if (_head is not null)
        {
            _head.CastShadow = ShadowCasting.ShadowsOnly;
        }
        if (_axe is not null)
        {
            _axe.CastShadow = _seen ? ShadowCasting.On : ShadowCasting.ShadowsOnly;
        }
        if (_far is not null)
        {
            _far.Visible = !_nearShown || _caster is null;
            _far.CastShadow = !_nearShown && _seen ? ShadowCasting.On : ShadowCasting.ShadowsOnly;
        }
        if (_caster is not null)
        {
            _caster.CastShadow = ShadowCasting.ShadowsOnly;
        }
    }

    private static void Rows(float[] skin, Vector4[] bones)
    {
        for (var row = 0; row < bones.Length; row++)
        {
            bones[row] = new Vector4(skin[row * 4], skin[row * 4 + 1], skin[row * 4 + 2], skin[row * 4 + 3]);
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
