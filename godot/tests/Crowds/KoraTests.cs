using System.Numerics;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Crowds;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Crowds;

/// <summary>Everybody at the stupa for some minutes of an hour, sixty times a second.</summary>
public class KoraTests(ITestOutputHelper output)
{
    private const float Dt = 1 / 60f;
    // Before the southern lane, off the path.
    private static readonly Vector2 Door = new(1, 56);

    [Theory]
    [InlineData(6.8f, 21)]
    [InlineData(13f, 22)]
    [InlineData(17.6f, 23)]
    public void TheyWalkRoundTogetherAndInNobodysWay(float hour, int seed)
    {
        var kora = new Kora(seed);
        var was = new Dictionary<int, (Vector2 At, float Yaw, float Swing)>();
        var back = new Dictionary<int, float>();
        float worst = 9, apart = 0, stuck = 0, spin = 0, jerk = 0;
        int walking = 0, wrong = 0, stops = 0;
        string who = "";
        for (int t = 0; t < 180 * 60; t++)
        {
            kora.Step(Dt, Door, hour * 60 + t * Dt / 60);
            foreach (var s in kora.Souls)
            {
                if (!s.Party.Here) { was.Remove(s.Id); continue; }
                float swing = 99;
                if (was.TryGetValue(s.Id, out var last))
                {
                    float step = (s.At - last.At).Length() / Dt;
                    Assert.True(step < 1.9f, $"{s.Party.Caller} leaps at {step:0.0} m/s");
                    swing = Body.Between(last.Yaw, s.Yaw) / Dt;
                    spin = MathF.Max(spin, MathF.Abs(swing));
                    // Whoever turns goes on turning: a tick without it, on coming to a stop, showed as a hitch.
                    if (last.Swing < 90) jerk = MathF.Max(jerk, MathF.Abs(swing - last.Swing));
                }
                was[s.Id] = (s.At, s.Yaw, swing);
                stuck = MathF.Max(stuck, s.Stuck);
            }
            if (t % 12 != 0) continue;
            var here = kora.Souls.Where(s => s.Party.Here).ToList();
            foreach (var s in here)
            {
                Clear(s);
                bool round = s.Party.Stage == Stage.Round && s.Leg >= s.Way.Length;
                if (s.There && s.Party.Stage == Stage.Stop)
                {
                    stops++;
                    float far = s.At.Length();
                    Assert.True(far > BoudhaPlan.KoraOut - .15f || BoudhaPlan.FromWall(s.At.X, s.At.Y) < 2.1f, $"{s.Deed} in the middle of the path, {far:0.0} m out");
                }
                if (!round) continue;
                walking++;
                // Aside for a moment is one thing, against the others another.
                back[s.Id] = Vector2.Dot(s.Going, Kora.Onward(s.At)) < -.1f ? back.GetValueOrDefault(s.Id) + .2f : 0;
                if (back[s.Id] > 1.5f) wrong++;
                if (s.Place > 0 && s.Party.Souls.All(o => o.Leg >= o.Way.Length) && s.Party.Left < 0 == false) apart = MathF.Max(apart, (s.At - s.Party.Souls[0].At).Length());
            }
            for (int i = 0; i < here.Count; i++)
                for (int j = 0; j < i; j++)
                {
                    if ((here[i].At - here[j].At).LengthSquared() > .5f) continue;
                    float gap = At(here[i]).From(At(here[j])).Gap;
                    if (gap < worst) (worst, who) = (gap, $"{here[i].Party.Caller} {here[i].Deed} and {here[j].Party.Caller} {here[j].Deed} after {t * Dt:0} s");
                }
        }
        output.WriteLine($"{hour}: worst {worst * 1000:0} mm ({who}), apart {apart:0.0} m, stuck {stuck:0.0} s, {walking} walking, {stops} at a stop, turned at {spin:0.0} rad/s");
        Assert.True(worst > -.035f, $"in each other by {-worst * 1000:0} mm: {who}");
        Assert.True(apart < 4.5f, $"a company came {apart:0.0} m apart");
        Assert.True(stuck < 9, $"somebody was stuck for {stuck:0} s");
        Assert.True(wrong == 0, "somebody went round the wrong way");
        Assert.True(spin < 3.1f);
        Assert.True(jerk < .7f, $"somebody turned with a jerk of {jerk:0.0} rad/s in one tick");
        Assert.InRange((float)stops / (stops + walking), .15f, .6f);
    }

