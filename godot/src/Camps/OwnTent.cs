using System;
using System.Linq;
using Everest.Core.Camps;
using Everest.Core.Climbers;
using Godot;

namespace Everest.Camps;

/// <summary>The materials every own tent shares: the inner tent's, the kit's inside and out, the
/// stove's and the lantern's glow, the steam's.</summary>
internal sealed record TentMaterials(
    ShaderMaterial Inner,
    ShaderMaterial ClothOut,
    ShaderMaterial MetalOut,
    ShaderMaterial ClothIn,
    ShaderMaterial MetalIn,
    ShaderMaterial Glow,
    ShaderMaterial Steam,
    ShaderMaterial? Pack,
    Texture2D Creases);

/// <summary>
/// One of a camp's own tents as the engine draws it (#454, today's <c>CampTent</c> with its
/// <c>TentKit</c>): its fly and door, the zip and its puller, the guy lines with their stones or
/// stakes, the snow banked round it, what lies by it; and its inside, shown while the player is in
/// it or at its door: the inner tent and its door, the floor, the kit, the stove's flame and the
/// steam off the pot, the lantern lit. The fly casts no shadow of the sun (the light through it
/// is worked out by the cloth under it, <c>tent_inner.gdshader</c>): unseen copies of the inner
/// tent cast the tent's shadow, shown inside or not, and of the vestibules' cloth theirs.
/// </summary>
internal sealed partial class OwnTent : Node3D
{
    /// <summary>How far off the small things of a tent are drawn, metres: the zip, its puller, the
    /// stakes, the sleeves.</summary>
    private const float Small = 70;
    /// <summary>How far off the guy lines, the stones and what lies by the tent are drawn.</summary>
    private const float Near = 220;

    private CampTent _tent = null!;
    private ShaderMaterial _fly = null!;
    private ArrayMesh _door = null!;
    private ArrayMesh _innerDoor = null!;
    private MeshInstance3D _innerDoorShown = null!;
    private MeshInstance3D _innerDoorShadow = null!;
    private MeshInstance3D _puller = null!;
    private Node3D _inside = null!;
    private MeshInstance3D _flame = null!;
    private MeshInstance3D _globe = null!;
    private MeshInstance3D _boots = null!;
    private MeshInstance3D[] _pouches = [];
    private MeshInstance3D[] _canisters = [];
    private MultiMeshInstance3D _steam = null!;
    private OmniLight3D _lantern = null!;
    private double _opened = -1;

    public CampTent Tent => _tent;

