using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Content;
using Everest.Core;
using Everest.Core.Climb;
using Everest.Core.Camps;
using Everest.Core.Climbers;
using Everest.Core.Level;
using Everest.World;
using Godot;

namespace Everest.Camps;

/// <summary>
/// The camps in Godot (#454, today's <c>Camps</c>, #314): each camp's own tents where the pitch
/// stands them, with what's in them (<see cref="OwnTent"/>); Base Camp's big dome; and the other
/// expeditions' tents round both camps, drawn many at once, a mesh for each team's colour, each
/// saying whether it's lit inside at night; the photoscanned rocks Base Camp's guy lines are tied
/// to. It is the way into a tent and out of it (<see cref="ITentPassage"/>): the climb asks it
/// each frame, and a frame opens the door of the tent the player is at, shows its inside while
/// they're in it or at its door, lights its lantern and the light inside it, and lights every
/// camp's tents through their flies at night. <see cref="Adaptation"/> is how far the eyes open
/// to the dimmer light inside, for the camera's exposure.
/// </summary>
public sealed partial class Camps : Node3D, ITentPassage, ITentEyes
{
    /// <summary>The render layer the own tents' flies are drawn on (layer 19): seen as everything
    /// is, but casting no shadow of the sun, whose light through them the cloth under them works
    /// out for itself.</summary>
    public const uint FlyLayer = 1u << 18;

    /// <summary>How fine the other teams' tents are cut near: finer than today's, for their doors'
    /// edges to stay sharp from the trail through Base Camp.</summary>
    private static readonly Fineness FarCut = new(36, 18);
    /// <summary>How fine they're cut from afar, and for their shadows.</summary>
    private static readonly Fineness FarCoarse = new(18, 9);
    /// <summary>How near the middle of a team's tents they're drawn at their finest, in metres.</summary>
    private const float FarNear = 40;
    /// <summary>How far apart a team's tents can stand, and a camp's mess domes.</summary>
    private const double TeamApart = 6, DomesApart = 60;
    /// <summary>The stones smaller than this weigh a valance down, too small to cast a shadow worth
    /// drawing: drawn coarser, and casting none.</summary>
    private const double SmallStone = 0.3;
    /// <summary>How much finer than today's Base Camp's own dome is cut, beside the trail.</summary>
    private const int DomeFiner = 3;
    /// <summary>How through a far tent's fly and a dome's the light is.</summary>
    private const float FarThrough = 0.3f;

    private readonly TentWay _way = new();
    private readonly TentWatch _watch = new();
    private readonly List<OwnTent> _own = [];
    private readonly List<ShaderMaterial> _lit = [];
    private LightTable _light = null!;
    private CampSite? _site;
    private Task<Built>? _making;
    private TentShared? _materials;
    private Daylight? _daylight;
    private InTent? _in;
    private Passing? _passing;
    private double _seconds;

    /// <summary>How far the eyes open to the dimmer light inside the tent the player is in, as a
    /// multiplier of the camera's exposure: 1 outside, up to 2.9 inside by day. The climb sets the
    /// exposure from it and from <see cref="Shut"/> (#451).</summary>
    public double Adaptation { get; private set; } = 1;

    /// <summary>How far the eyes are shut, 0 open to 1 napping or asleep in a tent.</summary>
    public double Shut => _watch.Shut;

    // The sound follows the same tents, door movement and stove flame as the picture.
    internal CampSite? Site => _own.Count == 0 ? null : _site;
    internal double? Inside => _passing?.Inside;
    internal bool Burning => _watch.Kit.Burning;

    /// <summary>How many triangles the camps draw, outside, and one tent's inside.</summary>
    public int Triangles { get; private set; }

    public override void _Ready()
    {
        // After the walker and the climbers have put the camera and the bodies where they go.
        ProcessPriority = 15;
        _light = LightTable.Parse(FileAccess.GetFileAsString("res://level/light.json"));
        // EVEREST_LOOK="camps=0" leaves the camps out, to learn what they cost.
        if (Daylight.Look("camps", 1f) <= 0)
        {
            SetProcess(false);
        }
    }

