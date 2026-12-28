using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Godot;
using N2 = System.Numerics.Vector2;
using Way = Everest.Core.Kathmandu.Crowds.Passing;

namespace Everest.Kathmandu;

// What the player does among people in ordinary play, done with the keys of the keyboard and judged: past a few on their
// way, into a gap from both sides, out of it again, at a run into the thick of them, up to somebody who has a wall behind them,
// and across Asan when it is busiest. With EVEREST_KTM_BAZAAR set to a folder they are filmed as well, with EVEREST_KTM_VIEW
// "own" or "out" by the player's own eyes or the camera behind, a picture every third tick or as often as EVEREST_KTM_EVERY says.
public partial class City
{
    /// <summary>One tick of a case, seen from its own middle: x to the right of the way, z towards the player's start.</summary>
    private readonly record struct Moment(float Time, Vector3 At, Vector3 Speed, Way Passing, float Turn, int Lead, float Gap, Passer? Nearest, bool Wall);

    private Vector3 _stage;
    private readonly List<string> _faults = [];
    private readonly List<Node> _props = [];

    private Vector3 Spot(float x, float z) => _stage + new Vector3(x, 0, z);
    // Core's headings: 0 looks south, towards the player's start, and they grow to the left.
    private Passer Somebody(float x, float z, float degrees = 0) => _life.Extra(Spot(x, z), Spot(x, z), Mathf.DegToRad(degrees) + Mathf.Pi);
    private Passer Walks(float x, float z, float toX, float toZ) => _life.Extra(Spot(x, z), Spot(toX, toZ), Mathf.Atan2(x - toX, z - toZ));

    // Something solid from the ground up, as high as a wall. One of glass can be filmed through.
    private void Wall(float x, float z, float wide, float deep, bool glass = false)
    {
        var made = new StandardMaterial3D { AlbedoColor = new("9c6a52"), Roughness = .9f };
        if (glass) (made.AlbedoColor, made.Roughness, made.Transparency) = (new(.75f, .85f, .9f, .16f), .1f, BaseMaterial3D.TransparencyEnum.Alpha);
        Block(new StaticBody3D { CollisionLayer = 1, Position = Spot(x, z) + Vector3.Up * 1.2f }, new(wide, 2.4f, deep), made);
    }

    // Something on wheels, a metre wide, that rolls from one place to another at so many metres a second.
    private void Cart(float x, float z, float toX, float toZ, float pace)
    {
        var cart = new AnimatableBody3D { CollisionLayer = 8, SyncToPhysics = false, Position = Spot(x, z) + Vector3.Up * .55f };
        Block(cart, new(1, 1, 1.4f), new StandardMaterial3D { AlbedoColor = new("4f6b52"), Roughness = .9f });
        var to = Spot(toX, toZ) + Vector3.Up * .55f;
        cart.CreateTween().SetProcessMode(Tween.TweenProcessMode.Physics).TweenProperty(cart, "position", to, cart.Position.DistanceTo(to) / pace);
    }

