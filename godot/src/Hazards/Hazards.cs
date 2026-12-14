using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Climbing;
using Everest.Content;
using Everest.Core;
using Everest.Core.Climbers;
using Everest.Core.Hazards;
using Everest.Core.Level;
using Everest.Physics;
using Everest.Simulation;
using Everest.Sound;
using Everest.Walking;
using Everest.World;
using Godot;
using HazardHeard = Everest.Core.Sound.HazardHeard;
using HazardPhase = Everest.Core.Sound.HazardPhase;
using HeardKind = Everest.Core.Sound.HazardKind;

namespace Everest.Hazards;

/// <summary>
/// The route's hazards seen as they happen (#315), drawn from the climb's own (the core's
/// `ObjectiveHazards`, read off <see cref="Climb.Rules"/> each frame): towers of ice standing over
/// the serac stretches, one cracking, its top leaning out and breaking into blocks that tumble down
/// onto the route and shatter, its dust billowing; an avalanche's powder cloud pouring down the
/// valley's wall and across the trail, whitening the view of whoever it reaches; a snow bridge
/// dropping into its crevasse under a climber, and the lip a broken ladder tears out crumbling after
/// it. The picture shakes where the ice lands, and the hazards are heard where they go
/// (<see cref="ClimbSound.Hazard"/>). What came down before the picture began (a climb resumed) is
/// laid as it lies: the stumps and the rubble. A climb begun over (<see cref="Climb.Began"/>) has
/// the towers stand again. `EVEREST_LOOK="hazards=0"` leaves them all out, to see what they cost.
/// </summary>
public sealed partial class Hazards : Node3D
{
    /// <summary>How far off the picture still shakes, in metres: where a serac's ice lands or a
    /// bridge goes, and an avalanche, felt much farther; and the most it moves, in metres of the view.</summary>
    private const double ShakenWithin = 90;
    private const double AvalancheShakenWithin = 320;
    private const double MostShake = 0.06;

    /// <summary>Where a hazard is heard from, over its stretch, when nothing of it is drawn: as high as
    /// what comes down falls from, in metres (today's `FALLS_FROM`).</summary>
    private static readonly Dictionary<HazardKind, double> FallsFrom = new()
    {
        [HazardKind.Serac] = 15,
        [HazardKind.Avalanche] = 250,
        [HazardKind.Cornice] = 120,
        [HazardKind.Crevasse] = 0,
    };

    /// <summary>How near the trail under a tower a climber is for its ice to land on them, in metres;
    /// farther, it lands on the trail under it.</summary>
    private const double LandsOnWithin = 8;

    /// <summary>A stump shorter than this, in metres, has nothing left to fall.</summary>
    private const double ShortestToFall = 5;

    /// <summary>How near a training collapse's middle, along the ground, a tower stands for it to
    /// fall from, in metres: farther, it stands one of its own.</summary>
    private const double StagedWithin = 6;

    private readonly HazardsSeen _seen = new();
    private readonly List<Standing> _towers = [];
    private readonly HashSet<string> _stood = [];
    private readonly List<Sight> _shows = [];
    private readonly Dictionary<string, LadderCondition> _ladders = [];
    private readonly Dictionary<(string, double, int), ArrayMesh> _towerMeshes = [];
    private HazardsHeard _heard = new();
    private Climb _climb = null!;
    private Level _level = null!;
    private Daylight? _daylight;
    private Walker? _walker;
    private ClimbSound? _sound;
    private IcefallWind? _wind;
    private ShaderMaterial _still = null!;
    private ShaderMaterial _moving = null!;
    private ShaderMaterial? _depthOnly;
    private ShaderMaterial? _pitTop;
    private ShaderMaterial? _pitDown;
    private ShaderMaterial? _pitLumps;
    private readonly List<ShaderMaterial> _holes = [];
    private IReadOnlyList<SeracShape> _shapes = [];
    private IReadOnlyList<(double From, double To)> _crossed = [];
    private Func<double, double, double> _height = (_, _) => double.NegativeInfinity;
    private int? _lastStep;
    private double _seconds;
    private bool _shaking;
    private bool _built;

