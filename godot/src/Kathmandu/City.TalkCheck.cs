using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Everest.Kathmandu.Crowds;
using Godot;
using Round = Everest.Core.Kathmandu.Crowds.Kora;

namespace Everest.Kathmandu;

// A word with somebody, as the player has it: up to them, E, and what they make of it until they are back at what they did.
// Filmed as well with EVEREST_KTM_BAZAAR set to a folder, as the cases are (City.CrowdCases.cs).
public partial class City
{
    /// <summary>With one who waits in the street, one who stands and one who sits at the stupa, a visitor, somebody behind the
    /// counter of their shop, and in Asan with a seller whose hands are free, one whose hands are at work, and one on a bench.
    /// What went wrong is in the list.</summary>
    private async Task<List<string>> Talks(string only)
    {
        bool Asked(string name) => only == "" || only.Split('+').Contains(name);
        _faults.Clear();
        _hud.Visible = OS.GetEnvironment("EVEREST_KTM_BAZAAR") != "";
        if (Asked("street"))
        {
            _stage = Lawn();
            var who = Somebody(0, 0, 90);
            await Wait(Spot(.2f, 1.5f), Spot(2, 3));
            var folk = _life.Sights().First(f => f.Pass == who);
            await Talk("street", folk, Spot(.2f, 1.5f), () => "waits", greets: true);
            Clear();
        }
        foreach (string name in new[] { "stands", "sits", "guest" })
        {
            if (!Asked(name)) continue;
            // Off the path, where the benches and the lamps are.
            var door = Streets.Stupa + Streets.P(1, 55.4f);
            StreetLife.Folk? found = null;
            for (int i = 0; i < 3600 && found is null; i++)
            {
                await Wait(door, Streets.Stupa);
                if (i > 120) found = _visitors.Sights().Where(f => f.Who is Soul s && Round.Hosts(s) && s.Party.Stay > 12 && s.Sat > 0 == (name == "sits") && s.Party.Caller == Caller.Tourist == (name == "guest") && s.Token == Token.None && Room(f) is not null)
                    .OrderBy(f => f.At.DistanceSquaredTo(Player)).Select(f => (StreetLife.Folk?)f).FirstOrDefault();
            }
            Must(name, found is not null, "nobody had time");
            if (found is not { } who) continue;
            var soul = (Soul)who.Who;
            GD.Print($"KTM CROWD {name}: {who.What}");
            await Talk(name, who, Room(who)!.Value, () => $"{soul.Deed} at {soul.Halt?.Reason}", greets: name == "stands");
        }
        if (Asked("shop"))
        {
            (StreetLife.Folk Who, Vector3 At)? found = null;
            var door = Streets.Stupa + Streets.P(1, 55.4f);
            for (int i = 0; i < 600 && found is null; i++)
            {
                await Wait(door, Streets.Stupa + Streets.P(1, 60));
                if (i < 200) continue;
                foreach (var (who, shape, till) in _keepers.Sights().OrderBy(k => k.Shape.At.DistanceSquaredTo(Player)))
                    if (till is { Hands: true, Front.Glazed: false } && Step(till) is { } at)
                    {
                        found = (new(who, $"trade {till.Front.Trade}, {shape.Clip}, counter {till.Counter:0.00} m", shape.At, shape.Yaw, 0, shape, who, true, true, false, 0, 9), at);
                        break;
                    }
            }
            Must("shop", found is not null, "nobody keeps a shop here");
            if (OS.GetEnvironment("EVEREST_KTM_TRACE") != "")
                foreach (var (_, shape, till) in _keepers.Sights())
                    GD.Print($"KTM CROWD   trade {till.Front.Trade}, look {till.Front.Look}, {till.Front.Width:0.0} m wide{(till.Front.Glazed ? ", behind glass" : "")}, at {till.Front.At.X - Streets.Ason.X:0.00},{till.Front.At.Z - Streets.Ason.Z:0.00} yaw {Mathf.RadToDeg(till.Front.Yaw):0}: {(shape.Look.Rig.Woman ? "a woman" : "a man")} in {shape.Look.Cut}, {shape.Clip}, counter {till.Counter:0.00} m{(till.Hands ? ", both hands" : "")}");
            if (found is { } one)
            {
                GD.Print($"KTM CROWD shop: {one.Who.What} at {one.Who.At.X:0.0} {one.Who.At.Z:0.0}, {one.Who.At.DistanceTo(one.At):0.00} m off");
                await Talk("shop", one.Who, one.At, () => "keeps shop", greets: true);
            }
        }
        foreach (string name in new[] { "stall", "work", "tea" })
        {
            if (!Asked(name)) continue;
            (Passer Who, Figure Shape, Clip Own, char Trade, Vector3 At)? found = null;
            for (int i = 0; i < 1500 && found is null; i++)
            {
                await Wait(Streets.Ason, Streets.Ason + Vector3.Forward);
                if (i < 60 || !_crowd.Open) continue;
                foreach (var (who, shape, own, trade) in _crowd.Sellers().OrderBy(s => s.Shape.At.DistanceSquaredTo(Player)))
                {
                    bool fits = name switch { "stall" => own == Clip.Tend, "work" => own is Clip.Fry or Clip.Thread or Clip.Polish, _ => own == Clip.Rest };
                    if (!fits || Before(shape) is not { } at) continue;
                    // And once more from there: carts are solid, and people have their full size, only near the player.
                    for (int t = 0; t < 4; t++) await Wait(at, shape.At);
                    if (Before(shape) is not { } free) continue;
                    found = (who, shape, own, trade, free);
                    break;
                }
            }
            Must(name, found is not null, "nobody sells here");
            if (found is not { } one) continue;
            GD.Print($"KTM CROWD {name}: trade {one.Trade}, {one.Own}, {one.Shape.At.DistanceTo(one.At):0.00} m off");
            await Talk(name, new(one.Who, $"trade {one.Trade}", one.Shape.At, one.Shape.Yaw, 0, one.Shape, one.Who, true, true, false, 0, 9), one.At, () => "sells", greets: name == "stall", works: name == "work");
        }
        if (Asked("asan")) await Market();
        return _faults;
    }

