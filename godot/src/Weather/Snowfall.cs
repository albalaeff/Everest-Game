using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Everest.Content;
using Everest.Core;
using Everest.Simulation;
using Everest.Walking;
using Everest.World;
using Godot;

namespace Everest.Weather;

/// <summary>
/// The snow in the air round the eye (#407), by the weather and the wind of the hour: the snow
/// that falls, slanting in the wind and driven as streaks in a gale; the ice crystals glittering in
/// a clear, calm, cold morning; the snow the wind lifts off the glacier, snaking along its top in
/// ribbons and over the eyes in a storm; the spindrift streaming off the ice towers' tops and the
/// crevasses' lips; and the plumes off the summits in the jet stream. All of it is drawn on the
/// graphics card (`shaders/snowfall.gdshader`, `shaders/spindrift.gdshader`), lit by the scene's
/// own light; this node only works out the weather and the wind each frame and hands them over.
///
/// The scene's one node of the snow: it finds the level, the light and the eyes Main has built by
/// their names, and bakes the glacier's top from the level's meshes once, on another thread. Until
/// the game's own weather comes over (#399), EVEREST_WEATHER picks the weather (clear, cloud, snow,
/// wind or storm; clear when it isn't set), and EVEREST_SNOW how much of the snow is drawn (1 all
/// of it, 0.5 half, 0 none). In the walk, keys 1 to 5 change the weather.
/// </summary>
public sealed partial class Snowfall : Node3D
{
    /// <summary>How long the sky takes to turn from one weather to the next, in seconds.</summary>
    private const double Change = 4;

    /// <summary>How long the eye takes a grain in, in seconds: a frame's time at 60 a second, so a
    /// grain that crosses the view faster than the eye can follow is a streak from where it was the
    /// frame before to where it is, and the streaks of one frame meet the next's.</summary>
    private const float Shutter = 1f / 60;

    /// <summary>The most lips streaming at once, as the spindrift shader holds them.</summary>
    private const int MostLips = 48;

    /// <summary>How many of the valley's summits stream plumes, and the fewest metres between two.</summary>
    private const int Summits = 12;
    private const double SummitSpacing = 400;

    /// <summary>How far round the ice towers' field the glacier's top is baked, in metres.</summary>
    private const float Around = 90;

    /// <summary>Lips streaming farther from the eye than this, in metres, give way to nearer ones.</summary>
    private const float LipReach = 150;

    /// <summary>How long a lip takes to start or stop streaming as the eye nears or leaves it, in
    /// seconds, and how often the nearest are chosen again.</summary>
    private const float LipFade = 1.5f;
    private const double ChooseEvery = 0.25;

    /// <summary>The eddies' clock wraps where every eddy's sine has come round (their speeds are
    /// whole quarters of a radian a second), and the puffs' clock each minute.</summary>
    private const double EddyTurn = 8 * Math.PI;
    private const double PuffTurn = 60;

    private Daylight _daylight = null!;
    private Walker _walker = null!;
    private KnowledgeBase _knowledge = null!;
    private IcefallWind _wind = null!;
    private IcefallAir _air = null!;
    private bool _built;
    private bool _walking;
    private float _amount = 1;
    /// <summary>The sky turning from one weather to the next, as the core's weather will hand it
    /// over (<see cref="ITurningSky"/>).</summary>
    private SkyTurn _sky = new(HazardWeather.Clear, HazardWeather.Clear, 1);
    private double _seconds;

    private readonly List<ShaderMaterial> _materials = [];
    private readonly List<ShaderMaterial> _puffMaterials = [];
    private readonly List<Falling> _falling = [];
    private Falling _crystals = null!;
    private FlakeField _drift = null!;

    /// <summary>The fields of soft puffs that ride the glacier's top or fade where they meet it.</summary>
    private readonly List<FlakeField> _softOnTheSurface = [];
    private Vector2 _drifted;
    private Vector2 _ribbonsMoved;
    private FlakeField _plumes = null!;
    private FlakeField _summitPlumes = null!;

    private Task<Glacier>? _baking;
    private Glacier? _glacier;
    private Task<(HeightGrid Shade, Vector3 Towards)>? _shading;
    private ImageTexture? _shade;
    private Vector3 _shadedFor;
    private readonly Slot[] _slots = Enumerable.Repeat(new Slot(-1, 0, false), MostLips).ToArray();
    private readonly Vector4[] _lips = new Vector4[MostLips];
    private readonly Vector4[] _summits = new Vector4[MostLips];
    private double _chosen = double.NegativeInfinity;