    /// <summary>Stands the camps where <paramref name="site"/> says, building them off the main
    /// thread; they're drawn once they're made.</summary>
    public void Build(CampSite site)
    {
        _site = site;
        _making = Task.Run(() => Make(site));
    }

    public Passing? Pass(double seconds, bool sheltered, InTent? tent, Standing standing)
    {
        var stand = tent is null ? null : _site?.Tent(tent.Camp, tent.Index);
        _in = tent;
        _passing = _way.Advance(seconds, sheltered, stand, standing, tent?.Chore is "melt" or "cook");
        return _passing.Body is null ? null : _passing;
    }

    public override void _Process(double delta)
    {
        _daylight ??= GetNodeOrNull<Daylight>("../Daylight");
        // The camps stand where the level pitches them, once it's laid out.
        if (_site is null && GetNodeOrNull<Level>("../Level") is { Icefall: { } icefall })
        {
            Build(CampSite.Of(icefall.Pitch, icefall.Ground.Drawn.HeightAt));
        }
        if (_own.Count == 0 && !Made())
        {
            return;
        }
        var seconds = Math.Min(delta, 0.1);
        _seconds += seconds;
        var hour = _daylight?.Light ?? _light.At(10);
        var sunHeight = hour.Sun[1];
        var lamps = TentLight.Lamps(sunHeight);
        var day = TentLight.Daylight(sunHeight);
        var (sun, sky, bounce) = SceneLight(hour);
        var shelter = TentLight.Shelter(sun, sky, hour.LightDirection[1]);
        var kit = _watch.Watch(seconds, _in, _passing, lamps);
        var at = _passing?.Tent;
        var shown = _passing is not null && _passing.Passage != Passage.Outside;
        var gust = 0.3 + 0.25 * Math.Sin(_seconds * 0.37) * Math.Sin(_seconds * 0.11 + 1);
        foreach (var tent in _own)
        {
            var here = at is not null && tent.Tent.Pitched.Camp == at.Camp && tent.Tent.Pitched.Index == at.Index;
            tent.Show(here ? _passing!.Open : 0, (here && !kit.Lit ? 0 : 1) * lamps, here && shown, kit, _seconds, gust);
            tent.Light(Vector(sky), Vector(bounce));
        }
        _materials!.Light(Vector(shelter), Vector(sky), Vector(bounce));
        foreach (var material in _lit)
        {
            material.SetShaderParameter("glow", (float)lamps);
            material.SetShaderParameter("sky_light", Vector(sky));
            material.SetShaderParameter("bounce_light", Vector(bounce));
        }
        Adaptation = shown ? TentLight.Adapted(_passing!.Inside, day) : 1;
    }

    /// <summary>The camps drawn, once they're made.</summary>
    private bool Made()
    {
        if (_making is not { IsCompleted: true } making)
        {
            return false;
        }
        if (making.IsFaulted)
        {
            GD.PushError($"The camps weren't made: {making.Exception?.GetBaseException().Message}");
            _making = null;
            SetProcess(false);
            return false;
        }
        Draw(making.Result);
        _making = null;
        return true;
    }

    /// <summary>What's made off the main thread: the own tents and their kit, the dome's cloth and
    /// trim, each far team's tent and the far domes, and the poles' shadows.</summary>
    private sealed record Built(
        TentForm Form,
        TentCloth Cloth,
        PoleShade Poles,
        (CampTent Tent, TentKit Kit)[] Own,
        BigDome Dome,
        Geometry? DomeCloth,
        Geometry? DomeTrim,
        IReadOnlyList<Stone> DomeStones,
        Geometry FarDome,
        (int Colour, Geometry Fine, Geometry Coarse)[] FarFlies);