    /// <summary>The towers standing over the serac stretches now, for the pictures and the tests.</summary>
    public int Towers => _towers.Count;

    /// <summary>The hazards drawn over <paramref name="level"/>'s Icefall from <paramref name="climb"/>'s.</summary>
    public void Build(Level level, Climb climb)
    {
        if (_built || Daylight.Look("hazards", 1f) <= 0)
        {
            return;
        }
        _built = true;
        var started = Time.GetTicksMsec();
        _level = level;
        _climb = climb;
        // EVEREST_LOOK hazards_stop=N, for timing on the laptop: the build stops after its Nth part
        // (0 nothing, 1 the materials, 2 the shapes and the wind, 3 the dust; the towers last), and
        // the hazards are left out from there, as with hazards=0.
        var stop = (int)Daylight.Look("hazards_stop", 9f);
        bool Stops(int part)
        {
            _built = stop >= part;
            return !_built;
        }
        _still = level.Seracs;
        if (Stops(1))
        {
            return;
        }
        // EVEREST_LOOK switches, for timing what each part costs on the laptop: hazards_moving=0
        // draws falling ice with the towers' own material, hazards_pits=0 leaves a bridge no hole,
        // hazards_dust=0 leaves the dust and the whiteout out of the scene, hazards_towers=0 stands
        // no towers, hazards_prepass=0 gives them no depth prepass.
        _moving = Daylight.Look("hazards_moving", 1f) > 0 ? Moving(level.Seracs) : level.Seracs;
        // The level's ice is drawn once first for its depth alone (#398's prepass), so the ground
        // shader runs only where it shows; the towers that stand here are too.
        _depthOnly = Options.Parse(OS.GetCmdlineUserArgs()).Graphics.Prepass && Daylight.Look("hazards_prepass", 1f) > 0 ? DepthOnly() : null;
        if (Daylight.Look("hazards_pits", 1f) > 0)
        {
            MakePits();
        }
        if (Stops(2))
        {
            return;
        }
        _shapes = SeracField.Shapes(Icefall.Seed, SeracField.Fine);
        _height = level.Icefall.Ground.Drawn.HeightAt;
        _ground = new PuffGround(_height);
        _crossed = [.. climb.Mountain.Route.Layout.Ladders.Select(ladder => (ladder.From, ladder.To))];
        _wind = new IcefallWind(new KnowledgeBase(KnowledgeFiles.All));
        _daylight = GetParent()?.GetNodeOrNull<Daylight>("Daylight");
        _sound = GetParent()?.GetNodeOrNull<ClimbSound>("Sound");
        if (Stops(3))
        {
            return;
        }
        MakeDust();
        if (Stops(4))
        {
            return;
        }
        if (Daylight.Look("hazards_towers", 1f) > 0)
        {
            Stand();
        }
        climb.Began += Begin;
        // After the walker and the climbers: the eyes are where they'll be drawn from this frame.
        ProcessPriority = 30;
        GD.Print($"Everest Godot: the hazards' {_towers.Count} towers stood in {Time.GetTicksMsec() - started} ms");
    }

    public override void _Process(double delta)
    {
        if (!_built)
        {
            return;
        }
        _walker ??= GetParent()?.GetNodeOrNull<Walker>("Walker");
        _seconds += delta;
        if (!_climb.Running || !_climb.Underway)
        {
            return;
        }
        var hazards = _climb.Rules.Hazards;
        StandStaged(hazards);
        var step = _climb.Solo.Step;
        var taken = _lastStep is { } last ? Math.Max(step - last, 0) : 0;
        _lastStep = step;
        // The expedition's steps as the picture draws them: between the last two, the state after a
        // step's moment one on from its number.
        var now = step - 1 + _climb.Solo.Progress;
        var news = _seen.Follow(hazards.Warnings, hazards.Strikes);
        foreach (var strike in news.Settled)
        {
            Settle(strike, hazards);
        }
        foreach (var shown in news.Going)
        {
            Start(shown, hazards, now);
        }
        Ladders(now);
        Hear(hazards, taken);
        var eye = Eye();
        var shake = 0.0;
        for (var index = _shows.Count - 1; index >= 0; index--)
        {
            var show = _shows[index];
            var seconds = show.Seconds(now);
            show.Draw(seconds);
            shake = Math.Max(shake, show.Shake(seconds) * Felt(show.At.DistanceTo(eye), show.Within));
            if (show.Over(seconds))
            {
                show.Finish();
                _shows.RemoveAt(index);
            }
        }
        DrawDust(now, eye);
        Shake(shake);
    }