    private Vector3 _eye;
    private Vector3 _eyeVelocity;
    private bool _eyeKnown;
    private Label? _label;
    private double _told = double.NegativeInfinity;

    /// <summary>The glacier's top round the route, the lips the up-valley wind blows snow off, and
    /// the valley's summits.</summary>
    private sealed record Glacier(TopSurface Surface, IReadOnlyList<TopSurface.Lip> Lips, IReadOnlyList<TopSurface.Lip> Summits);

    /// <summary>One of the lips streaming now: which, how much it shows, and whether it's still
    /// among the nearest.</summary>
    private record struct Slot(int Lip, float Shown, bool Wanted);

    /// <summary>A box of falling grains round the eye, and how far the air and their fall have
    /// carried them, kept within four boxes.</summary>
    private sealed class Falling(FlakeField field, float box, float scale)
    {
        public FlakeField Field { get; } = field;
        public float Box { get; } = box;
        /// <summary>How much bigger a grain is drawn than it is: a far box's grain stands for the
        /// many more there are than it holds.</summary>
        public float Scale { get; } = scale;
        public Vector3 Moved { get; private set; }

        /// <summary>A veil's size across, smallest to largest, in metres; none for grains, which
        /// are as big as the weather's.</summary>
        public Vector2? Veil { get; set; }

        public void Carry(Vector3 wind, float fall, float seconds)
        {
            var moved = Moved + new Vector3(wind.X, fall, wind.Z) * seconds;
            var wrap = 4 * Box;
            Moved = new Vector3(Mathf.PosMod(moved.X, wrap), Mathf.PosMod(moved.Y, wrap), Mathf.PosMod(moved.Z, wrap));
        }
    }

    public override void _Ready()
    {
        // After the walk and the benchmark have moved the eyes this frame.
        ProcessPriority = 100;
        // Main builds the level, the light and the eyes in its own _Ready, which comes after this one.
        Callable.From(Build).CallDeferred();
    }