    private static Built Make(CampSite site)
    {
        var sizes = new TentFacts(new KnowledgeBase(KnowledgeFiles.All)).Sizes;
        var form = new TentForm(sizes);
        var cloth = new TentCloth(form);
        var modelled = ResourceLoader.Exists(CampModels.Pack);
        var drawStones = !CampModels.Rocks.Any(rock => ResourceLoader.Exists(rock.File));
        var own = site.Tents
            .Select(stand => (new CampTent(stand, form, cloth, site.Ground, drawStones), new TentKit(form, stand.Camp == "base-camp", modelled)))
            .ToArray();
        var dome = new BigDome(sizes.Dome.Width, sizes.Dome.Height);
        Geometry? domeCloth = null, domeTrim = null;
        IReadOnlyList<Stone> domeStones = [];
        if (site.Dome is { } stood)
        {
            var world = TentFrame.World(stood.At, stood.Heading);
            double Ground(double x, double z)
            {
                var point = world.Point(new V3(x, 0, z));
                return site.Ground(point.X, point.Z) - stood.At.Y;
            }
            domeCloth = dome.Cloth(finer: DomeFiner);
            domeTrim = dome.Trim(Ground, drawStones);
            domeStones = drawStones ? [] : dome.Stones(Ground);
        }
        var flies = site.Far.Where(far => !far.Big).Select(far => far.Colour).Distinct()
            .Select(colour => (colour, cloth.Fly(FarCut, false, colour), cloth.Fly(FarCoarse, false, colour)))
            .ToArray();
        return new Built(form, cloth, cloth.PoleShadeOf(), own, dome, domeCloth, domeTrim, domeStones, dome.Cloth(), flies);
    }

    private void Draw(Built made)
    {
        var creases = Creases();
        _materials = new TentShared(made.Poles, creases);
        var pack = CampModels.Load(CampModels.Pack);
        var materials = _materials.Shared(pack);
        var triangles = 0;
        foreach (var (tent, kit) in made.Own)
        {
            var node = new OwnTent();
            AddChild(node);
            node.Build(tent, kit, made.Cloth, made.Form, made.Poles, materials, pack);
            _own.Add(node);
            triangles += tent.Triangles.Outside;
        }
        triangles += made.Own.Select(own => own.Tent.Triangles.Inside + own.Kit.Triangles).DefaultIfEmpty(0).Max();
        var stones = made.Own.Select(own => (own.Tent.World, own.Tent.Pitched.Heading, own.Tent.Stones)).ToList();
        if (_site!.Dome is { } dome)
        {
            stones.Add((TentFrame.World(dome.At, dome.Heading), dome.Heading, made.DomeStones));
        }
        triangles += Rocks(stones);
        if (_site!.Dome is { } stood && made.DomeCloth is { } cloth && made.DomeTrim is { } trim)
        {
            var placed = new Node3D { Name = "Dome", Transform = OwnTent.Placed(TentFrame.World(stood.At, stood.Heading)) };
            AddChild(placed);
            var fly = Fly("tent_fly", FarThrough, made.Dome.Lamp, byOwn: true, each: false, creases);
            placed.AddChild(new MeshInstance3D { Name = "Cloth", Mesh = CampMeshes.Cloth(cloth), MaterialOverride = fly });
            placed.AddChild(new MeshInstance3D { Name = "Trim", Mesh = CampMeshes.Solid(trim), MaterialOverride = materials.ClothOut, VisibilityRangeEnd = 260 });
            triangles += cloth.Triangles + trim.Triangles;
        }
        triangles += Others(made, creases);
        Triangles = triangles;
        // The sun's shadows leave the own tents' flies out.
        if (_daylight is not null)
        {
            _daylight.Sun.ShadowCasterMask &= ~FlyLayer;
        }
        GD.Print($"Everest Godot test: the camps, {_own.Count} own tents and {_site.Far.Count} others, {Triangles} triangles");
    }

