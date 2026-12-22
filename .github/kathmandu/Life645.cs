using Godot;
using Everest.Core.Kathmandu;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

// Replaces City.Check.cs in the disposable Windows build only. Move the
// observer once per view. City advances the actors, clock and physics as usual.
public partial class City
{
    private async void CheckCity()
    {
        if (!_checking) return;

        static void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException(detail);
        }
        void Stand(Vector3 point, Vector3 target)
        {
            _feet.Velocity = Vector3.Zero;
            _feet.Position = point with { Y = _valley.Grade.Height(point) + .1f };
            _yaw = Mathf.Atan2(point.X - target.X, point.Z - target.Z);
            _pitch = -.14f;
            Toast = 0;
        }
        async Task Draw()
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        void Capture(string district, int frame, long ticks)
        {
            // Fixed 10 Hz rendering, six ordinary 60 Hz ticks per image interval.
            Require(Math.Abs(ticks - 6 * frame) <= 1, $"Unexpected pace at {district} {frame} ticks={ticks}");
            using var image = GetViewport().GetTexture().GetImage();
            var path = Path.Combine(_probe, $"{district}-{frame:D3}.jpg");
            if (image.SaveJpg(path, .88f) != Error.Ok) throw new IOException(path);
        }

        try
        {
            Require(Engine.PhysicsTicksPerSecond == 60 && Engine.TimeScale == 1, "Expected 60 Hz at 1x");
            await Draw();
            // The probe starts beyond the terminal. Use the same clearance as a returning visitor.
            Trip.Clear();
            _valley.GateDoor.QueueFree();
            Stand(Stupa + P(-2, 28.5f), Stupa + P(-2, 24));
            await Draw();
            var start = (long)Engine.GetPhysicsFrames();
            var first = _life.LifeSample();
            var initial = _life.CircuitPositions();
            float previous = first.Angle, travel = 0;
            for (int i = 0; i <= 40; i++)
            {
                if (i > 0) await Draw();
                var ticks = (long)Engine.GetPhysicsFrames() - start;
                var s = _life.LifeSample();
                Capture("boudha", i, ticks);
                float delta = previous - s.Angle;
                float arc = Mathf.Atan2(Mathf.Sin(delta), Mathf.Cos(delta)) * s.Radius;
                travel += arc;
                previous = s.Angle;
                GD.Print($"LIFE boudha {i} ticks={ticks} walkers={s.Pilgrims} radius={s.Radius:F3} clockwise_m={travel:F3}");
                var point = Stupa + P(Mathf.Sin(s.Angle), Mathf.Cos(s.Angle)) * s.Radius;
                Require(s.Pilgrims == 12 && Mathf.Abs(s.Radius - 24) < .35f, "Kora count or radius");
                point.Y = _valley.Grade.Height(point);
                Require(_camera.IsPositionInFrustum(point + Vector3.Up), "First walker out of view");
                Require(arc >= -.01f && arc < .3f, "Reversed or jumped around stupa");
            }
            Require(travel > 3.2f, "No sustained clockwise movement");
            var final = _life.CircuitPositions();
            Require(initial.Length == 12 && final.Length == 12, "Missing walker");
            for (int i = 0; i < 12; i++)
            {
                float arc = initial[i].SignedAngleTo(final[i], Vector3.Up) * -24;
                Require(arc is > 3.2f and < 4.6f && Math.Abs(final[i].Length() - 24) < .35f,
                    $"Walker {i} did not continue clockwise past the first arc, metres={arc}");
            }
            GD.Print("LIFE all 12 passed the first arc");

            var along = Ason.DirectionTo(Durbar);
            var side = along.Cross(Vector3.Up);
            var stall = Ason + along * 56.64f + side * 4.42f;
            Stand(stall - side * 6.5f, stall);
            await Draw();
            start = (long)Engine.GetPhysicsFrames();
            first = _life.LifeSample();
            int tradeFrame = -1;
            for (int i = 0; i <= 200; i++)
            {
                if (i > 0) await Draw();
                var ticks = (long)Engine.GetPhysicsFrames() - start;
                var s = _life.LifeSample();
                Capture("ason", i, ticks);
                if (i % 10 == 0)
                    GD.Print($"LIFE ason {i} ticks={ticks} visits={s.Visits} trades={s.Trades}");
                if (s.Trades <= first.Trades || tradeFrame >= 0) continue;
                tradeFrame = i;
                int present = _life.Participants(_camera);
                GD.Print($"LIFE trade {i} ticks={ticks} people={present} visits={s.Visits} trades={s.Trades}");
                Require(present >= 2, "Trade without visible participants at Ason");
            }
            Require(tradeFrame >= 0 && _life.LifeSample().Visits > first.Visits, "No completed trade and visit at Ason");
            Require(_life.MarketSupported(), "Market participants lost ground support");
            Require(_life.MarketComplete(), "Expected a sale, a delivery and departure after service");
            GD.Print("LIFE COMPLETE");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }
}

internal sealed partial class StreetLife
{
    internal Vector3[] CircuitPositions() => _near.Where(p => p.Person.Job == Trade.Pilgrim)
        .Select(p => p.Body.Position - Ground(Stupa)).ToArray();

    internal int Participants(Camera3D camera) => _near.Count(p =>
        p.Person.Job is Trade.Vendor or Trade.Buyer or Trade.Supplier &&
        p.Person.Visits > 0 && p.Body.Position.DistanceTo(Ground(Stall)) < 3 &&
        p.Body.IsVisibleInTree() && camera.IsPositionInFrustum(p.Body.Position + Vector3.Up));

    internal bool MarketSupported() => _near.Where(p => p.Person.Job is Trade.Vendor or Trade.Buyer or Trade.Supplier)
        .Count(p => p.Body.Position.DistanceTo(Ground(p.Body.Position)) < .002f) == 3;

    internal bool MarketComplete() => _trades == 2 && _day.Stock == 8 &&
        _near.Exists(p => p.Person.Job == Trade.Buyer && p.Person.Visits == 1 && p.Body.Position.DistanceTo(Ground(Stall)) > 3);

    internal (int Pilgrims, int Visits, int Trades, float Angle, float Radius) LifeSample()
    {
        int count = 0, visits = 0;
        Vector3 offset = default;
        foreach (var p in _near)
        {
            visits += p.Person.Visits;
            if (p.Person.Job == Trade.Pilgrim && count++ == 0) offset = p.Body.Position - Ground(Stupa);
        }
        return (count, visits, _trades, Mathf.Atan2(offset.X, offset.Z), offset.Length());
    }
}