    // Up to everybody who sells in Asan, one after the other: each of them looks up at somebody who stands before their goods.
    private async Task Market()
    {
        for (int i = 0; i < 1500 && !_crowd.Open; i++) await Wait(Streets.Ason, Streets.Ason + Vector3.Forward);
        int all = 0, asked = 0;
        foreach (var (who, shape, own, trade) in _crowd.Sellers().ToList())
        {
            all++;
            Vector3? at = null;
            int t = 0;
            for (Prompt = ""; t < 150 && Prompt != "E   Say hello"; t++)
            {
                at ??= Before(shape);
                await Wait(at ?? shape.At + new Vector3(Mathf.Sin(shape.Yaw), 0, Mathf.Cos(shape.Yaw)) * 4, shape.At);
            }
            if (t < 150) asked++;
            else GD.Print($"KTM CROWD   trade {trade}, {own} at {shape.At.X - Streets.Ason.X:0.0},{shape.At.Z - Streets.Ason.Z:0.0} takes no notice{(at is null ? ": nowhere to stand" : $" from {at.Value.DistanceTo(shape.At):0.00} m")}");
        }
        GD.Print($"KTM CROWD asan: {asked} of {all} can be asked");
        Must("asan", all > 40 && asked > all * .85f, $"only {asked} of {all} can be asked");
    }