    private void Build()
    {
        _amount = Amount();
        if (_amount <= 0)
        {
            return;
        }
        var main = GetParent();
        _daylight = main.GetNode<Daylight>("Daylight");
        _walker = main.GetNode<Walker>("Walker");
        var level = main.GetNode<Level>("Level");
        _walking = !main.HasNode("Benchmark");
        _knowledge = new KnowledgeBase(KnowledgeFiles.All);
        _wind = new IcefallWind(_knowledge);
        _air = new IcefallAir(_knowledge);
        var weather = StartingWeather();
        _sky = new SkyTurn(weather, weather, 1);

        var snowfall = GD.Load<Shader>("res://shaders/snowfall.gdshader");
        var spindrift = GD.Load<Shader>("res://shaders/spindrift.gdshader");
        // Two boxes of falling grains, the farther box's fewer for its size but drawn bigger,
        // coming in where the nearer box's thin out; past them, veils: soft puffs of the many
        // grains too small to see one by one, which a heavy fall far off is made of.
        _falling.Add(Fall(snowfall, "Near", 30000, 4071, box: 7, scale: 1, nearest: 0.25f, opacity: 0.9f, order: 2));
        _falling.Add(Fall(snowfall, "Middle", 20000, 4072, box: 20, scale: 1.5f, nearest: 1.5f, opacity: 0.85f, order: 1));
        // A grain a hand's breadth from the headlamp is a blur, not a star.
        _falling[0].Field.Uniform("lamp_nearest", 0.75f);
        var veils = Fall(snowfall, "Veils", 1500, 4073, box: 60, scale: 1, nearest: 10, opacity: 0.045f, order: 0);
        veils.Veil = new Vector2(1f, 2.5f);
        veils.Field.Uniform("size", veils.Veil.Value);
        veils.Field.Uniform("soft", 1f);
        veils.Field.Uniform("through", 0.5f);
        veils.Field.Uniform("diffuse", 0.6f);
        veils.Field.Uniform("stretch", 1f);
        veils.Field.Uniform("spread", 0f);
        veils.Field.Uniform("ground_fade", 0.6f);
        veils.Field.Uniform("lamp_nearest", 4f);
        veils.Field.Uniform("lamp_share", 0.35f);
        _falling.Add(veils);
        _softOnTheSurface.Add(veils.Field);
        _crystals = Fall(snowfall, "Crystals", 6000, 4074, box: 8, scale: 1, nearest: 0.2f, opacity: 1, order: 2.5f);
        _crystals.Field.Uniform("glints", 1f);

        // The drifting snow: veils riding the glacier's top in ribbons.
        _drift = Field(snowfall, "Drift", 3000, 4075, order: 1.5f);
        _drift.Uniform("on_ground", true);
        _drift.Uniform("box", 30f);
        _drift.Uniform("nearest", 2f);
        _drift.Uniform("opacity", 0.15f);
        _drift.Uniform("through", 0.5f);
        _drift.Uniform("diffuse", 0.6f);
        _drift.Uniform("soft", 1f);
        _drift.Uniform("stretch", 0.9f);
        _drift.Uniform("spread", 0f);
        _drift.Uniform("size", new Vector2(0.15f, 0.5f));
        _drift.Uniform("ribbons", Ribbons());
        _drift.Uniform("ground_fade", 0.25f);
        _drift.Uniform("lamp_nearest", 3f);
        _drift.Uniform("lamp_share", 0.35f);
        _softOnTheSurface.Add(_drift);
        _drift.Visible = false;

        // Spindrift off the lips, short plumes of puffs; and the summits' plumes, a kilometre long.
        _plumes = Field(spindrift, "Plumes", MostLips * 32, 4076, order: 0.5f, groups: MostLips);
        _puffMaterials.Add(_plumes.Material);
        _plumes.Uniform("groups", (float)MostLips);
        _plumes.Uniform("diffuse", 0.5f);
        _plumes.Uniform("opacity", 0.45f);
        _plumes.Uniform("stretch", 1.5f);
        _plumes.Uniform("ground_fade", 0.5f);
        _plumes.Uniform("lamp_nearest", 4f);
        _plumes.Uniform("lamp_share", 0.35f);
        _softOnTheSurface.Add(_plumes);
        _plumes.Visible = false;
        _summitPlumes = Field(spindrift, "SummitPlumes", Summits * 128, 4077, order: -1, groups: Summits);
        _puffMaterials.Add(_summitPlumes.Material);
        _summitPlumes.Uniform("groups", (float)Summits);
        _summitPlumes.Uniform("scale", 120f);
        _summitPlumes.Uniform("diffuse", 0.5f);
        _summitPlumes.Uniform("lives", new Vector4(15, 20, 30, 60));
        _summitPlumes.Uniform("pace", 1f);
        _summitPlumes.Uniform("widening", 0.12f);
        _summitPlumes.Uniform("opacity", 0.25f);
        _summitPlumes.Uniform("farthest", 20000f);
        _summitPlumes.Visible = false;

        // The glacier's top round the ice towers, and the summits, baked on another thread from
        // the meshes as they lie in the world.
        var (glacier, glacierBounds) = LevelSurfaces.Of(level, "ground", "seracs");
        var towers = LevelSurfaces.BoundsOf(level, "seracs");
        var (mountains, mountainBounds) = LevelSurfaces.Of(level, "mountains");
        var area = (
            MinX: Math.Max(towers.Position.X - Around, glacierBounds.Position.X),
            MinZ: Math.Max(towers.Position.Z - Around, glacierBounds.Position.Z),
            MaxX: Math.Min(towers.End.X + Around, glacierBounds.End.X),
            MaxZ: Math.Min(towers.End.Z + Around, glacierBounds.End.Z));
        _baking = Task.Run(() => Bake(glacier, area, mountains, mountainBounds));

        if (_walking)
        {
            var layer = new CanvasLayer { Name = "SnowHud" };
            AddChild(layer);
            _label = new Label
            {
                Position = new Vector2(24, 48),
                LabelSettings = new LabelSettings { FontSize = 18, OutlineSize = 6, OutlineColor = new Color(0, 0, 0, 0.7f) },
            };
            layer.AddChild(_label);
        }
        Tune();
        HideFields();
        _built = true;
        GD.Print($"Snowfall: {Called(_sky.To)}, {Count()} grains and puffs");
    }