    /// <summary>The other expeditions' tents, each team's drawn at once and their mess domes round
    /// each camp, each lit or not at night: a team near its finest, from afar coarser and plainer,
    /// and its shadow from the coarser cut; how many triangles, near.</summary>
    private int Others(Built made, Texture2D creases)
    {
        var triangles = 0;
        var tentLamp = new V3(0, 0.6, -2);
        var near = Fly("tent_far", FarThrough, tentLamp, byOwn: false, each: true, creases);
        var far = Fly("tent_far_plain", FarThrough, tentLamp, byOwn: false, each: true, creases);
        var meshes = new Dictionary<Geometry, Mesh>();
        Mesh Of(Geometry geometry) => meshes.TryGetValue(geometry, out var mesh) ? mesh : meshes[geometry] = CampMeshes.Cloth(geometry);
        var teams = FarTeams.Of(_site!.Far.Where(stand => !stand.Big), TeamApart);
        for (var index = 0; index < teams.Count; index++)
        {
            var team = teams[index];
            var cut = made.FarFlies.First(fly => fly.Colour == team[0].Colour);
            var node = Placed($"Team{index}", team);
            node.AddChild(Many("Near", Of(cut.Fine), team, near, GeometryInstance3D.ShadowCastingSetting.Off, end: FarNear));
            node.AddChild(Many("Far", Of(cut.Coarse), team, far, GeometryInstance3D.ShadowCastingSetting.Off, begin: FarNear));
            node.AddChild(Many("Shadow", Of(cut.Coarse), team, far, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly));
            triangles += cut.Fine.Triangles * team.Count;
        }
        var domes = Fly("tent_far", FarThrough, made.Dome.Lamp, byOwn: true, each: true, creases);
        var camps = FarTeams.Of(_site.Far.Where(stand => stand.Big), DomesApart);
        for (var index = 0; index < camps.Count; index++)
        {
            Placed($"Domes{index}", camps[index]).AddChild(Many("Cloth", Of(made.FarDome), camps[index], domes, GeometryInstance3D.ShadowCastingSetting.On));
            triangles += made.FarDome.Triangles * camps[index].Count;
        }
        return triangles;

        // A group's node at its middle, for what it draws to be as far from the eyes as it is.
        Node3D Placed(string name, IReadOnlyList<FarStand> group)
        {
            var node = new Node3D { Name = name, Position = Vector(FarTeams.Middle(group)) };
            AddChild(node);
            return node;
        }
    }