    // A free place in front of a seller's goods, with nobody else on it or in between.
    private Vector3? Before(Figure who)
    {
        using var ask = new PhysicsShapeQueryParameters3D { Shape = new CylinderShape3D { Radius = .3f, Height = 1.5f }, CollisionMask = 1 | 4 | 8 | 16 };
        for (float far = 1.5f; far < 2.9f; far += .1f)
            foreach (float turn in new[] { 0, .2f, -.2f, .4f, -.4f, .6f, -.6f })
            {
                var at = who.At + new Vector3(Mathf.Sin(who.Yaw + turn), 0, Mathf.Cos(who.Yaw + turn)) * far;
                at.Y = _valley.Grade.Height(at);
                ask.Transform = new(Basis.Identity, at + Vector3.Up * 1.1f);
                if (GetWorld3D().DirectSpaceState.IntersectShape(ask, 1).Count > 0) continue;
                var you = new Body(Passage.Plan(at), Body.Heading(Passage.Plan(who.At - at)), Build.Traveller);
                if (_passage.People.Any(q => you.From(q.Body).Gap < .04f)) continue;
                if (!_crowd.Places().Any(o => o != who.At && (((o - at) with { Y = 0 }).LengthSquared() < .2f || Sight.Hides(Passage.Plan(o - at), Passage.Plan(who.At - at))))) return at;
            }
        return null;
    }

    // The nearest free place to a shop's step, or to what stands before it, across from whoever keeps it.
    private Vector3? Step(Valley.Till till)
    {
        using var ask = new PhysicsShapeQueryParameters3D { Shape = new CylinderShape3D { Radius = .3f, Height = 1.5f }, CollisionMask = 1 | 4 | 8 | 16 };
        var out_ = new Vector3(Mathf.Sin(till.Front.Yaw), 0, Mathf.Cos(till.Front.Yaw));
        float in_ = (till.Front.At - till.At).Dot(out_);
        for (float d = .4f; d < 1.7f; d += .1f)
        {
            var at = till.At + out_ * (in_ + d);
            at.Y = _valley.Grade.Height(at);
            ask.Transform = new(Basis.Identity, at + Vector3.Up * 1.1f);
            if (GetWorld3D().DirectSpaceState.IntersectShape(ask, 1).Count == 0) return at;
        }
        return null;
    }

    // A free place an arm's length and a half from them, not between them and what they look at.
    private Vector3? Room(StreetLife.Folk who)
    {
        using var ask = new PhysicsShapeQueryParameters3D { Shape = new CylinderShape3D { Radius = .34f, Height = 1.5f }, CollisionMask = 1 | 4 | 8 | 16 };
        foreach (float turn in who.Shape.Clip is Clip.Sit or Clip.Rest ? new[] { .5f, -.5f, .2f, .9f, -.9f } : new[] { 1.9f, -1.9f, 1.5f, -1.5f, 2.3f, -2.3f })
        {
            var at = who.At + new Vector3(Mathf.Sin(who.Yaw + turn), 0, Mathf.Cos(who.Yaw + turn)) * 1.45f;
            at.Y = _valley.Grade.Height(at);
            ask.Transform = new(Basis.Identity, at + Vector3.Up * 1.1f);
            if (GetWorld3D().DirectSpaceState.IntersectShape(ask, 1).Count == 0 && !_visitors.Sights().Any(o => o.Who != who.Who && (((o.At - at) with { Y = 0 }).LengthSquared() < .5f || Sight.Hides(Passage.Plan(o.At - at), Passage.Plan(who.At - at))))) return at;
        }
        return null;
    }