    public override void _Process(double delta)
    {
        if (!_built)
        {
            return;
        }
        var seconds = (float)Math.Clamp(delta, 0, 0.1);
        _seconds += seconds;
        _sky = _sky with { Share = Math.Min(1, _sky.Share + seconds / Change) };
        Baked();
        Shade();

        var hour = _daylight.Hour;
        var t = _sky.Share;
        var look = Look(_sky.From, hour).Toward(Look(_sky.To, hour), t);
        var kmh = Mix(_wind.At(hour, _sky.From, _seconds), _wind.At(hour, _sky.To, _seconds), t);
        var way = Way(hour, t);
        var wind = new Vector3(way.X, 0, way.Y) * (float)(kmh / 3.6);
        // The eyes the scene is drawn from: the climber's, or the main menu's behind it (#406).
        var eye = (GetViewport().GetCamera3D() ?? _walker.Camera).GlobalPosition;
        Follow(eye, seconds);
        Light();
        var clock = (float)(_seconds % EddyTurn);
        var puffs = (float)(_seconds % PuffTurn);
        foreach (var material in _materials)
        {
            material.SetShaderParameter("clock", _puffMaterials.Contains(material) ? puffs : clock);
        }
        Fall(look, wind, seconds);
        Drift(kmh, wind, t, seconds);
        Stream(eye, kmh, wind, t, seconds);
        Plume(t);
        Tell(look, kmh, way);
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (!_built || !_walking || input is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }
        HazardWeather? next = key.Keycode switch
        {
            Key.Key1 => HazardWeather.Clear,
            Key.Key2 => HazardWeather.Cloud,
            Key.Key3 => HazardWeather.Snow,
            Key.Key4 => HazardWeather.Wind,
            Key.Key5 => HazardWeather.Storm,
            _ => null,
        };
        if (next is not { } weather || weather == _sky.To)
        {
            return;
        }
        _sky = new SkyTurn(_sky.Share >= 0.5 ? _sky.To : _sky.From, weather, 0);
        _told = double.NegativeInfinity;
        GetViewport().SetInputAsHandled();
    }

    private SnowLook Look(HazardWeather weather, double hour) => SnowLook.Of(weather, hour, _air, _wind, _knowledge);

    /// <summary>The way the wind blows now, a unit vector in the world's (x, z), turning from the
    /// last weather's to the next's.</summary>
    private Vector2 Way(double hour, double t)
    {
        var (fx, fz) = _wind.Towards(hour, _sky.From, _seconds);
        var (tx, tz) = _wind.Towards(hour, _sky.To, _seconds);
        var way = new Vector2((float)Mix(fx, tx, t), (float)Mix(fz, tz, t));
        return way.LengthSquared() > 1e-6f ? way.Normalized() : new Vector2(0, -1);
    }

    /// <summary>The falling snow and the crystals: carried by the wind and their fall, as many as
    /// the weather has in the air.</summary>
    private void Fall(SnowLook look, Vector3 wind, float seconds)
    {
        // The middle of a grain's five speeds: the slowest falls at half of it, the fastest at one
        // and a half times it.
        var fall = (float)(look.Fall.Max / 1.5);
        var eddies = 0.15f + 0.03f * wind.Length();
        foreach (var falling in _falling)
        {
            falling.Field.Visible = look.Falling > 0.001;
            if (!falling.Field.Visible)
            {
                continue;
            }
            falling.Carry(wind, fall, seconds);
            var field = falling.Field;
            field.Uniform("drift", falling.Moved);
            field.Uniform("wind", wind);
            field.Uniform("eye_velocity", _eyeVelocity);
            field.Uniform("fall", fall);
            if (falling.Veil is null)
            {
                field.Uniform("size", new Vector2((float)look.Size.Min, (float)look.Size.Max) * falling.Scale);
            }
            field.Uniform("share", (float)look.Falling);
            field.Uniform("eddies", eddies);
        }
        _crystals.Field.Visible = look.Crystals > 0.001;
        if (_crystals.Field.Visible)
        {
            var crystalFall = (float)(look.CrystalFall.Max / 1.5);
            _crystals.Carry(wind, crystalFall, seconds);
            var field = _crystals.Field;
            field.Uniform("drift", _crystals.Moved);
            field.Uniform("wind", wind);
            field.Uniform("eye_velocity", _eyeVelocity);
            field.Uniform("fall", crystalFall);
            field.Uniform("size", new Vector2((float)look.CrystalSize, (float)look.CrystalSize));
            field.Uniform("share", (float)look.Crystals);
            field.Uniform("eddies", 0.3f);
        }
    }