    [Fact]
    public void TheSquareFillsAndEmptiesWithTheHours()
    {
        int At(float hour, Func<Caller, bool>? of = null)
        {
            var kora = new Kora(5);
            kora.Step(Dt, Door, hour * 60);
            return kora.Souls.Count(s => s.Party.Here && (of?.Invoke(s.Party.Caller) ?? true));
        }
        int dawn = At(7), noon = At(12), dusk = At(17.5f), night = At(23.5f);
        Assert.InRange(dawn, Kora.Most - 2, Kora.Most + 4);
        Assert.InRange(noon, dawn * .4f, dawn * .7f);
        Assert.InRange(dusk, Kora.Most - 2, Kora.Most + 4);
        Assert.InRange(night, 5, 25);
        // Children in uniform on their way to school and home, visitors by day.
        output.WriteLine($"dawn {dawn}, noon {noon}, dusk {dusk}, night {night}; pupils {At(9.4f, c => c == Caller.Pupil)} and {At(16.2f, c => c == Caller.Pupil)}, tourists {At(13, c => c == Caller.Tourist)} at noon and {At(5.5f, c => c == Caller.Tourist)} at dawn");
        Assert.Equal(0, At(12.5f, c => c == Caller.Pupil));
        Assert.True(At(9.4f, c => c == Caller.Pupil) + At(16.2f, c => c == Caller.Pupil) > 5);
        Assert.True(At(13, c => c == Caller.Tourist) / (float)At(13) > 2.5f * At(5.5f, c => c == Caller.Tourist) / At(5.5f));
    }

    [Fact]
    public void ALongViewAlongTheLaneProtectsArrivalsButTheStupaStillHidesTheOtherSide()
    {
        var kora = new Kora(9);
        kora.Step(Dt, new(1, 225), 480);
        Assert.True(kora.Seen(new(1, 86)));
        Assert.True(kora.Seen(new(1, 54)));
        kora.Step(Dt, new(1, 135), 480);
        Assert.False(kora.Seen(new(1, -54)));
    }

    [Fact]
    public void AWalkerInTheSquareIsVisibleThroughEachNarrowPassage()
    {
        var kora = new Kora(9);
        Assert.Equal(4, BoudhaHouses.Alleys.Length);
        foreach (var way in BoudhaHouses.Alleys)
        {
            var axis = new Vector2(MathF.Sin(way.Bearing), MathF.Cos(way.Bearing));
            Vector2 outside = axis * (BoudhaPlan.Backs + 1), inside = axis * BoudhaPlan.Kora;
            kora.Step(Dt, outside, 480);
            Assert.True(kora.Seen(inside), $"Looking into the square at {way.Bearing}");
            kora.Step(Dt, inside, 480);
            Assert.True(kora.Seen(outside), $"Looking back at {way.Bearing}");
        }
    }

    [Fact]
    public void SkippingToRushHourDoesNotScatterNewPeopleAcrossTheSquare()
    {
        var kora = new Kora(31) { Overlook = at => at.Y < -60 };
        kora.Step(Dt, Door, 720);
        Assert.True(kora.Seen(new(0, -86)));
        Assert.False(kora.Seen(new(0, -54)));
        var before = kora.Souls.Where(s => s.Party.Here).ToDictionary(s => s.Id, s => s.At);
        kora.Step(Dt, Door, 1050);
        foreach (var (id, at) in before)
            Assert.True(kora.Souls[id].Party.Here && Vector2.Distance(kora.Souls[id].At, at) < .1f);
        int arrivals = 0;
        for (int tick = 0; tick < 300; tick++)
        {
            kora.Step(Dt, Door, 1050);
            foreach (var s in kora.Souls)
            {
                if (!s.Party.Here || !before.TryAdd(s.Id, s.At)) continue;
                Assert.Equal(Stage.Come, s.Party.Stage);
                Assert.True(BoudhaPlan.OnLane(s.At.X, s.At.Y, 0));
                Assert.False(kora.Seen(s.At));
                arrivals++;
            }
        }
        Assert.True(arrivals > 0);
    }