    /// <summary>A group's tents drawn at once, from its middle, each saying whether it's lit; seen
    /// from <paramref name="begin"/> metres away to <paramref name="end"/> (0 for no end).</summary>
    private static MultiMeshInstance3D Many(string name, Mesh mesh, IReadOnlyList<FarStand> group, Material material, GeometryInstance3D.ShadowCastingSetting shadow, float begin = 0, float end = 0)
    {
        var middle = Vector(FarTeams.Middle(group));
        var many = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = mesh,
            InstanceCount = group.Count,
        };
        for (var at = 0; at < group.Count; at++)
        {
            var placed = OwnTent.Placed(TentFrame.World(group[at].At, group[at].Heading));
            many.SetInstanceTransform(at, placed with { Origin = placed.Origin - middle });
            many.SetInstanceCustomData(at, new Color(group[at].Lit ? 1 : 0, 0, 0, 0));
        }
        // The switch from the near cut to the far one waits a few metres past where it's due, for a
        // climber walking at the line not to see the tents flicker between them.
        return new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = many,
            MaterialOverride = material,
            CastShadow = shadow,
            VisibilityRangeBegin = begin,
            VisibilityRangeBeginMargin = begin > 0 ? 4 : 0,
            VisibilityRangeEnd = end,
            VisibilityRangeEndMargin = end > 0 ? 4 : 0,
        };
    }

    /// <summary>The stones by Base Camp's tents and its dome from photographs, each rock's model
    /// drawn as many times as the stones it stands for, sat a little into the ground: the guy lines'
    /// stones as the model is, casting their shadows, and the small ones along the valances from a
    /// coarser cut of it, casting none; how many triangles.</summary>
    private int Rocks(IReadOnlyList<(Affine World, double Heading, IReadOnlyList<Stone> Stones)> tents)
    {
        var models = CampModels.Rocks.Select(rock => CampModels.Load(rock.File, rock.Tint, rock.Grey)).Where(model => model is not null).Select(model => model!).ToArray();
        if (models.Length == 0)
        {
            return 0;
        }
        var placed = models.Select(_ => (Big: new List<Transform3D>(), Small: new List<Transform3D>())).ToArray();
        for (var index = 0; index < tents.Count; index++)
        {
            var tent = tents[index];
            for (var count = 0; count < tent.Stones.Count; count++)
            {
                var (at, size, turn) = tent.Stones[count];
                var which = (index + count) % models.Length;
                var model = models[which];
                var longest = Math.Max(Math.Max(model.Size.X, model.Size.Z), 0.001f);
                var scale = (float)size / longest;
                var world = tent.World.Point(at);
                var lift = (model.Bottom - model.Size.Y * 0.18f) * scale;
                var basis = new Basis(Vector3.Up, (float)(turn + tent.Heading)).Scaled(new Vector3(scale, scale * 0.9f, scale));
                (size < SmallStone ? placed[which].Small : placed[which].Big).Add(new Transform3D(basis, Vector(world) + new Vector3(0, lift, 0)) * model.Own);
            }
        }
        var triangles = 0;
        for (var which = 0; which < models.Length; which++)
        {
            var model = models[which];
            triangles += Stones($"Rocks{which}", model.Mesh, placed[which].Big, GeometryInstance3D.ShadowCastingSetting.On);
            triangles += Stones($"Pebbles{which}", CampModels.Coarser(model.Mesh, 2), placed[which].Small, GeometryInstance3D.ShadowCastingSetting.Off);

            int Stones(string name, Mesh mesh, List<Transform3D> where, GeometryInstance3D.ShadowCastingSetting shadow)
            {
                if (where.Count == 0)
                {
                    return 0;
                }
                var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = where.Count };
                for (var at = 0; at < where.Count; at++)
                {
                    many.SetInstanceTransform(at, where[at]);
                }
                AddChild(new MultiMeshInstance3D { Name = name, Multimesh = many, MaterialOverride = model.Material, CastShadow = shadow, VisibilityRangeEnd = 150 });
                return CampModels.Triangles(mesh) * where.Count;
            }
        }
        return triangles;
    }

    /// <summary>A far tent's or a dome's cloth, lit inside at night with every lamp.</summary>
    private ShaderMaterial Fly(string shader, float through, V3 lamp, bool byOwn, bool each, Texture2D creases)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
        material.SetShaderParameter("through", through);
        material.SetShaderParameter("lamp_own", Vector(lamp));
        material.SetShaderParameter("by_own", byOwn);
        material.SetShaderParameter("glow_each", each);
        material.SetShaderParameter("creases", creases);
        if (shader != "tent_far_plain") material.SetShaderParameter("fabric_scan", GD.Load<TextureLayered>("res://climbers/cloth/cloth.jpg"));
        _lit.Add(material);
        return material;
    }

    /// <summary>The creases of cloth pulled over poles, as a normal map that tiles.</summary>
    private static Texture2D Creases() => new NoiseTexture2D
    {
        Width = 512,
        Height = 512,
        Seamless = true,
        AsNormalMap = true,
        BumpStrength = 3.5f,
        GenerateMipmaps = true,
        Noise = new FastNoiseLite
        {
            NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin,
            Frequency = 0.011f,
            FractalType = FastNoiseLite.FractalTypeEnum.Ridged,
            FractalOctaves = 3,
            Seed = 454,
        },
    };

    /// <summary>The scene's light as the weather has it now (#450): the sun's as it reaches the
    /// ground through the cloud, the sky's from all round, and the snow's thrown back; the clear
    /// day's by the hour where there's no sky yet.</summary>
    private (V3 Sun, V3 Sky, V3 Bounce) SceneLight(LightTable.Hour hour)
    {
        if (_daylight?.Air?.Sky?.SkyMaterial is not ShaderMaterial sky)
        {
            return (V(hour.LightColor), V(hour.Sky), V(hour.Bounce));
        }
        var light = _daylight.Sun;
        var colour = light.LightColor.SrgbToLinear();
        var energy = light.Visible ? light.LightEnergy : 0;
        return (
            new V3(colour.R * energy, colour.G * energy, colour.B * energy),
            V(sky.GetShaderParameter("sky_light").AsVector3()),
            V(sky.GetShaderParameter("bounce").AsVector3()));
    }

    private static V3 V(double[] rgb) => new(rgb[0], rgb[1], rgb[2]);

    private static V3 V(Vector3 rgb) => new(rgb.X, rgb.Y, rgb.Z);

    private static Vector3 Vector(V3 at) => OwnTent.Vector(at);
}