    /// <summary>The snow the wind lifts off the glacier: none under the threshold, riding higher
    /// and thicker the harder it blows, in ribbons carried down the wind.</summary>
    private void Drift(double kmh, Vector3 wind, double t, float seconds)
    {
        var lift = (float)Mix(_wind.Lift(kmh, _sky.From), _wind.Lift(kmh, _sky.To), t);
        _drift.Visible = _glacier is not null && lift > 0.001f;
        if (!_drift.Visible)
        {
            return;
        }
        var ride = (float)Mix(_wind.DriftHeight(kmh, _sky.From), _wind.DriftHeight(kmh, _sky.To), t);
        // The grains go at about half the wind's speed, hopping along the snow.
        var carried = new Vector2(wind.X, wind.Z) * 0.5f * seconds;
        var wrap = 4 * 30f;
        _drifted = new Vector2(Mathf.PosMod(_drifted.X + carried.X, wrap), Mathf.PosMod(_drifted.Y + carried.Y, wrap));
        // The ribbons' noise repeats every 16 m across the valley and 96 m along it.
        _ribbonsMoved = new Vector2(Mathf.PosMod(_ribbonsMoved.X + carried.X, 16), Mathf.PosMod(_ribbonsMoved.Y + carried.Y, 96));
        _drift.Uniform("drift", new Vector3(_drifted.X, 0, _drifted.Y));
        _drift.Uniform("ribbons_drift", _ribbonsMoved);
        _drift.Uniform("wind", wind);
        _drift.Uniform("eye_velocity", _eyeVelocity);
        _drift.Uniform("lift", lift);
        _drift.Uniform("ride", Math.Max(ride, 0.05f));
        _drift.Uniform("eddies", 0.15f + 0.02f * wind.Length());
    }

    /// <summary>The spindrift off the nearest lips: each lip starts and stops streaming as the eye
    /// comes near it or leaves it, and all of them stream as hard as the wind drives the snow.</summary>
    private void Stream(Vector3 eye, double kmh, Vector3 wind, double t, float seconds)
    {
        if (_glacier is null)
        {
            return;
        }
        if (_seconds - _chosen >= ChooseEvery)
        {
            _chosen = _seconds;
            Choose(eye);
        }
        var lift = Mix(_wind.Lift(kmh, _sky.From), _wind.Lift(kmh, _sky.To), t);
        var strength = Mix(_wind.Strength(kmh, _sky.From), _wind.Strength(kmh, _sky.To), t);
        var hard = (float)(lift * (0.25 + 0.75 * strength));
        var any = false;
        for (var i = 0; i < MostLips; i++)
        {
            var slot = _slots[i];
            if (slot.Lip < 0)
            {
                _lips[i] = new Vector4(0, HeightGrid.Nothing, 0, 0);
                continue;
            }
            var shown = Mathf.MoveToward(slot.Shown, slot.Wanted ? 1 : 0, seconds / LipFade);
            _slots[i] = slot with { Shown = shown, Lip = shown <= 0 && !slot.Wanted ? -1 : slot.Lip };
            var lip = _glacier.Lips[slot.Lip];
            _lips[i] = new Vector4((float)lip.X, (float)lip.Y, (float)lip.Z, shown * hard);
            any |= shown * hard > 0.001f;
        }
        _plumes.Visible = any;
        if (any)
        {
            _plumes.Uniform("lips", _lips);
            _plumes.Uniform("wind", wind);
        }
    }

    /// <summary>Keeps the lips nearest the eye streaming: those still among the nearest stay where
    /// they are, the rest fade out, and the newly near take the free places.</summary>
    private void Choose(Vector3 eye)
    {
        var lips = _glacier!.Lips;
        var nearest = new List<(float Distance, int Lip)>();
        for (var i = 0; i < lips.Count; i++)
        {
            var (dx, dz) = ((float)lips[i].X - eye.X, (float)lips[i].Z - eye.Z);
            var distance = dx * dx + dz * dz;
            if (distance < LipReach * LipReach)
            {
                nearest.Add((distance, i));
            }
        }
        var wanted = nearest.OrderBy(near => near.Distance).Take(MostLips).Select(near => near.Lip).ToHashSet();
        var held = new HashSet<int>();
        for (var i = 0; i < MostLips; i++)
        {
            if (_slots[i].Lip >= 0)
            {
                _slots[i] = _slots[i] with { Wanted = wanted.Contains(_slots[i].Lip) };
                held.Add(_slots[i].Lip);
            }
        }
        var free = 0;
        foreach (var lip in wanted.Where(lip => !held.Contains(lip)))
        {
            while (free < MostLips && _slots[free].Lip >= 0)
            {
                free++;
            }
            if (free == MostLips)
            {
                break;
            }
            _slots[free] = new Slot(lip, 0, true);
        }
    }