    [Fact]
    public void NobodyComesOrGoesBeforeThePlayersEyes()
    {
        // Down the southern lane, where most would come from, and then by the northern one.
        foreach (var eye in new Vector2[] { new(-1, 54), new(1.5f, -70) })
        {
            var kora = new Kora(9);
            HashSet<int>? was = null;
            int came = 0, went = 0;
            for (int t = 0; t < 420 * 60; t++)
            {
                // The square empties in the evening, and fills at dawn.
                float minute = t < 210 * 60 ? 20 * 60 + t * Dt / 5 : 4.4f * 60 + t * Dt / 5;
                if (t == 210 * 60) was = null;
                kora.Step(Dt, eye, minute);
                var here = kora.Souls.Where(s => s.Party.Here).Select(s => s.Id).ToHashSet();
                if (was is not null)
                {
                    foreach (int id in here.Except(was)) { came++; Assert.False(kora.Seen(kora.Souls[id].At), $"came at {kora.Souls[id].At}"); }
                    foreach (int id in was.Except(here)) { went++; Assert.False(kora.Seen(kora.Souls[id].At), $"went at {kora.Souls[id].At}"); }
                }
                was = here;
            }
            Assert.True(came > 8 && went > 8, $"{came} came, {went} went");
        }
    }

    [Theory]
    [InlineData(51.8f, 31)]
    [InlineData(53.4f, 32)]
    public void TheyGoRoundSomebodyWhoStandsInTheWay(float out_, int seed)
    {
        var walk = new Among(new Kora(seed), 17.5f, new(-out_ * .6f, out_ * .8f));
        var passed = new HashSet<int>();
        for (int i = 0; i < 90 * 60; i++)
        {
            walk.Go(default, 0);
            foreach (var s in walk.Near) if (Vector2.Dot(s.At - walk.At, Kora.Onward(walk.At)) > 1.2f) passed.Add(s.Id);
        }
        output.WriteLine($"{passed.Count} went by, the nearest {walk.Worst * 1000:0} mm off, moved {walk.Moved * 1000:0} mm, longest halt {walk.Halt:0.0} s");
        Assert.True(passed.Count > 12, $"only {passed.Count} went by");
        Assert.True(walk.Worst > -.004f, $"in each other by {-walk.Worst * 1000:0} mm");
        Assert.True(walk.Moved < .02f, $"moved the one who stands by {walk.Moved:0.00} m");
        Assert.True(walk.Halt < 3, $"somebody stood before them for {walk.Halt:0.0} s");
    }

    [Theory]
    [InlineData(true, 41)]
    [InlineData(false, 42)]
    public void ThePlayerCrossesTheStream(bool against, int seed)
    {
        var walk = new Among(new Kora(seed), 17.5f, new(0, 52.6f));
        float far = 0;
        for (int i = 0; i < 40 * 60; i++)
        {
            var way = Kora.Onward(walk.At) * (against ? -1 : 1) + walk.At / walk.At.Length() * Math.Clamp((52.6f - walk.At.Length()) * .5f, -.5f, .5f);
            var last = walk.At;
            walk.Go(Vector2.Normalize(way), 2.55f);
            far += (walk.At - last).Length();
        }
        output.WriteLine($"{far:0} m in 40 s, nearest {walk.Worst * 1000:0} mm, {walk.Reacted} reacted; {walk.Whom}");
        Assert.True(far > 62, $"only {far:0} m in 40 s");
        Assert.True(walk.Worst > -.006f, $"in each other by {-walk.Worst * 1000:0} mm");
    }