    /// <summary>Builds the tent from its shapes, already made off the main thread.</summary>
    public void Build(CampTent tent, TentKit kit, TentCloth cloth, TentForm form, PoleShade poles, TentMaterials materials, CampModel? pack)
    {
        _tent = tent;
        Name = $"{tent.Pitched.Camp}-{tent.Pitched.Index}";
        Transform = Placed(tent.World);
        _fly = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/tent_fly.gdshader") };
        _fly.SetShaderParameter("through", 0.36f);
        _fly.SetShaderParameter("lamp_own", Vector(tent.LanternOwn));
        _fly.SetShaderParameter("creases", materials.Creases);
        _fly.SetShaderParameter("fabric_scan", GD.Load<TextureLayered>("res://climbers/cloth/cloth.jpg"));
        Add("Fly", CampMeshes.Cloth(tent.Fly), _fly, GeometryInstance3D.ShadowCastingSetting.Off, Camps.FlyLayer);
        // The vestibules' cloth, out of the inner tent's shadow, casting the sun's shadow alone.
        var (from, to) = form.Room;
        Add("Vestibules", CampMeshes.Cloth(tent.Fly, (along, _) => along <= from + 0.02 || along >= to - 0.02), _fly, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly);
        _door = CampMeshes.Cloth(tent.Door);
        Add("Door", _door, _fly, GeometryInstance3D.ShadowCastingSetting.Off, Camps.FlyLayer);
        _puller = Add("Puller", CampMeshes.Solid(tent.PullerShape), materials.ClothOut, GeometryInstance3D.ShadowCastingSetting.Off, range: Small);
        Add("Zip", CampMeshes.Solid(tent.ZipLine), materials.ClothOut, GeometryInstance3D.ShadowCastingSetting.Off, range: Small);
        Add("Outside", CampMeshes.Solid(tent.Outside), materials.ClothOut, GeometryInstance3D.ShadowCastingSetting.On, range: Near);
        Add("Sleeves", CampMeshes.Solid(tent.Sleeves), materials.ClothOut, GeometryInstance3D.ShadowCastingSetting.Off, range: Small);
        if (tent.Stakes is { } stakes)
        {
            Add("Stakes", CampMeshes.Solid(stakes), materials.MetalOut, GeometryInstance3D.ShadowCastingSetting.Off, range: Small);
        }

        // The inner tent and its door cast the tent's shadow, whether its inside is shown or not.
        var inner = CampMeshes.Cloth(tent.Inner);
        _innerDoor = CampMeshes.Cloth(tent.InnerDoor);
        Add("InnerShadow", inner, materials.Inner, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly);
        _innerDoorShadow = Add("InnerDoorShadow", _innerDoor, materials.Inner, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly);

        _inside = new Node3D { Name = "Inside", Visible = false };
        AddChild(_inside);
        Add("Inner", inner, materials.Inner, GeometryInstance3D.ShadowCastingSetting.Off, parent: _inside);
        _innerDoorShown = Add("InnerDoor", _innerDoor, materials.Inner, GeometryInstance3D.ShadowCastingSetting.Off, parent: _inside);
        Add("Floor", CampMeshes.Cloth(tent.Floor), materials.Inner, GeometryInstance3D.ShadowCastingSetting.Off, parent: _inside);
        Add("Cloth", CampMeshes.Solid(kit.Cloth), materials.ClothIn, GeometryInstance3D.ShadowCastingSetting.On, parent: _inside);
        Add("Metal", CampMeshes.Solid(kit.Metal), materials.MetalIn, GeometryInstance3D.ShadowCastingSetting.On, parent: _inside);
        _flame = Add("Flame", CampMeshes.Solid(kit.Flame), materials.Glow, GeometryInstance3D.ShadowCastingSetting.Off, parent: _inside);
        _globe = Add("Globe", CampMeshes.Solid(kit.Globe), materials.Glow, GeometryInstance3D.ShadowCastingSetting.Off, parent: _inside);
        _boots = Add("Boots", CampMeshes.Solid(kit.Boots), materials.ClothIn, GeometryInstance3D.ShadowCastingSetting.On, parent: _inside);
        _pouches = kit.Pouches.Select((pouch, at) => Add($"Pouch{at}", CampMeshes.Solid(pouch), materials.ClothIn, GeometryInstance3D.ShadowCastingSetting.Off, parent: _inside)).ToArray();
        _canisters = kit.Canisters.Select((canister, at) => Add($"Canister{at}", CampMeshes.Solid(canister), materials.MetalIn, GeometryInstance3D.ShadowCastingSetting.Off, parent: _inside)).ToArray();
        if (pack is not null)
        {
            var model = new MeshInstance3D { Name = "Pack", Mesh = pack.Mesh, MaterialOverride = materials.Pack ?? pack.Material, Transform = Placed(TentKit.PackStanding()) * pack.Own };
            _inside.AddChild(model);
        }
        _steam = Steam(kit.Steam, materials.Steam);
        _inside.AddChild(_steam);
        _lantern = new OmniLight3D
        {
            Name = "Lantern",
            Position = Vector(tent.LanternOwn) + new Vector3(0, -0.06f, 0),
            // Godot takes a light's colour as sRGB: today's lantern's, in linear light.
            LightColor = new Color(1f, 0.84f, 0.6f).LinearToSrgb(),
            LightEnergy = 0.22f,
            OmniRange = 3.6f,
            OmniAttenuation = 2f,
            ShadowEnabled = false,
            LightSpecular = 0.3f,
            Visible = false,
        };
        _inside.AddChild(_lantern);
        Open(0);
    }

