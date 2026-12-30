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
        CheckFaces();
        if (Asked("shop")) CheckSellerHands();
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
        if (only != "" && Asked("inside")) await ShopWelcome();
        if (Asked("asan")) await Market();
        // Longer, separately selectable checks. The ordinary eight greetings also measure
        // the speaker's face and palms, including in the headless pull request run.
        if (only != "" && Asked("company")) await CompanyAtBoudha();
        if (only != "" && Asked("guide")) await DirectionsAndDeparture();
        return _faults;
    }

    // The staff in the walk-in rooms have no spoken prompt. See the greeting
    // from the checkout, wait for it to finish, then step back down the aisle.
    private async Task ShopWelcome()
    {
        var shop = Streets.Shops[0];
        var basis = new Basis(Vector3.Up, shop.Yaw);
        var seller = shop.Door + basis * new Vector3(1.02f, 0, -6.66f);
        var customer = shop.Door + basis * new Vector3(1, 0, -4.88f);
        var door = shop.Door - basis.Z * .6f;
        string folder = OS.GetEnvironment("EVEREST_KTM_BAZAAR");
        for (int i = 0; i < 75; i++) await Wait(door, seller);
        var shape = _life.Sights().Select(f => f.Shape).FirstOrDefault(f => f.Seller is not null
            && ((f.At - seller) with { Y = 0 }).LengthSquared() < .12f);
        Must("inside", shape is not null, "no keeper at the checkout");
        if (shape is null) return;
        int welcomes = 0, samples = 0, up = 0;
        bool active = false;
        float brow = 0;
        for (int i = 0; i < 336; i++)
        {
            await Wait(i < 288 ? customer : door, seller);
            if (folder != "") await Film(folder, "inside", i, "own");
            if (!active && Acting.Sales(shape.Clip)) welcomes++;
            active = Acting.Sales(shape.Clip);
            if (!active || shape.Live is not { Drawn: true } live) continue;
            samples++;
            brow = Math.Max(brow, Math.Abs(live.Brow));
            foreach (var palm in live.Palms)
                if (palm.Origin.Y > .97f && palm.Basis.Y.Y > .62f) up++;
        }
        GD.Print($"KTM CROWD inside welcomes={welcomes} samples={samples} brow={brow:F3} upturned={up} final={shape.Clip}");
        Must("inside", welcomes == 1 && samples > 30 && up == 0 && brow > .001f, "missing or repeated welcome, blank face or upturned palm");
        Must("inside", !active && !shape.Listening, "keeper still presenting to an empty aisle");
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
        float jaw = 0, rounded = 0, brow = 0, lids = 0, widest = 0, worstStep = 0;
        int up = 0, longestUp = 0, sampled = 0;
        int near = 0, crossed = 0, spoken = 0, closed = 0, through = 0;
        Vector3 left = default, right = default;
        bool finite = true;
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
        var workClip = shape.Clip;
        bool others = false;
        Interact();
        for (int i = 0; i < (Round.Word + 4.5f) * 60; i++)
        {
            await Tick();
            if (shape.Live is { Drawn: true } live)
            {
                var l = live.Palms[0].Origin;
                var r = live.Palms[1].Origin;
                finite &= l.IsFinite() && r.IsFinite() && live.Eyes.IsFinite()
                    && float.IsFinite(live.Jaw + live.Roundness + live.Brow + live.Lid);
                if (near++ > 0) worstStep = Math.Max(worstStep, Math.Max(l.DistanceTo(left), r.DistanceTo(right)));
                (left, right) = (l, r);
                // Hands touching at a greeting are fine. Both wrists reaching past the
                // opposite side of the chest at the same time is the old folded pose.
                if (l.X < -.075f && r.X > .075f && l.Z > 0 && r.Z > 0) crossed++;
                if (name == "shop" && (Inside(l) || Inside(r))) through++;
                static bool Inside(Vector3 hand) => hand.Z > Acting.Edge + .04f && hand.Y < Acting.Counter - .06f;
                if (name is "shop" or "stall")
                {
                    // Script.Grip stores the outward palm normal on Y. Sample after
                    // counter clearance, cloth correction, and any crowd reaction.
                    var a = live.Palms[0].Basis.Y;
                    var b = live.Palms[1].Basis.Y;
                    finite &= a.IsFinite() && b.IsFinite();
                    bool raised = l.Y > .97f && a.Y > .62f || r.Y > .97f && b.Y > .62f;
                    up = raised ? up + 1 : 0;
                    longestUp = Math.Max(longestUp, up);
                    sampled++;
                }
                brow = Math.Max(brow, Math.Abs(live.Brow));
                lids = Math.Max(lids, live.Lid);
                if (who.Pass.Voicing != Meant.None)
                {
                    spoken++;
                    jaw = Math.Max(jaw, live.Jaw);
                    rounded = Math.Max(rounded, live.Roundness);
                    widest = Math.Max(widest, who.Pass.Lips.Wide);
                }
                else if (i > 180 && live.Jaw < .035f) closed++;
            }
            if (line < 0 && Notice.Contains('·')) line = i;
            others |= line >= 0 && Toast > .1f && Prompt == "E   Say hello";
            if (i == 150)
            {
                var to = Player - shape.At;
                turned = Mathf.Abs(Mathf.AngleDifference(shape.Yaw, Mathf.Atan2(to.X, to.Z)));
            }
        }
        // Whoever sits, or has their hands full, only looks up.
        if (works)
            Must(name, shape.Seller is not null && workClip is Clip.Fry or Clip.Thread or Clip.Polish
                && clips.All(c => c == workClip), "conversation interrupted occupied hands");
        bool sits = works || shape.Clip is Clip.Sit or Clip.Rest;
        GD.Print($"KTM CROWD {name}: looked up and could be asked after {prompt / 60f:0.0} s, \"{_voices.Last}\", {line / 60f:0.0} s later \"{Notice}\", {Mathf.RadToDeg(turned):0}° off, {string.Join(" ", clips)}, then {doing()} again, {(shape.At - home).Length() * 1000:0} mm and {Mathf.RadToDeg(Mathf.AngleDifference(yaw, shape.Yaw)):0}° off");
        GD.Print($"KTM CROWD face {name} {shape.Look.Rig.Id}{shape.Look.Cut}: near={near} voiced={spoken} jaw={jaw:F3} round={rounded:F3} wide={widest:F3} closed={closed} brow={brow:F3} lid={lids:F3} crossed={crossed} inside={through} max palm step={worstStep * 1000:F1}mm");
        if (name is "shop" or "stall")
        {
            GD.Print($"KTM CROWD seller {name} samples={sampled} longest upturned palm={longestUp} ticks");
            Must(name, sampled > 180 && longestUp < 15, "missing seller or sustained palm-up pose");
            Must(name, worstStep < .16f, "seller's hand jumped in conversation or release");
        }
        Must(name, finite, "non-finite hands or expression");
        Must(name, spoken > 0 && jaw > .03f && closed > 0, "voice did not open and release this person's mouth");
        if (name == "shop") Must(name, crossed == 0, "both wrists crossed the body behind the counter");
        if (name == "shop") Must(name, through == 0, "a hand went through the counter");
        Must(name, line is > 20 and < 60, "no answer came");
        Must(name, _voices.Said == said + 1, $"{_voices.Said - said} voices were heard");
        Must(name, !others, "the next one could be asked before the answer was read");
        Must(name, sits || turned < .65f, $"they turned their back or their side, {Mathf.RadToDeg(turned):0}° off");
        Must(name, sits || clips.Contains(Clip.Greet) == greets, greets ? "no greeting" : "a greeting of another country");
        if (name is "shop" or "stall")
            Must(name, shape.Seller is not null && clips.Any(Acting.Sales) && !clips.Any(c => c is Clip.Tell or Clip.Explain),
                "seller fell back to the shared speech gesture");
        else Must(name, clips.Any(c => c is Clip.Tell or Clip.Explain or Clip.Point) || sits, "they said it without moving a hand");
        Must(name, doing() == was, $"they were at {was} and are at {doing()} now");
        Must(name, (shape.At - home).Length() < .08f && Mathf.Abs(Mathf.AngleDifference(yaw, shape.Yaw)) < .3f, "they are not back in their place");
        Must(name, spin < 3.4f, $"they spun round at {spin:0.0} rad/s");
    }

    // The street meshes have no Live correction. Inspect every staged sales
    // take, including the mirrored takes and the return to a hanging hand.
    private void CheckSellerHands()
    {
        int builds = 0, frames = 0;
        foreach (var moves in _troupe.Looks.Select(l => l.Moves).Distinct())
        {
            builds++;
            foreach (var clip in Enum.GetValues<Clip>().Where(Acting.Sales))
            {
                var (from, count) = moves.Rows[clip];
                bool raised = false, clean = true;
                for (int i = 0; i < count; i++)
                {
                    frames++;
                    for (int side = 0; side < 2; side++)
                    {
                        var hand = moves.Palms[(from + i) * 2 + side];
                        var p = hand.Origin;
                        raised |= p.Y > .97f && p.Z > .16f;
                        clean &= p.IsFinite() && hand.Basis.Y.IsFinite() && hand.Basis.Y.Y < .62f
                            && (side == 0 ? p.X : -p.X) > .03f;
                        if (i == count - 1)
                            clean &= p.DistanceTo(moves.Palms[from * 2 + side].Origin) < .015f;
                    }
                }
                Must("shop", raised && clean, $"build {builds} {clip} failed lift, palm normal, midline or release");
            }
        }
        Must("shop", frames > 0, "no staged sales gestures");
        GD.Print($"KTM CROWD sales {builds} builds, {frames} frames");
    }

    // Verify the data that reaches the shader, after wardrobe packing and mesh reduction.
    // A textured face can look fine at rest even if all the expression weights were lost.
    private void CheckFaces()
    {
        int checkedFaces = 0;
        foreach (var look in _troupe.Looks)
        {
            using var arrays = look.Meshes[0].SurfaceGetArrays(0);
            var part = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
            var tint = arrays[(int)Mesh.ArrayType.Custom2].AsByteArray();
            int areas = 0;
            for (int i = 0; i < part.Length; i++)
            {
                if ((Mathf.RoundToInt(part[i].X) & 7) != (int)Part.Head) continue;
                for (int j = 0; j < 3; j++)
                {
                    int w = tint[4 * i + j];
                    if ((w & 15) != 0) areas |= 1 << (2 * j);
                    if ((w >> 4) != 0) areas |= 2 << (2 * j);
                }
                int orbit = Mathf.RoundToInt((part[i].X - Mathf.Floor(part[i].X)) * 1024);
                if ((orbit & 15) != 0) areas |= 64;
                if ((orbit >> 4) != 0) areas |= 256;
                if (part[i].Y - Mathf.Floor(part[i].Y) > .001f) areas |= 128;
                if (areas == 511) break;
            }
            Must("face", areas == 511, $"{look.Rig.Id}{look.Cut} incomplete weights {areas:X3}");
            checkedFaces++;
        }
        GD.Print($"KTM CROWD checked facial weights on {checkedFaces} looks");
    }

    // Stay beside a real group rather than forcing its speaker or phase. Watch both
    // the choice of speaker and the independent near poses over at least one handoff.
    private async Task CompanyAtBoudha()
    {
        string folder = OS.GetEnvironment("EVEREST_KTM_BAZAAR");
        var door = Streets.Stupa + Streets.P(1, 55.4f);
        StreetLife.Folk[] group = [];
        for (int i = 0; i < 900; i++)
        {
            await Wait(door, Streets.Stupa);
            if (i < 120 || i % 30 != 0) continue;
            var party = _visitors.Sights()
                .Where(f => f.Who is Soul { Deed: Deed.Talk, There: true, Halt.Reason: Reason.Talk,
                    Party.Stay: > 15, Party.Souls.Length: 2 or 3 })
                .GroupBy(f => ((Soul)f.Who).Party)
                .Where(g => g.Count() == g.Key.Souls.Length && g.Key.Speaker >= 0)
                .OrderBy(g => g.First().At.DistanceSquaredTo(door)).FirstOrDefault();
            if (party is null) continue;
            group = party.ToArray();
            break;
        }
        Must("company", group.Length > 1, "no group found by the shopfronts");
        if (group.Length == 0) return;
        var centre = group.Aggregate(Vector3.Zero, (sum, f) => sum + f.At) / group.Length;
        var at = centre + ((Streets.Stupa - centre) with { Y = 0 }).Normalized() * 2.2f;
        for (int i = 0; i < 36; i++) await Wait(at, centre);
        int first = -1, second = -1, quiet = 0, listener = 0, overlap = 0;
        int pause = 0, motion = 0;
        var watching = new Dictionary<int, Vector2>();
        for (int i = 0; i < 780; i++)
        {
            await Wait(at, centre);
            if (folder != "") await Film(folder, "company", i, "own");
            int count = 0, present = 0;
            foreach (var f in group)
            {
                if (f.Shape.Live is not { Drawn: true } live) continue;
                present++;
                if (f.Shape.Speaking)
                {
                    count++;
                    int id = ((Soul)f.Who).Id;
                    if (first < 0) first = id;
                    else if (first != id && second < 0) (second, pause) = (id, quiet);
                }
                if (f.Shape.Listening && !f.Shape.Speaking && f.Shape.Minds != null && live.Eyes.IsFinite())
                {
                    int id = ((Soul)f.Who).Id;
                    listener++;
                    if (!watching.TryGetValue(id, out var start)) watching[id] = live.Eyes;
                    else if (start.DistanceTo(live.Eyes) > .005f) motion++;
                }
            }
            // Only count the uninterrupted silence immediately before the new speaker.
            if (second < 0)
                quiet = first >= 0 && count == 0 && present == group.Length ? quiet + 1 : 0;
            if (count > 1) overlap++;
            if (second >= 0 && i > 180 && motion > 0) break;
        }
        GD.Print($"KTM CROWD company: {group.Length} people at {centre}, speakers {first} and {second}, pause={pause} listener={listener} motion={motion} overlap={overlap}");
        GetViewport().Disable3D = folder != "";
        Must("company", second >= 0 && listener > 0 && overlap == 0, "no distinct speaker/listener handoff");
        Must("company", pause >= 6, "less than a tenth of a second between speakers");
        Must("company", motion > 0, "listeners kept a fixed gaze");
    }

    // Ask an actual street guide for directions. Verify the raised palm's finger axis
    // against the first landmark, then back away with the walk key during the answer.
    private async Task DirectionsAndDeparture()
    {
        string folder = OS.GetEnvironment("EVEREST_KTM_BAZAAR");
        foreach (var street in new[] { Streets.Thamel + Streets.P(2.85f, -34), Streets.Durbar + Streets.P(18, 9.2f) })
        {
            for (int i = 0; i < 90; i++) await Wait(street, street + Vector3.Forward);
            var guides = _life.Sights().Where(f => f.Near && f.What.StartsWith("Guide ", StringComparison.Ordinal))
                .OrderBy(f => f.At.DistanceSquaredTo(street)).Take(12).ToList();
            foreach (var guide in guides)
            {
                var f = guide.Shape;
                var dest = ((f.At - Streets.Durbar) with { Y = 0 }).Length() < 70 ? Streets.Makhan : Streets.Shops[0].Door;
                if (((dest - f.At) with { Y = 0 }).Length() < 5) continue;
                var forward = ((dest - f.At) with { Y = 0 }).Normalized().Rotated(Vector3.Up, .34f);
                for (int i = 0; i < 75; i++)
                {
                    await Wait(f.Here + forward * 1.55f, f.Here);
                    if (guide.Pass.Heeds && Prompt == "E   Say hello") break;
                }
                if (!guide.Pass.Heeds || Prompt != "E   Say hello") continue;
                Interact();
                int depart = -1;
                float best = -1, peak = 0, worst = 0;
                Vector3 left = default, right = default;
                bool ready = false;
                try
                {
                    for (int i = 0; i < 420; i++)
                    {
                        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                        if (folder != "") await Film(folder, "guide", i, "own");
                        if (f.Live is not { Drawn: true } live) continue;
                        var l = live.Palms[0].Origin;
                        var r = live.Palms[1].Origin;
                        if (ready) worst = Math.Max(worst, Math.Max(l.DistanceTo(left), r.DistanceTo(right)));
                        (left, right, ready) = (l, r, true);
                        if (f.Direction is { } target && live.PointWeight > peak)
                        {
                            peak = live.PointWeight;
                            var axis = live.Palms[live.PointSide].Basis.X.Rotated(Vector3.Up, f.Yaw + guide.Pass.Swivel);
                            var to = ((dest - f.Here) with { Y = 0 }).Normalized();
                            var indicated = ((target - f.Here) with { Y = 0 }).Normalized();
                            best = Math.Min(to.Dot(indicated), to.Dot((axis with { Y = 0 }).Normalized()));
                        }
                        if (depart < 0 && peak > .55f)
                        {
                            depart = i;
                            Hold("S", true);
                        }
                        if (depart >= 0 && i == depart + 75) Hold("S", false);
                        if (depart >= 0 && i >= depart + 150) break;
                    }
                }
                finally { Hold("S", false); }
                float far = f.Here.DistanceTo(Player);
                GD.Print($"KTM CROWD guide: {Notice} towards {dest} peak={peak:F2} alignment={best:F3} departure={depart} distance={far:F2} max palm step={worst * 1000:F1}mm");
                Must("guide", depart >= 0 && best > .8f, "hand did not indicate the named landmark");
                Must("guide", far > 3.6f && !f.Speaking && f.Live is { PointWeight: < .05f }, "point did not settle on walking away");
                Must("guide", worst < .16f, "palm jumped during conversation or release");
                return;
            }
        }
        Must("guide", false, "no guide could be asked");
    }
}