    [Fact]
    public void AStepCostsLittle()
    {
        var kora = new Kora(3);
        for (int i = 0; i < 300; i++) kora.Step(Dt, Door, 1050);
        var time = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 1200; i++) kora.Step(Dt, Door, 1050);
        double each = time.Elapsed.TotalMilliseconds / 1200;
        output.WriteLine($"{each:0.000} ms");
        Assert.True(each < 1.2, $"{each:0.00} ms");
    }

    private static Body At(Soul s) => new(s.At, s.Yaw, s.Pass.Build);

    // Not in the wall, nor in a house or anything that stands there.
    private static void Clear(Soul s)
    {
        float off = BoudhaPlan.FromWall(s.At.X, s.At.Y), far = s.At.Length();
        string what = $"{s.Party.Caller} {s.Party.Stage} {s.Deed} at {s.At}";
        bool gate = s.At.Y < 0 && MathF.Abs(s.At.X) < BoudhaPlan.Gate - .15f;
        Assert.False(off is < .15f and > -BoudhaPlan.Thick - .15f && !gate, what + " is in the wall");
        Assert.False(far > BoudhaPlan.Fronts - .05f && !BoudhaPlan.OnLane(s.At.X, s.At.Y, -.12f) && s.Halt?.Reason != Reason.GreatWheel && !(s.Party.Stage == Stage.Round && far < BoudhaPlan.Fronts + .8f), what + " is in a house");
        if (off > .3f && far < BoudhaPlan.Fronts - .5f && s.Halt?.Reason != Reason.Bench && s.Sat == 0) Assert.True(Kora.Open(s.At, s.There ? -.02f : .1f) || BoudhaPlan.OnLane(s.At.X, s.At.Y, .4f), what + " is in something");
    }

    /// <summary>The player among them.</summary>
    private sealed class Among(Kora kora, float hour, Vector2 at) : IGround
    {
        internal readonly Press Press = new();
        internal readonly List<Soul> Near = [];
        internal Vector2 At = at;
        internal float Worst = 9, Moved, Halt;
        internal int Reacted;
        internal string Whom = "";
        private readonly List<Passer> _near = [];
        private readonly Dictionary<Soul, int> _seen = [];
        private Vector2 _velocity;
        private float _time, _yaw;

        internal void Go(Vector2 way, float speed)
        {
            foreach (var q in _near) q.About = false;
            Near.Clear();
            _near.Clear();
            kora.Near(At, Press.Outlook + .3f, Near);
            foreach (var s in Near)
            {
                kora.Tell(s);
                s.Pass.About = true;
                _near.Add(s.Pass);
            }
            if (way != default) _yaw = Body.Heading(way);
            Vector2 wish = way * speed, change = wish - _velocity;
            _velocity = change.Length() <= Dt * 22 ? wish : _velocity + Vector2.Normalize(change) * Dt * 22;
            _velocity = Press.Step(Dt, At, _yaw, wish, _velocity, _near, this);
            var to = Press.Kept(At, At + _velocity * Dt, _near);
            Moved += (to - At).Length();
            (_velocity, At) = ((to - At) / Dt, to);
            // Whoever has been walked into all the same is let go of, as the city does it (Passage.Settle).
            foreach (var q in _near)
                if (new Body(At, _yaw + Press.Turn, Press.Build).From(q.Body) is var (deep, off, _) && deep < -.004f && q.Busy != Busy.Fixed) q.Off += off * deep;
            Press.Stands(At);
            kora.Step(Dt, At, hour * 60 + (_time += Dt) / 60, 0, Press, _near);
            var you = new Body(At, _yaw + Press.Turn, Press.Build);
            foreach (var s in Near)
            {
                kora.Tell(s);
                if (_time > 1.5f && you.From(s.Pass.Body).Gap is var gap && gap < Worst) (Worst, Whom) = (gap, $"{s.Party.Caller} {s.Party.Stage} {s.Deed} there {s.There} at {_time:0.00} s, going {s.Going}, {s.Pass.Busy}, off {s.Pass.Off}, {Press.Passing}");
                if (!s.There && (s.At - At).Length() < 1.5f) Halt = MathF.Max(Halt, s.Stuck);
                if (s.Pass.Reactions > _seen.GetValueOrDefault(s)) Reacted++;
                _seen[s] = s.Pass.Reactions;
            }
        }

        public float Clear(Vector2 from, Vector2 way, float far, float radius)
        {
            for (float s = .05f; s < far; s += .05f) if (!Kora.Open(from + way * s, radius)) return s - .05f;
            return far;
        }
    }
}