    private void Block(PhysicsBody3D body, Vector3 size, Material made)
    {
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = made });
        AddChild(body);
        _props.Add(body);
    }

    // A flat place in Ratna Park with nothing about, where nobody has their way.
    private Vector3 Lawn()
    {
        var space = GetWorld3D().DirectSpaceState;
        using var query = new PhysicsShapeQueryParameters3D { Shape = new CylinderShape3D { Height = 1.6f, Radius = 4.4f }, CollisionMask = 1 | 4 | 8 };
        foreach (float x in new[] { -13f, -1, 11 })
            for (float z = -26; z <= 26; z += 2)
            {
                var at = Streets.Park + Streets.P(x, z);
                at.Y = _valley.Grade.Height(at);
                query.Transform = new(Basis.Identity, at + Vector3.Up * 1.1f);
                if (space.IntersectShape(query, 1).Count == 0) return at;
            }
        throw new InvalidOperationException("no open place in the park");
    }

    // How far each of them was out of their place at most, on their feet and in the hips.
    private readonly Dictionary<Passer, float> _gave = [];
    // Where they were, tick by tick, from the first tick they were near.
    private readonly Dictionary<Passer, List<(int Tick, N2 At)>> _paths = [];
    // How near anybody came to Rudi.
    private float _toDog;

    private float Gave(Passer q) => _gave.GetValueOrDefault(q);

    /// <summary>The player from a place, the keys "W2.5,.5,S1" pressed one after another for so many seconds, or "W=.1" until
    /// they are so far before the middle, and what came of it.</summary>
    private async Task<List<Moment>> Play(string name, Vector3 start, float yaw, string script, string view = "2.6,1.5,0")
    {
        string folder = OS.GetEnvironment("EVEREST_KTM_BAZAAR");
        _gave.Clear();
        _paths.Clear();
        _toDog = 9;
        if (OS.GetEnvironment("EVEREST_KTM_VIEW") is { Length: > 0 } other) view = other;
        var seen = new List<Moment>();
        for (int i = 0; i < 50; i++)
        {
            (_feet.Position, _feet.Velocity, _yaw, _pitch) = (start with { Y = _valley.Grade.Height(start) + .03f }, Vector3.Zero, yaw, 0);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        var frame = new Basis(Vector3.Up, yaw).Inverse();
        var last = _feet.Position;
        int tick = 0;
        foreach (string step in script.Split(','))
        {
            int n = step.TakeWhile(c => !char.IsDigit(c) && c is not ('.' or '=' or '-')).Count();
            bool until = step[n] == '=';
            float much = float.Parse(step[(until ? n + 1 : n)..], CultureInfo.InvariantCulture);
            Hold(step[..n], true);
            for (int i = until ? 1800 : (int)(much * 60); i > 0 && !(until && seen.Count > 0 && seen[^1].At.Z <= much); i--, tick++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                var press = _passage.Press;
                float gap = 9;
                Passer? nearest = null;
                // Rudi from above, from nose to tail.
                var dog = new Body(Crowds.Passage.Plan(_rudiAt), _rudiYaw - Mathf.Pi / 2, new(.15f, .11f));
                foreach (var q in _passage.People)
                {
                    _toDog = Mathf.Min(_toDog, dog.From(q.Body).Gap);
                    _gave[q] = Mathf.Max(Gave(q), (q.Off + q.Lean * .5f).Length());
                    if (!_paths.TryGetValue(q, out var path)) _paths.Add(q, path = []);
                    path.Add((tick, q.Here - Crowds.Passage.Plan(_stage)));
                    if (_passage.You.From(q.Body).Gap is var g && g < gap) (gap, nearest) = (g, q);
                }
                seen.Add(new(tick / 60f, frame * (_feet.Position - _stage), frame * ((_feet.Position - last) with { Y = 0 }) * 60, press.Passing, press.Turn, press.Lead, gap, nearest, _feet.IsOnWall()));
                last = _feet.Position;
                if (folder != "") await Film(folder, name, tick, view);
            }
            Hold(step[..n], false);
        }
        return seen;
    }

    private Camera3D? _eye;

    private async Task Film(string folder, string name, int tick, string view)
    {
        int every = int.TryParse(OS.GetEnvironment("EVEREST_KTM_EVERY"), out int n) ? n : 3;
        if (tick % every != 0) { GetViewport().Disable3D = true; return; }
        GetViewport().Disable3D = false;
        _outsideView = view != "own";
        if (view is "own" or "out") _camera.MakeCurrent();
        else
        {
            if (_eye is null) AddChild(_eye = new Camera3D { Near = .05f, Far = _camera.Far, Fov = 46 });
            var v = view.Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            _eye.MakeCurrent();
            // Beside the middle of it, not beside the player, so that shoes and shoulders can be compared from one picture to the next.
            _eye.Position = _stage + new Vector3(v[0], v[1], v[2]);
            _eye.LookAt(_stage + (v.Length > 5 ? new Vector3(v[3], v[4], v[5]) : Vector3.Up * .95f));
        }
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        image.SaveJpg(System.IO.Path.Combine(folder, $"{name}-{tick / every:000}.jpg"), .92f);
    }

    // Every so many ticks of a case, for looking closely at one that went wrong.
    private static void Trace(List<Moment> seen, float from, float to, int every)
    {
        foreach (var (m, i) in seen.Select((m, i) => (m, i)))
            if (m.Time >= from && m.Time <= to && i % every == 0)
                GD.Print($"KTM CROWD   {m.Time:0.00} at {m.At.X:0.000} {m.At.Z:0.000} going {m.Speed.X:0.00} {m.Speed.Z:0.00} {m.Passing} turned {Mathf.RadToDeg(m.Turn):0} gap {m.Gap * 1000:0}, theirs off {m.Nearest?.Off.X * 1000:0} {m.Nearest?.Off.Y * 1000:0}");
    }

    private void Must(string name, bool right, string what)
    {
        if (!right) _faults.Add($"{name}: {what}");
    }

    // What holds whatever happens: nobody goes into anybody, nobody is thrown about, the player goes nowhere by themselves.
    private void Always(string name, List<Moment> seen, float into = .02f)
    {
        var worst = seen.MinBy(m => m.Gap);
        Must(name, worst.Gap > -into, $"{-worst.Gap * 1000:0} mm into somebody at {worst.Time:0.0} s");
        for (int i = 1; i < seen.Count; i++)
        {
            float jerk = (seen[i].Speed - seen[i - 1].Speed).Length();
            // A stall or a motorbike is as hard as it is.
            if (jerk > 2.2f && !seen[i].Wall) { Must(name, false, $"the player jerks by {jerk:0.0} m/s in a tick at {seen[i].Time:0.0} s"); break; }
        }
    }

    private void Clear()
    {
        _life.Dismiss();
        foreach (var prop in _props) prop.QueueFree();
        _props.Clear();
    }

    /// <summary>All of them, one after another. What went wrong is in the list.</summary>
    private async Task<List<string>> Cases(string only)
    {
        var c = CultureInfo.InvariantCulture;
        _stage = Lawn();
        _hud.Visible = false;
        bool Asked(string name) => only == "" || only.Split('+').Contains(name);
        void Say(string name, string what) => GD.Print($"KTM CROWD {name}: {what}");
        static float Fast(IEnumerable<Moment> seen) => seen.Select(m => m.Speed.Length()).DefaultIfEmpty(0).Average();

        if (Asked("sparse"))
        {
            // Three come the other way, two stand about, with room for everybody.
            Passer[] walkers = [Walks(.05f, -6, .05f, 9), Walks(-.3f, -9.5f, -.3f, 9), Walks(.34f, -12.5f, .34f, 9)];
            Passer[] standing = [Somebody(.8f, -2.5f, 200), Somebody(-.78f, -5.5f, 40)];
            var seen = await Play("sparse", Spot(0, 4), 0, "W5.5", "3.4,1.7,2.4");
            var on = seen.Where(m => m.Time > .4f).ToList();
            float pace = Fast(on), aside = on.Max(m => Mathf.Abs(m.At.X)), least = on.Min(m => m.Gap);
            Must("sparse", pace > 2.4f, $"slowed down to {pace:0.00} m/s");
            Must("sparse", on.All(m => m.Passing is Way.Free or Way.Brush), $"came to {on.Max(m => m.Passing)}");
            Must("sparse", walkers.Concat(standing).All(q => q.Reactions <= 1), "somebody reacted more than once");
            Must("sparse", standing.All(q => Gave(q) < .35f), "somebody who stood aside stepped away");
            Must("sparse", walkers.All(q => seen.Any(m => m.Nearest == q && m.Gap < .8f)), "not all three were met");
            Always("sparse", seen);
            Say("sparse", $"{pace:0.00} m/s, {least * 1000:0} mm from the nearest, reactions {walkers.Concat(standing).Sum(q => q.Reactions)}");
            Clear();
        }

        // Two who stand close together. The player comes a little to one side of the middle, where there is more room on the other.
        // Named by the shoulder that goes first, with "back" from the other side of the gap.
        foreach (var (name, x, back) in new[] { ("gap-right", -.07f, false), ("gap-left", .07f, false), ("gap-right-back", .07f, true), ("gap-left-back", -.07f, true) })
        {
            if (!Asked("gap") && !Asked(name)) continue;
            Passer[] two = [Somebody(-.43f, 0, 15), Somebody(.43f, 0, 190)];
            int lead = name.Contains("right") ? 1 : -1;
            var seen = await Play(name, Spot(x, back ? -2.6f : 2.6f), back ? Mathf.Pi : 0, "W3.2", back ? "1.6,1.75,1.9" : "1.6,1.75,-1.9");
            var inside = seen.Where(m => m.Passing == Way.Squeeze).ToList();
            Must(name, inside.Count > 12, $"squeezed for {inside.Count / 60f:0.00} s only");
            Must(name, inside.All(m => m.Lead == 0 || m.Lead == lead), $"led with the {(lead > 0 ? "left" : "right")} shoulder instead");
            Must(name, seen[^1].At.Z < -2, $"got as far as {seen[^1].At.Z:0.00} m");
            Must(name, Mathf.Abs(seen[^1].Turn) < .1f && seen[^1].Speed.Length() > 2.4f, "didn't go back to walking");
            Must(name, two.All(q => Gave(q) < .4f), "somebody was sent off");
            Always(name, seen);
            Say(name, $"squeezed for {inside.Count / 60f:0.00} s at {Fast(inside):0.00} m/s with the shoulders turned {Mathf.RadToDeg(inside.Select(m => Mathf.Abs(m.Turn)).DefaultIfEmpty(0).Max()):0}°, {seen.Min(m => m.Gap) * 1000:0} mm between them, they gave {two.Max(Gave) * 1000:0} mm");
            Clear();
        }

        if (Asked("back"))
        {
            Passer[] two = [Somebody(-.43f, 0, 15), Somebody(.43f, 0, 190)];
            var seen = await Play("back", Spot(-.05f, 2.6f), 0, "W=.06,1,S2", "1.6,1.75,-1.9");
            var let = seen.First(m => m.At.Z <= .06f);
            float into = let.Time;
            if (OS.GetEnvironment("EVEREST_KTM_TRACE") != "") Trace(seen, into - .1f, into + 1.6f, 4);
            var rest = seen.Where(m => m.Time > into + .4f && m.Time < into + .95f).ToList();
            var out_ = seen.Where(m => m.Time > into + 1.5f).ToList();
            Must("back", Mathf.Abs(let.At.Z) < .45f && Mathf.Abs(let.Turn) > .4f, $"wasn't between them but at {let.At.Z:0.00} m, turned {Mathf.RadToDeg(let.Turn):0}°");
            Must("back", rest.Max(m => m.Speed.Length()) < .03f, $"went on at {rest.Max(m => m.Speed.Length()):0.00} m/s with no key pressed");
            Must("back", (rest[0].At - let.At).Length() < .3f, $"was carried {(rest[0].At - let.At).Length():0.00} m further");
            Must("back", out_[0].Speed.Z > .3f, "didn't come back out at once");
            Must("back", seen[^1].At.Z > 2, $"came back as far as {seen[^1].At.Z:0.00} m only");
            Must("back", Mathf.Abs(seen[^1].Turn) < .1f, "stayed turned");
            Always("back", seen);
            Say("back", $"stopped within {(rest[0].At - let.At).Length() * 1000:0} mm, and was {seen[^1].At.Z:0.0} m back after {seen[^1].Time - into - 1:0.0} s");
            Clear();
        }

        if (Asked("dense"))
        {
            var many = new List<Passer>();
            for (int row = 0; row < 4; row++)
                for (int i = 0; i < 4; i++) many.Add(Somebody(-1.05f + i * .7f + (row % 2) * .35f, -row * .72f, 37 + 97 * (row * 4 + i)));
            var most = many.ToDictionary(q => q, _ => (Off: 0f, Speed: 0f));
            var seen = await Play("dense", Spot(.1f, 4.2f), 0, "^W3.4,.4", "3.1,2,1.4");
            var met = seen.First(m => m.Gap < .03f);
            var after = seen.Where(m => m.Time > met.Time + .2f && m.Time < met.Time + 1).ToList();
            Must("dense", seen.Where(m => m.Time < met.Time - .5f).Max(m => m.Speed.Length()) > 5, "didn't run");
            Must("dense", Fast(after) < 1.6f, $"ran on at {Fast(after):0.00} m/s among them");
            Must("dense", many.All(q => Gave(q) < .75f), $"somebody was pushed {many.Max(Gave):0.00} m");
            Must("dense", many.All(q => q.Reactions <= 4), $"somebody reacted {many.Max(q => q.Reactions)} times");
            Must("dense", seen.Any(m => m.Passing == Way.Push), "nobody was pushed");
            Always("dense", seen, .035f);
            Say("dense", $"from {seen.Max(m => m.Speed.Length()):0.0} to {Fast(after):0.0} m/s on contact, {many.Count(q => q.Reactions > 0)} of {many.Count} reacted, the furthest pushed {many.Max(Gave) * 1000:0} mm, got {-seen[^1].At.Z:0.0} m in");
            Clear();
        }

        if (Asked("wall"))
        {
            // Somebody at the end of a passage just wide enough for them, with a wall at their back.
            Wall(-.42f, .1f, .2f, 2);
            Wall(.42f, .1f, .2f, 2, true);
            Wall(0, -.3f, .64f, .2f);
            var backed = Somebody(0, 0);
            var seen = await Play("wall", Spot(.03f, 3), 0, "W3.2,S1.6", "1.9,2.3,1.5");
            if (OS.GetEnvironment("EVEREST_KTM_TRACE") != "") Trace(seen, 1.3f, 3.3f, 5);
            var held = seen.Where(m => m.Time is > 2.4f and < 3.15f).ToList();
            var here = backed.Here - new N2(_stage.X, _stage.Z);
            Must("wall", held.All(m => m.At.Z > .25f), $"got to {held.Min(m => m.At.Z):0.00} m");
            Must("wall", held.Any(m => m.Passing == Way.Blocked), $"was {held[^1].Passing}, not blocked");
            Must("wall", Fast(held) < .12f, $"crept on at {Fast(held):0.00} m/s");
            Must("wall", Mathf.Abs(here.X) < .32f - .13f && here.Y > -.2f + .13f, $"stood {here.X:0.00}, {here.Y:0.00} m from the middle, in the wall");
            Must("wall", seen[^1].At.Z > held[^1].At.Z + 2.5f, $"backed away {seen[^1].At.Z - held[^1].At.Z:0.0} m only");
            Always("wall", seen);
            Say("wall", $"stopped {held[^1].At.Z:0.00} m before them, who gave {Gave(backed) * 1000:0} mm and stand {(here.Y + .2f) * 1000:0} mm from the wall at their back, and backed away {seen[^1].At.Z - held[^1].At.Z:0.0} m");
            Clear();
        }

        // An alley, and somebody who comes the other way: with room for two, with room for one and a half, and so narrow that only
        // a doorway lets them by.
        foreach (var (name, wide) in new[] { ("alley", 1.5f), ("alley-tight", 1.12f), ("alley-doorway", .9f) })
        {
            if (!Asked("alleys") && !Asked(name)) continue;
            float half = wide / 2;
            Wall(-half - .1f, -3, .2f, 15);
            if (name == "alley-doorway")
            {
                Wall(half + .1f, 0, .2f, 9, true);
                Wall(half + .1f, -8.2f, .2f, 4.6f, true);
                Wall(half + .6f, -5.2f, .2f, 1.8f, true);
                Wall(half + .35f, -4.4f, .7f, .2f, true);
                Wall(half + .35f, -6, .7f, .2f, true);
            }
            else Wall(half + .1f, -3, .2f, 15, true);
            var comes = Walks(.06f, -8.5f, .06f, 8);
            var seen = await Play(name, Spot(0, 4), 0, "W7", "2.6,2.3,-3.2,.1,.85,-4.9");
            var path = _paths.GetValueOrDefault(comes) ?? [];
            float met = seen.Where(m => m.Nearest == comes).Select(m => m.Gap).DefaultIfEmpty(9).Min(), still = 0, longest = 0;
            foreach (var m in seen) longest = Mathf.Max(longest, still = m.Speed.Length() < .1f ? still + 1 / 60f : 0);
            // To and fro before they are past each other.
            int swings = 0, way = 0;
            float turned = path.Count > 0 ? path[0].At.X : 0;
            foreach (var (tick, at) in path)
            {
                if (at.Y > seen[Mathf.Min(tick, seen.Count - 1)].At.Z + 1) break;
                if (Mathf.Abs(at.X - turned) > .06f)
                {
                    int now = Mathf.Sign(at.X - turned);
                    if (way != 0 && now != way) swings++;
                    (way, turned) = (now, at.X);
                }
                else if (way != 0 && Mathf.Sign(at.X - turned) == way) turned = at.X;
            }
            if (OS.GetEnvironment("EVEREST_KTM_TRACE") != "")
                foreach (var (tick, at) in path) if (tick % 6 == 0) GD.Print($"KTM CROWD   {tick / 60f:0.0} they at {at.X:0.00} {at.Y:0.00}, the player at {seen[Mathf.Min(tick, seen.Count - 1)].At.Z:0.00}");
            Must(name, met < .5f, "nobody was met");
            Must(name, seen[^1].At.Z < -3, $"got as far as {seen[^1].At.Z:0.0} m");
            Must(name, longest < 1.5f, $"stood still for {longest:0.0} s with the key pressed");
            Must(name, swings == 0, $"they dodged to and fro {swings} times");
            float went = path.Count > 0 ? path[^1].At.Y - path[0].At.Y : 0;
            Must(name, went > 2.5f, $"they went on for {went:0.0} m only");
            Always(name, seen);
            Say(name, $"{Fast(seen):0.00} m/s, longest stop {longest:0.0} s, {string.Join(", ", seen.GroupBy(m => m.Passing).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count() / 60f:0.0} s"))}, {met * 1000:0} mm between them, they kept {path.Select(p => p.At.X).DefaultIfEmpty(0).Min():0.00} to {path.Select(p => p.At.X).DefaultIfEmpty(0).Max():0.00} m from the middle and went {went:0.0} m");
            Clear();
        }

        if (Asked("dog"))
        {
            // Somebody's way goes over the place where Rudi sits beside the player.
            await Play("dog", Spot(0, 0), 0, ".5");
            float x = _rudiAt.X - _stage.X + .04f;
            var comes = Walks(x, -7.5f, x, 8);
            var seen = await Play("dog", Spot(0, 0), 0, "9", "2.4,1.9,2.2");
            var path = _paths.GetValueOrDefault(comes) ?? [];
            float aside = path.Select(p => Mathf.Abs(p.At.X - x)).DefaultIfEmpty(0).Max(), end = path.Count > 0 ? path[^1].At.Y : -9;
            Must("dog", _toDog > -.02f, $"somebody walked {-_toDog * 1000:0} mm into Rudi");
            Must("dog", end > 2, $"they got as far as {end:0.0} m");
            Must("dog", aside < .9f, $"they went {aside:0.00} m out of their way");
            Say("dog", $"{_toDog * 1000:0} mm from Rudi, {aside:0.00} m out of their way");
            Clear();
            // And a gap the player gets through sideways, but he doesn't.
            Passer[] two = [Somebody(-.43f, 0, 15), Somebody(.43f, 0, 190)];
            seen = await Play("dog-gap", Spot(-.07f, 2.6f), 0, "W2.4,3", "3.2,2.3,2.4");
            float far = _rudiAt.DistanceTo(Player);
            Must("dog-gap", seen[^1].At.Z < -1, $"the player got as far as {seen[^1].At.Z:0.0} m");
            Must("dog-gap", far < 1.8f, $"Rudi stayed {far:0.0} m behind");
            Must("dog-gap", _toDog > -.02f, $"Rudi was {-_toDog * 1000:0} mm in somebody");
            Say("dog-gap", $"Rudi went round them and is {far:0.0} m from the player, {_toDog * 1000:0} mm from anybody at the nearest");
            Clear();
        }

        if (Asked("cart"))
        {
            // Up behind a cart that rolls on at a stroll, and one that brushes past the player and edges them aside.
            Cart(0, 2.6f, 0, -4.4f, 1.2f);
            var seen = await Play("cart", Spot(0, 4.4f), 0, "W4.5", "2.6,1.5,1");
            if (OS.GetEnvironment("EVEREST_KTM_TRACE") != "") Trace(seen, 1.2f, 4.5f, 6);
            var behind = seen.Where(m => m.Time > 2.5f).Select(m => -m.Speed.Z).ToList();
            Must("cart", behind.Min() > 1.1f && behind.Max() < 1.3f, $"went at {behind.Min():0.00} to {behind.Max():0.00} m/s behind one at 1.20");
            Clear();
            Cart(.88f, 2.6f, .68f, -2.6f, 1.2f);
            seen = await Play("cart", Spot(0, 0), 0, "4", "2.6,1.5,1");
            float along = seen.Max(m => Mathf.Abs(m.At.Z - seen[0].At.Z)), aside = seen.Max(m => Mathf.Abs(m.At.X - seen[0].At.X));
            Must("cart", along < .03f, $"carried the player {along * 100:0} cm along");
            Must("cart", aside is > .02f and < .15f, $"edged the player {aside * 100:0} cm aside");
            Say("cart", $"{behind.Min():0.00} to {behind.Max():0.00} m/s behind one at 1.20. One that brushed past edged the player {aside * 100:0} cm aside and carried them {along * 1000:0} mm along");
            Clear();
        }

        if (Asked("busy"))
        {
            // Down the lane from the north and straight on into the middle of Asan.
            _stage = Streets.Ason with { Y = _valley.Grade.Height(Streets.Ason) };
            for (int i = 0; i < 1200; i++)
            {
                (_feet.Position, _feet.Velocity) = (Spot(.5f, -24) with { Y = _valley.Grade.Height(Spot(.5f, -24)) }, Vector3.Zero);
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            var seen = await Play("busy", Spot(.5f, -24), Mathf.Pi, "W=-1.5", "out");
            if (OS.GetEnvironment("EVEREST_KTM_TRACE") != "") Trace(seen, 0, 60, 20);
            float gone = (seen[^1].At - seen[0].At).Length(), still = 0, longest = 0;
            foreach (var m in seen) longest = Mathf.Max(longest, still = m.Speed.Length() < .1f ? still + 1 / 60f : 0);
            Must("busy", gone > 20, $"got {gone:0.0} m across");
            Must("busy", longest < 4, $"stood still for {longest:0.0} s with the key pressed");
            Always("busy", seen, .035f);
            Say("busy", $"{gone:0.0} m in {seen[^1].Time:0} s, " + string.Join(", ", seen.GroupBy(m => m.Passing).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count() / 60f:0.0} s")) + $", {seen.Select(m => m.Nearest).Where(q => q is { Reactions: > 0 }).Distinct().Count()} people reacted, longest stop {longest:0.0} s");
        }
        GetViewport().Disable3D = false;
        return _faults;
    }
}