/// <summary>The materials every own tent shares, and the light set on them each frame.</summary>
internal sealed class TentShared
{
    private readonly ShaderMaterial _inner;
    private readonly ShaderMaterial[] _sheltered;
    private readonly Texture2D _creases;
    private readonly ShaderMaterial _clothOut, _metalOut, _clothIn, _metalIn, _glow, _steam;

    public TentShared(PoleShade poles, Texture2D creases)
    {
        _creases = creases;
        _inner = Material("tent_inner");
        var image = Image.CreateFromData(poles.Columns, poles.Rows, false, Image.Format.R8, poles.Texels);
        _inner.SetShaderParameter("poles", ImageTexture.CreateFromImage(image));
        _inner.SetShaderParameter("poles_on", new Vector3((float)poles.From, (float)poles.Length, (float)poles.Dark));
        var tub = new Color((uint)((TentCloth.TubGrey << 8) | 0xff)).SrgbToLinear();
        _inner.SetShaderParameter("tub", new Vector4(tub.R, tub.G, tub.B, (float)TentCloth.Tub));
        _inner.SetShaderParameter("creases", creases);
        _inner.SetShaderParameter("fabric_scan", GD.Load<TextureLayered>("res://climbers/cloth/cloth.jpg"));
        _clothOut = Kit(metal: 0, indoors: 0);
        _metalOut = Kit(metal: 1, indoors: 0);
        _clothIn = Kit(metal: 0, indoors: 1);
        _metalIn = Kit(metal: 1, indoors: 1);
        _glow = Material("tent_glow");
        _steam = Material("tent_steam");
        _sheltered = [_inner, _clothIn, _metalIn];
    }

    private ShaderMaterial? _pack;

    public TentMaterials Shared(CampModel? pack)
    {
        if (pack is not null)
        {
            _pack = (ShaderMaterial)pack.Material.Duplicate();
            _pack.SetShaderParameter("indoors", 1f);
        }
        return new TentMaterials(_inner, _clothOut, _metalOut, _clothIn, _metalIn, _glow, _steam, _pack, _creases);
    }

    /// <summary>The light inside: what comes through the fly from all round above, the sky's and
    /// the snow's.</summary>
    public void Light(Vector3 shelter, Vector3 sky, Vector3 bounce)
    {
        foreach (var material in _sheltered)
        {
            material.SetShaderParameter("shelter", shelter);
        }
        _pack?.SetShaderParameter("shelter", shelter);
        _inner.SetShaderParameter("sky_light", sky);
        _inner.SetShaderParameter("bounce_light", bounce);
        _steam.SetShaderParameter("light_colour", shelter * 0.62f + sky * 0.2f);
    }

    private static ShaderMaterial Kit(float metal, float indoors)
    {
        var material = Material("tent_kit");
        material.SetShaderParameter("metal", metal);
        material.SetShaderParameter("indoors", indoors);
        return material;
    }

    private static ShaderMaterial Material(string shader) => new() { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
}