    public override void _ExitTree()
    {
        if (_built)
        {
            _climb.Began -= Begin;
            FreeDust();
        }
    }

    /// <summary>A new climb begun: what the last one left is cleared away, its towers stand again,
    /// and what the new one's hazards do is all new.</summary>
    private void Begin()
    {
        foreach (var show in _shows)
        {
            show.Cancel();
        }
        _shows.Clear();
        foreach (var standing in _towers)
        {
            standing.Free();
        }
        _towers.Clear();
        _stood.Clear();
        _ladders.Clear();
        _seen.Forget();
        _heard = new HazardsHeard();
        _lastStep = null;
        Stand();
        Shake(0);
    }

    /// <summary>The towers over the zones' serac stretches and the climb's training collapses.</summary>
    private void Stand()
    {
        var hazards = _climb.Rules.Hazards;
        foreach (var tower in HazardTowers.Stand(hazards.Zones, hazards.Events, _climb.Physics.Terrain, _climb.Trail, _height, _crossed))
        {
            Raise(tower);
        }
        foreach (var staged in hazards.Events)
        {
            _stood.Add(staged.Id);
        }
    }

    /// <summary>A tower of its own for a collapse staged since (the god mode's), where no tower
    /// stands near enough over it to fall for it.</summary>
    private void StandStaged(ObjectiveHazards hazards)
    {
        if (_stood.Count >= hazards.Events.Count)
        {
            return;
        }
        foreach (var staged in hazards.Events)
        {
            if (!_stood.Add(staged.Id) || staged.Kind != HazardKind.Serac)
            {
                continue;
            }
            var middle = (staged.From + staged.To) / 2;
            if (_towers.Any(tower => !tower.Falling && tower.Tall >= ShortestToFall && Math.Abs(tower.Tower.Along - middle) <= StagedWithin))
            {
                continue;
            }
            foreach (var tower in HazardTowers.Over(staged, _climb.Physics.Terrain, _climb.Trail, _height, _crossed))
            {
                Raise(tower);
            }
        }
    }