    /// <summary>The plumes off the summits, streaming east in the jet stream.</summary>
    private void Plume(double t)
    {
        if (_glacier is null)
        {
            return;
        }
        var plumes = (float)Mix(_wind.Plumes(_sky.From), _wind.Plumes(_sky.To), t);
        _summitPlumes.Visible = plumes > 0.001f && _glacier.Summits.Count > 0;
        if (!_summitPlumes.Visible)
        {
            return;
        }
        for (var i = 0; i < _glacier.Summits.Count; i++)
        {
            var summit = _glacier.Summits[i];
            _summits[i] = new Vector4((float)summit.X, (float)summit.Y, (float)summit.Z, plumes);
        }
        var aloft = (float)(Mix(_wind.OverTheSummits(_sky.From), _wind.OverTheSummits(_sky.To), t) / 3.6);
        // The jet stream blows out of the west, which is down the valley: towards its head, −z.
        _summitPlumes.Uniform("lips", _summits);
        _summitPlumes.Uniform("wind", new Vector3(0, 0, -aloft));
    }

    /// <summary>The scene's light, as each frame has it: the sun's or the moon's, the sky's and the
    /// snow's from all round, and the headlamp's.</summary>
    private void Light()
    {
        var sun = _daylight.Sun;
        var sunLight = sun.Visible ? Linear(sun.LightColor) * sun.LightEnergy : Vector3.Zero;
        var sky = (ShaderMaterial)_daylight.Air.Sky.SkyMaterial;
        var skyLight = sky.GetShaderParameter("sky_light").AsVector3();
        var bounce = sky.GetShaderParameter("bounce").AsVector3();
        var lamp = _walker.Lamp;
        var lampLight = lamp.IsVisibleInTree() ? Linear(lamp.LightColor) * lamp.LightEnergy : Vector3.Zero;
        var lampPosition = lamp.GlobalPosition;
        var lampDirection = -lamp.GlobalBasis.Z.Normalized();
        var cutoff = Mathf.Cos(Mathf.DegToRad(lamp.SpotAngle));
        foreach (var material in _materials)
        {
            material.SetShaderParameter("sun_light", sunLight);
            material.SetShaderParameter("sky_light", skyLight);
            material.SetShaderParameter("snow_light", bounce);
            material.SetShaderParameter("lamp_light", lampLight);
            material.SetShaderParameter("lamp_position", lampPosition);
            material.SetShaderParameter("lamp_direction", lampDirection);
            material.SetShaderParameter("lamp_range", lamp.SpotRange);
            material.SetShaderParameter("lamp_cutoff", cutoff);
            material.SetShaderParameter("lamp_rim", lamp.SpotAngleAttenuation);
            material.SetShaderParameter("lamp_decay", lamp.SpotAttenuation);
            material.SetShaderParameter("shutter", Shutter);
        }
    }

    /// <summary>How fast the eye goes, for the streaks: a jump (the benchmark moving to its next
    /// place) is no walk, so it stops the eye.</summary>
    private void Follow(Vector3 eye, float seconds)
    {
        if (_eyeKnown && seconds > 0)
        {
            var moved = eye - _eye;
            var velocity = moved.Length() > 3 ? Vector3.Zero : moved / seconds;
            _eyeVelocity = _eyeVelocity.Lerp(velocity, Math.Min(1, seconds * 10));
        }
        _eye = eye;
        _eyeKnown = true;
    }