    /// <summary>A frame: the door open so far, the tent lit inside through its fly (0 to 1, already
    /// times how dark it is), its inside shown or not, and what's in it, <paramref name="seconds"/>
    /// into the picture.</summary>
    public void Show(double open, double glow, bool insideShown, KitState kit, double seconds, double gust)
    {
        Open(open);
        _fly.SetShaderParameter("glow", (float)glow);
        _fly.SetShaderParameter("gust", (float)gust);
        _inside.Visible = insideShown;
        if (!insideShown)
        {
            return;
        }
        _flame.Visible = kit.Burning;
        _flame.Scale = new Vector3(1, (float)TentKit.Flicker(seconds), 1);
        _globe.Visible = kit.Lit;
        _lantern.Visible = kit.Lit;
        _boots.Visible = kit.Home;
        for (var at = 0; at < _pouches.Length; at++)
        {
            _pouches[at].Visible = at < kit.Meals;
        }
        for (var at = 0; at < _canisters.Length; at++)
        {
            _canisters[at].Visible = at < kit.Canisters;
        }
        _steam.Visible = kit.Steam > 0.01;
        ((ShaderMaterial)_steam.MaterialOverride).SetShaderParameter("amount", (float)kit.Steam);
    }

    /// <summary>The fly's own colours set from the light: the sky's and the snow's.</summary>
    public void Light(Vector3 sky, Vector3 bounce)
    {
        _fly.SetShaderParameter("sky_light", sky);
        _fly.SetShaderParameter("bounce_light", bounce);
    }

    private void Open(double open)
    {
        if (!_tent.Open(open) && _opened >= 0)
        {
            return;
        }
        _opened = open;
        CampMeshes.Remake(_door, _tent.Door);
        CampMeshes.Remake(_innerDoor, _tent.InnerDoor);
        _innerDoorShown.Visible = _tent.InnerDoorShown;
        _innerDoorShadow.Visible = _tent.InnerDoorShown;
        var puller = _tent.Puller;
        _puller.Transform = new Transform3D(new Basis(new Quaternion((float)puller.Turn.X, (float)puller.Turn.Y, (float)puller.Turn.Z, (float)puller.Turn.W)), Vector(puller.At));
        _puller.Visible = puller.Shown;
    }

    private MeshInstance3D Add(string name, Mesh mesh, Material material, GeometryInstance3D.ShadowCastingSetting shadows, uint layers = 1, float range = 0, Node3D? parent = null)
    {
        var instance = new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
            CastShadow = shadows,
            Layers = layers,
            VisibilityRangeEnd = range,
        };
        (parent ?? this).AddChild(instance);
        return instance;
    }

    /// <summary>The steam's puffs, one instance each, standing where each starts, its seed in its
    /// own number.</summary>
    private static MultiMeshInstance3D Steam(Core.Camps.Steam steam, ShaderMaterial material)
    {
        var puffs = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = CampMeshes.Quad(),
            InstanceCount = steam.Starts.Length,
        };
        for (var puff = 0; puff < steam.Starts.Length; puff++)
        {
            puffs.SetInstanceTransform(puff, new Transform3D(Basis.Identity, Vector(steam.Starts[puff])));
            puffs.SetInstanceCustomData(puff, new Color(steam.Seeds[puff], 0, 0, 0));
        }
        return new MultiMeshInstance3D
        {
            Name = "Steam",
            Multimesh = puffs,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
            // The puffs rise from where they start: bounds wide enough for all of it.
            CustomAabb = new Aabb(new Vector3(-0.5f, -0.2f, -0.5f), new Vector3(1, 1, 1)),
        };
    }

    internal static Vector3 Vector(V3 at) => new((float)at.X, (float)at.Y, (float)at.Z);

    internal static Transform3D Placed(Affine affine) => new(
        new Basis(Vector(affine.Ax), Vector(affine.Ay), Vector(affine.Az)),
        Vector(affine.Origin));
}