    private Standing Raise(HazardTower tower)
    {
        var ice = IceMesh.Of(_shapes[tower.Shape], tower.Matrix);
        var key = (tower.Over, tower.Along, tower.Shape);
        if (!_towerMeshes.TryGetValue(key, out var made))
        {
            made = IceMeshes.Of([ice], detailed: true);
            _towerMeshes[key] = made;
        }
        var mesh = new MeshInstance3D
        {
            Name = $"tower-{tower.Over}-{_towers.Count}",
            Mesh = made,
            MaterialOverride = _still,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        AddChild(mesh);
        var standing = new Standing(tower, ice, mesh, _depthOnly);
        _towers.Add(standing);
        return standing;
    }

    /// <summary>What came down before the picture began, laid as it lies: a serac's stump and rubble.
    /// A bridge or an avalanche leaves nothing to see.</summary>
    private void Settle(Strike strike, ObjectiveHazards hazards)
    {
        if (strike.Kind != HazardKind.Serac || Stretch(hazards, strike.Zone) is not { } stretch)
        {
            return;
        }
        if (Pick(stretch, null, Seed(strike.Zone, strike.Step)) is not { } standing)
        {
            return;
        }
        var fall = Fall(standing.Tower, standing.Ice, 0, 0, standing.Tower.Trail, Seed(strike.Zone, strike.Step));
        standing.Broken(fall.Stump, IceMeshes.Of([fall.Stump], detailed: false));
        standing.Lay(IceMeshes.Of(fall.Rubble(), detailed: false), _still, this);
    }

    /// <summary>A hazard begun to go (or come down unwarned), shown from now.</summary>
    private void Start(HazardShown shown, ObjectiveHazards hazards, double now)
    {
        if (Stretch(hazards, shown.Zone) is not { } stretch)
        {
            return;
        }
        var seed = Seed(shown.Zone, shown.Comes);
        // The step the state after its first moment is drawn at: its seconds begin there.
        var starts = shown.Began + 1;
        switch (shown.Kind)
        {
            case HazardKind.Serac:
            {
                var under = Under(stretch, shown.Under);
                if (Pick(stretch, under?.Along, seed) is not { } standing)
                {
                    return;
                }
                var crack = (shown.Breaks - shown.Began) * SimulationClock.StepSeconds;
                var falls = (shown.Comes - shown.Breaks) * SimulationClock.StepSeconds;
                var landing = under is { } climber && climber.At.DistanceTo(standing.Tower.Trail) < LandsOnWithin ? climber.At : standing.Tower.Trail;
                var ice = standing.Ice;
                var working = Task.Run(() => Fall(standing.Tower, ice, crack, falls, landing, seed));
                _shows.Add(new Collapse(this, standing, working, starts));
                break;
            }
            case HazardKind.Avalanche or HazardKind.Cornice:
            {
                var along = Under(stretch, shown.Under)?.Along ?? Nearest(stretch);
                var trail = HazardTowers.World(_climb.Trail, _climb.Physics.Terrain, along);
                var shape = _level.Icefall.Shape;
                var across = PowderCloud.Wall(stretch.Id, trail, shape.Beyond);
                var approach = (shown.Comes - shown.Began) * SimulationClock.StepSeconds;
                var cloud = new PowderCloud(trail, across, shape.Beyond, approach, seed);
                _shows.Add(new Cloud(cloud, starts));
                break;
            }
            case HazardKind.Crevasse:
            {
                var climbers = shown.Under.Count > 0 ? shown.Under : [_climb.Player];
                foreach (var id in climbers)
                {
                    var along = _climb.Physics.Along(id);
                    var at = HazardTowers.World(_climb.Trail, _climb.Physics.Terrain, along);
                    var heading = HazardTowers.World(_climb.Trail, _climb.Physics.Terrain, along + 1) - HazardTowers.World(_climb.Trail, _climb.Physics.Terrain, along - 1);
                    var bridge = Crumble.Bridge(at, heading, seed + HazardTowers.Hash(id));
                    _shows.Add(new Crumbling(this, bridge, starts));
                }
                break;
            }
        }
    }

    /// <summary>A ladder that broke since the last frame: the lip its torn end came off crumbles
    /// after it. The ladder's own swing is the kit's (#453), the climber's fall the rope work's (#455).</summary>
    private void Ladders(double now)
    {
        var physics = _climb.Physics;
        foreach (var layout in _climb.Mountain.Route.Layout.Ladders)
        {
            var condition = physics.LadderCondition(layout.Id);
            var was = _ladders.TryGetValue(layout.Id, out var before) ? before : condition;
            _ladders[layout.Id] = condition;
            if (condition != LadderCondition.Broken || was == LadderCondition.Broken)
            {
                continue;
            }
            var torn = physics.LadderTorn(layout.Id) ?? LadderEnd.Start;
            var (end, other) = torn == LadderEnd.Start ? (layout.From, layout.To) : (layout.To, layout.From);
            var lip = HazardTowers.World(_climb.Trail, physics.Terrain, end);
            var over = HazardTowers.World(_climb.Trail, physics.Terrain, other) - lip;
            var level = new V3(over.X, 0, over.Z);
            var into = (level.LengthSquared > 1e-6 ? level.Normalized() * 0.5 : V3.Zero) + new V3(0, -1, 0);
            var crumble = new Crumble(lip, into, 1.2, 10, 0.6, HazardTowers.Hash(layout.Id) + now);
            _shows.Add(new Crumbling(this, crumble, now));
        }
    }

    /// <summary>The hazards heard going this frame, told to the sound where each goes.</summary>
    private void Hear(ObjectiveHazards hazards, int taken)
    {
        var heard = _heard.Hear(hazards.Warnings, hazards.Strikes, taken);
        if (heard.Count == 0 || _sound is null || _walker is null)
        {
            return;
        }
        var camera = _walker.Camera;
        var eye = camera.GlobalPosition;
        var right = camera.GlobalBasis.X.Normalized();
        foreach (var going in heard)
        {
            var shown = _shows.OfType<Collapse>().LastOrDefault(collapse => collapse.Zone == going.Zone);
            Vector3 at;
            if (going.Kind == HazardKind.Serac && shown is not null)
            {
                at = shown.Top;
            }
            else if (Stretch(hazards, going.Zone) is { } stretch)
            {
                var middle = HazardTowers.World(_climb.Trail, _climb.Physics.Terrain, (stretch.From + stretch.To) / 2);
                at = Vector(middle) + new Vector3(0, (float)FallsFrom[going.Kind], 0);
            }
            else
            {
                continue;
            }
            var to = at - eye;
            var distance = to.Length();
            var pan = distance < 1e-3f ? 0 : to.Dot(right) / distance;
            var kind = going.Kind switch
            {
                HazardKind.Avalanche => HeardKind.Avalanche,
                HazardKind.Cornice => HeardKind.Cornice,
                HazardKind.Crevasse => HeardKind.Crevasse,
                _ => HeardKind.Serac,
            };
            _sound.Hazard(new HazardHeard(kind, going.Falling ? HazardPhase.Falling : HazardPhase.Warning, false, distance, pan));
        }
    }

    /// <summary>A zone's stretch, or a training event's.</summary>
    private static HazardZone? Stretch(ObjectiveHazards hazards, string id) =>
        hazards.Zones.FirstOrDefault(zone => zone.Id == id) ?? hazards.Events.FirstOrDefault(staged => staged.Id == id);

    /// <summary>Who a hazard comes down on, where they are: the first of <paramref name="named"/>
    /// (those it came down on), or whoever is on its stretch now, the player first.</summary>
    private (V3 At, double Along)? Under(HazardZone stretch, IReadOnlyList<string> named)
    {
        var physics = _climb.Physics;
        var climbers = named.Count > 0 ? named : [_climb.Player, .. physics.Climbers.Where(id => id != _climb.Player)];
        foreach (var id in climbers)
        {
            if (!physics.Climbers.Contains(id))
            {
                continue;
            }
            var along = physics.Along(id);
            if (named.Count > 0 || (along >= stretch.From && along <= stretch.To))
            {
                return (HazardTowers.World(_climb.Trail, physics.Terrain, along), along);
            }
        }
        return null;
    }

    /// <summary>The spot of a stretch nearest the player, how far along the ground.</summary>
    private double Nearest(HazardZone stretch) => Math.Clamp(_climb.Physics.Along(_climb.Player), stretch.From, stretch.To);

    /// <summary>The tower that falls for a stretch: one standing over it and not falling now, nearest
    /// <paramref name="along"/> (whoever is under it), an unbroken one before a stump; with nobody
    /// under it, one the seed picks. A training collapse falls from its own tower, or from the one
    /// standing nearest its middle.</summary>
    private Standing? Pick(HazardZone stretch, double? along, double seed)
    {
        var standing = _towers.Where(tower => !tower.Falling && tower.Tall >= ShortestToFall).ToList();
        var candidates = standing.Where(tower => tower.Tower.Over == stretch.Id).ToList();
        if (candidates.Count == 0)
        {
            var middle = (stretch.From + stretch.To) / 2;
            candidates = [.. standing.Where(tower => Math.Abs(tower.Tower.Along - middle) <= StagedWithin)];
            along = middle;
        }
        if (candidates.Count == 0)
        {
            return null;
        }
        if (along is { } near)
        {
            return candidates.MinBy(tower => Math.Abs(tower.Tower.Along - near) + (tower.Broke ? 15 : 0));
        }
        var unbroken = candidates.Where(tower => !tower.Broke).ToList();
        var from = unbroken.Count > 0 ? unbroken : candidates;
        var random = SeededRandom.FromSeed(seed);
        return from[Math.Min((int)(random.Fraction() * from.Count), from.Count - 1)];
    }

    /// <summary>How <paramref name="tower"/> falls, its ice as it stands now <paramref name="ice"/>,
    /// landing round <paramref name="landing"/>: pure, so it may be worked out on a thread.</summary>
    private SeracFall Fall(HazardTower tower, IceMesh ice, double crack, double falls, V3 landing, double seed)
    {
        var physics = _climb.Physics;
        var ahead = HazardTowers.World(_climb.Trail, physics.Terrain, tower.Along + 1) - HazardTowers.World(_climb.Trail, physics.Terrain, tower.Along - 1);
        var along = new V3(ahead.X, 0, ahead.Z);
        return new SeracFall(ice, tower.Out, crack, falls, landing, along.LengthSquared > 1e-9 ? along : new V3(0, 0, -1), _height, seed);
    }

    /// <summary>A hazard's own seed, from its stretch and the step it comes down on: a reload lays
    /// what it left as it fell.</summary>
    private static double Seed(string zone, int comes) => (HazardTowers.Hash(zone) ^ (comes * 7919)) & 0x7fffffff;

    /// <summary>How much of a shake is felt <paramref name="distance"/> metres off, of one felt
    /// <paramref name="within"/>.</summary>
    private static double Felt(double distance, double within)
    {
        var share = Math.Clamp(1 - distance / within, 0, 1);
        return share * share;
    }

    /// <summary>The view shaken as hard as <paramref name="shake"/> (about 1 the hardest), through
    /// the camera's offsets, which nothing else moves (the ice tools jolt its place).</summary>
    private void Shake(double shake)
    {
        if (_walker?.Camera is not { } camera)
        {
            return;
        }
        if (shake < 1e-3)
        {
            if (_shaking)
            {
                camera.HOffset = 0;
                camera.VOffset = 0;
                _shaking = false;
            }
            return;
        }
        _shaking = true;
        var t = _seconds;
        var amount = MostShake * Math.Min(shake, 1.2);
        camera.HOffset = (float)(amount * (0.6 * Math.Sin(t * 41) + 0.4 * Math.Sin(t * 67 + 1.3)));
        camera.VOffset = (float)(amount * (0.6 * Math.Sin(t * 53 + 0.7) + 0.4 * Math.Sin(t * 89 + 2.1)));
    }

    private Vector3 Eye() => GetViewport()?.GetCamera3D()?.GlobalPosition ?? Vector3.Zero;

    private static Vector3 Vector(V3 v) => new((float)v.X, (float)v.Y, (float)v.Z);

    /// <summary>The ground shader as moving pieces of ice need it (<see cref="MovingIce"/>), with
    /// the towers' textures; the towers' own where Godot's shader has changed past the patch.</summary>
    /// <summary>The depth alone, drawn before anything else (the lowest render priority), as the
    /// level's prepass is: the ice's own shading then runs only where it shows.</summary>
    private static ShaderMaterial DepthOnly() => new()
    {
        Shader = new Shader
        {
            Code = "shader_type spatial;\nrender_mode unshaded, fog_disabled;\n\nvoid fragment() {\n\tALBEDO = vec3(0.0);\n}\n",
        },
        RenderPriority = (int)Material.RenderPriorityMin,
    };

    private static ShaderMaterial Moving(ShaderMaterial still)
    {
        var code = MovingIce.From(still.Shader.Code);
        if (code is null)
        {
            GD.PushWarning("Hazards: the ground shader has changed, so falling ice is drawn with the towers' own (its textures swim)");
            return still;
        }
        var moving = new ShaderMaterial { Shader = new Shader { Code = code } };
        foreach (var uniform in still.Shader.GetShaderUniformList())
        {
            var name = uniform.AsGodotDictionary()["name"].AsStringName();
            moving.SetShaderParameter(name, still.GetShaderParameter(name));
        }
        return moving;
    }
}