    /// <summary>Takes the glacier's top once it's baked: the drift rides it, and the lips and the
    /// summits are known.</summary>
    private void Baked()
    {
        if (_baking is not { IsCompleted: true } baking)
        {
            return;
        }
        _baking = null;
        if (baking.IsFaulted)
        {
            GD.PushError($"Snowfall: the glacier's top couldn't be baked: {baking.Exception?.GetBaseException().Message}");
            return;
        }
        _glacier = baking.Result;
        var surface = _glacier.Surface;
        var texture = LevelSurfaces.Texture(surface);
        foreach (var field in _softOnTheSurface)
        {
            field.Uniform("surface", texture);
            field.Uniform("surface_origin", new Vector2((float)surface.MinX, (float)surface.MinZ));
            field.Uniform("surface_cell", (float)surface.Cell);
            field.Uniform("surface_size", new Vector2I(surface.Columns, surface.Rows));
        }
        Array.Fill(_summits, new Vector4(0, HeightGrid.Nothing, 0, 0));
        var summits = string.Join(", ", _glacier.Summits.Take(4).Select(summit => string.Create(CultureInfo.InvariantCulture, $"({summit.X:0}, {summit.Y:0}, {summit.Z:0})")));
        GD.Print($"Snowfall: the glacier's top baked, {surface.Columns}x{surface.Rows} cells of {surface.Cell} m, {_glacier.Lips.Count} lips, {_glacier.Summits.Count} summits: {summits}...");
    }

    /// <summary>Keeps the sun's shade over the glacier up with the sun, worked out on another
    /// thread whenever the sun has moved.</summary>
    private void Shade()
    {
        if (_glacier is null)
        {
            return;
        }
        if (_shading is { IsCompleted: true } shading)
        {
            _shading = null;
            if (shading.IsFaulted)
            {
                GD.PushError($"Snowfall: the sun's shade couldn't be worked out: {shading.Exception?.GetBaseException().Message}");
            }
            else
            {
                var (grid, towards) = shading.Result;
                if (_shade is null)
                {
                    _shade = LevelSurfaces.Texture(grid);
                    foreach (var material in _materials)
                    {
                        material.SetShaderParameter("shade", _shade);
                        material.SetShaderParameter("shade_origin", new Vector2((float)grid.MinX, (float)grid.MinZ));
                        material.SetShaderParameter("shade_cell", (float)grid.Cell);
                        material.SetShaderParameter("shade_size", new Vector2I(grid.Columns, grid.Rows));
                    }
                }
                else
                {
                    LevelSurfaces.Update(_shade, grid);
                }
                _shadedFor = towards;
            }
        }
        // A directional light shines down its own −z: the way to it is its +z.
        var sun = _daylight.Sun.GlobalBasis.Z.Normalized();
        if (_shading is null && (_shade is null || sun.AngleTo(_shadedFor) > 0.005f))
        {
            var surface = _glacier.Surface;
            _shading = Task.Run(() => (surface.Shade((sun.X, sun.Y, sun.Z), 1.0, 250), sun));
        }
    }

    private static Glacier Bake(
        List<LevelSurfaces.Triangles> glacier,
        (double MinX, double MinZ, double MaxX, double MaxZ) area,
        List<LevelSurfaces.Triangles> mountains,
        Aabb mountainBounds)
    {
        var surface = new TopSurface(area.MinX, area.MinZ, area.MaxX, area.MaxZ, 0.5);
        foreach (var mesh in glacier)
        {
            surface.AddTriangles(mesh.Points, mesh.Indices);
        }
        // The lips a wind up the valley blows snow off: a drop of a couple of metres just downwind.
        var lips = surface.Lips(0, -1, drop: 2, within: 3, spacing: 6);
        IReadOnlyList<TopSurface.Lip> summits = [];
        if (mountains.Count > 0)
        {
            var peaks = new TopSurface(mountainBounds.Position.X, mountainBounds.Position.Z, mountainBounds.End.X, mountainBounds.End.Z, 25);
            foreach (var mesh in mountains)
            {
                peaks.AddTriangles(mesh.Points, mesh.Indices);
            }
            // Seen from the middle of the glacier's top, a climber's eyes over it.
            var (x, z) = ((area.MinX + area.MaxX) / 2, (area.MinZ + area.MaxZ) / 2);
            var under = surface.HeightAt(x, z);
            summits = peaks.Summits(Summits, SummitSpacing, (x, (under > HeightGrid.Nothing ? under : 0) + 2, z));
        }
        return new Glacier(surface, lips, summits);
    }

    private Falling Fall(Shader shader, string name, int count, int seed, float box, float scale, float nearest, float opacity, float order)
    {
        var field = Field(shader, name, count, seed, order);
        field.Uniform("box", box);
        field.Uniform("nearest", nearest);
        field.Uniform("opacity", opacity);
        field.Visible = false;
        return new Falling(field, box, scale);
    }