    private async Task Wait(Vector3 at, Vector3 to)
    {
        var way = to - at;
        (_feet.Position, _feet.Velocity, _yaw, _pitch) = (at with { Y = _valley.Grade.Height(at) + .03f }, Vector3.Zero, Mathf.Atan2(-way.X, -way.Z), -.06f);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task Talk(string name, StreetLife.Folk who, Vector3 at, Func<string> doing, bool greets, bool works = false)
    {
        string folder = OS.GetEnvironment("EVEREST_KTM_BAZAAR"), view = OS.GetEnvironment("EVEREST_KTM_VIEW") is { Length: > 0 } other ? other : "own";
        var shape = who.Shape;
        _stage = who.At;
        // There already, but looking elsewhere.
        for (int i = 0; i < 80; i++) await Wait(at, at * 2 - shape.At);
        var (home, yaw, was) = (shape.At, shape.Yaw, doing());
        int tick = 0, prompt = -1, line = -1;
        float turned = 9, spin = 0, last = shape.Yaw;
        var clips = new List<Clip>();
        Notice = "";
        Toast = 0;
        async Task Tick()
        {
            await Wait(at, shape.At);
            if (folder != "") await Film(folder, name, tick, view);
            tick++;
            // Over a few ticks, because some of them move with the engine's pictures.
            if (tick % 6 == 0) (spin, last) = (Mathf.Max(spin, Mathf.Abs(Mathf.AngleDifference(last, shape.Yaw)) * 10), shape.Yaw);
            if (clips.Count == 0 || clips[^1] != shape.Clip) clips.Add(shape.Clip);
        }
        // Whoever is just taking a picture takes it first.
        while (tick < 600 && prompt < 0)
        {
            await Tick();
            if (Prompt == "E   Say hello") prompt = tick;
        }
        // Whoever has goods in their hands puts them down, and doesn't take up more while somebody stands there.
        int free = tick;
        while (greets && clips[^1] is Clip.Tend or Clip.Weigh or Clip.Pack && tick < free + 900) await Tick();
        if (tick > free) GD.Print($"KTM CROWD {name}: hands free after {(tick - free) / 60f:0.0} s more");
        Must(name, prompt > 15, prompt < 0 ? "nobody looked up" : $"asked after {prompt / 60f:0.0} s, before they had looked up");
        if (prompt < 0) return;
        Must(name, shape.Minds is { } eyes && eyes.DistanceTo(Player + Vector3.Up * 1.6f) < .5f, "they look somewhere else");
        clips.Clear();
        int said = _voices.Said;
        bool others = false;
        Interact();
        for (int i = 0; i < (Round.Word + 4.5f) * 60; i++)
        {
            await Tick();
            if (line < 0 && Notice.Contains('·')) line = i;
            others |= line >= 0 && Toast > .1f && Prompt == "E   Say hello";
            if (i == 150)
            {
                var to = Player - shape.At;
                turned = Mathf.Abs(Mathf.AngleDifference(shape.Yaw, Mathf.Atan2(to.X, to.Z)));
            }
        }
        // Whoever sits, or has their hands full, only looks up.
        bool sits = works || shape.Clip is Clip.Sit or Clip.Rest;
        GD.Print($"KTM CROWD {name}: looked up and could be asked after {prompt / 60f:0.0} s, \"{_voices.Last}\", {line / 60f:0.0} s later \"{Notice}\", {Mathf.RadToDeg(turned):0}° off, {string.Join(" ", clips)}, then {doing()} again, {(shape.At - home).Length() * 1000:0} mm and {Mathf.RadToDeg(Mathf.AngleDifference(yaw, shape.Yaw)):0}° off");
        Must(name, line is > 20 and < 60, "no answer came");
        Must(name, _voices.Said == said + 1, $"{_voices.Said - said} voices were heard");
        Must(name, !others, "the next one could be asked before the answer was read");
        Must(name, sits || turned < .65f, $"they turned their back or their side, {Mathf.RadToDeg(turned):0}° off");
        Must(name, sits || clips.Contains(Clip.Greet) == greets, greets ? "no greeting" : "a greeting of another country");
        Must(name, clips.Any(c => c is Clip.Tell or Clip.Explain or Clip.Point) || sits, "they said it without moving a hand");
        Must(name, doing() == was, $"they were at {was} and are at {doing()} now");
        Must(name, (shape.At - home).Length() < .08f && Mathf.Abs(Mathf.AngleDifference(yaw, shape.Yaw)) < .3f, "they are not back in their place");
        Must(name, spin < 3.4f, $"they spun round at {spin:0.0} rad/s");
    }
}