    private FlakeField Field(Shader shader, string name, int count, int seed, float order, int groups = 0)
    {
        var field = new FlakeField { Name = name };
        field.Build(shader, Math.Max(1, (int)Math.Round(count * _amount)), seed, groups);
        // Drawn back to front by kind: the far snow first, the nearest last.
        field.SortingOffset = order;
        AddChild(field);
        _materials.Add(field.Material);
        return field;
    }

    /// <summary>For trying looks without building again: EVEREST_SNOW_LOOK sets a field's uniforms
    /// that stay put ("near.spread=0.1;drift.opacity=0.5;summitplumes.scale=60").</summary>
    private void Tune()
    {
        foreach (var pair in (System.Environment.GetEnvironmentVariable("EVEREST_SNOW_LOOK") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=');
            var names = parts[0].Trim().Split('.');
            if (parts.Length != 2 || names.Length != 2 || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                GD.PushWarning($"EVEREST_SNOW_LOOK: {pair} isn't field.uniform=number");
                continue;
            }
            var field = GetChildren().OfType<FlakeField>().FirstOrDefault(field => string.Equals(field.Name, names[0], StringComparison.OrdinalIgnoreCase));
            if (field is null)
            {
                GD.PushWarning($"EVEREST_SNOW_LOOK: no field {names[0]}");
                continue;
            }
            field.Uniform(names[1], value);
        }
    }

    /// <summary>For timing the snow field by field: EVEREST_SNOW_HIDE names the fields that are never
    /// drawn ("veils,drift"), though they're kept up as ever.</summary>
    private void HideFields()
    {
        foreach (var name in (System.Environment.GetEnvironmentVariable("EVEREST_SNOW_HIDE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var field = GetChildren().OfType<FlakeField>().FirstOrDefault(field => string.Equals(field.Name, name, StringComparison.OrdinalIgnoreCase));
            if (field is null)
            {
                GD.PushWarning($"EVEREST_SNOW_HIDE: no field {name}");
                continue;
            }
            // On no layer, no camera draws it.
            field.Layers = 0;
        }
    }

    private int Count() => GetChildren().OfType<FlakeField>().Sum(field => field.Count);

    /// <summary>The noise the drift's ribbons come and go in: long down the valley, narrow across
    /// it (the shader stretches it so), seamless so it can be moved forever.</summary>
    private static NoiseTexture2D Ribbons() => new()
    {
        Width = 256,
        Height = 256,
        Seamless = true,
        Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.025f, Seed = 407, FractalOctaves = 3 },
    };

    private void Tell(SnowLook look, double kmh, Vector2 way)
    {
        if (_label is null || _seconds - _told < 0.5)
        {
            return;
        }
        _told = _seconds;
        var towards = way.Y < -0.7f ? "up the Icefall" : way.Y > 0.7f ? "down the Icefall" : "across the Icefall";
        var falling = look.Falling > 0.01 ? (look.Weather == HazardWeather.Storm ? ", snowing" : ", graupel falling") : look.Crystals > 0.01 ? ", ice crystals" : "";
        _label.Text = $"{Called(_sky.To)}{falling}, wind {kmh:0} km/h {towards}    1 clear  2 cloud  3 snow  4 wind  5 storm";
    }

    private static HazardWeather StartingWeather()
    {
        var name = System.Environment.GetEnvironmentVariable("EVEREST_WEATHER");
        if (string.IsNullOrWhiteSpace(name))
        {
            return HazardWeather.Clear;
        }
        if (Enum.TryParse<HazardWeather>(name.Trim(), ignoreCase: true, out var weather) && Enum.IsDefined(weather))
        {
            return weather;
        }
        GD.PushWarning($"EVEREST_WEATHER: no weather is called {name} (clear, cloud, snow, wind or storm); clear it is");
        return HazardWeather.Clear;
    }

    /// <summary>How much of the snow is drawn, from EVEREST_SNOW: 1 all of it, 0 none.</summary>
    private static float Amount()
    {
        var text = System.Environment.GetEnvironmentVariable("EVEREST_SNOW");
        return text is not null && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var amount) ? Math.Clamp(amount, 0, 4) : 1;
    }

    /// <summary>A weather's name, as today's game writes it.</summary>
    private static string Called(HazardWeather weather) => weather.ToString().ToLowerInvariant();

    private static Vector3 Linear(Color colour)
    {
        var linear = colour.SrgbToLinear();
        return new Vector3(linear.R, linear.G, linear.B);
    }

    private static double Mix(double from, double to, double share) => from + (to - from) * share;
}
