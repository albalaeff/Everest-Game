using System;
using System.Linq;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    internal static readonly Vector3 CourtResident =
        StreetDetail.Centre + StreetDetail.Axis * 2.8f - StreetDetail.Across * 1.65f;
    private Walker _resident = null!, _courier = null!, _sweeper = null!;
    private MeshInstance3D _broom = null!;
    private float _sweepTime;
    /// <summary>The bazaar's people, among whom Hari pulls his cart (Asan/Haulers.cs).</summary>
    internal Asan.Crowd? Bazaar;
    private bool _attended, _expected, _paid;

    private static float Heading(Vector3 direction) => Mathf.Atan2(-direction.X, -direction.Z);

    // Keep authored appointments independent of the number of plots generated on
    // either side of the bend.
    private void MarketPeople()
    {
        Vector3 At(float station, float across) => Valley.Market(station, across);
        Walker Stop(Vector3 at, Vector3 facing, string name)
        {
            var p = Person(at, at, Heading(facing), NextStyle(at), Trade.Neighbour);
            p.Place = name;
            p.Facing = facing;
            return p;
        }

        Person(Stall, Stall, Heading(MarketSide), 19, Trade.Vendor);
        Person(At(49.64f, 4.33f), Browsing, Heading(MarketWay), 22, Trade.Buyer);
        _courier = Person(At(62, 3.08f), At(57.19f, 3.08f), Heading(-MarketWay), 29, Trade.Supplier);

        _sweeper = Stop(At(45.2f, -4.42f), MarketWay, "the cloth stalls");
        _broom = MarketPose.Broom(_sweeper.Body);
        // Both neighbours stand on the lower brick floor, clear of the steps,
        // projecting screens and the ramp at the opposite end of the courtyard.
        _resident = Stop(CourtResident, -MarketWay, "the lattice window");
        Stop(CourtResident - MarketWay * 1.38f - MarketSide * .32f, MarketWay, "the courtyard");
    }

    // Asan's own crowd (Asan/Crowd.cs) fills the square and its lanes. Take out the walkers whose
    // footways ran where its houses now stand, after every seeded choice has been drawn.
    private void LeaveAsan()
    {
        for (int i = _people.Count - 1; i >= 0; i--)
        {
            var p = _people[i];
            bool inside = false;
            for (int k = 0; k <= 6; k++) inside |= Asan.Plan.Paving(p.A.Lerp(p.B, k / 6f)) < 3;
            if (!inside || p.Person.Job == Trade.Keeper) continue;
            _people.RemoveAt(i);
            p.Body.QueueFree();
        }
    }


    internal bool GreetResident(Vector3 viewer, float yaw)
    {
        var offset = (_resident.Body.Position - viewer) with { Y = 0 };
        if (!_resident.Body.Visible || offset.LengthSquared() > 2.7f * 2.7f ||
            offset.Normalized().Dot(Vector3.Forward.Rotated(Vector3.Up, yaw)) < .72f ||
            !Clear(_resident, viewer)) return false;
        _resident.Look = viewer;
        _resident.Chat = 4;
        _resident.Cooldown = 22;
        _resident.Person.Greet();
        return true;
    }

    // Hari walks and works with the bazaar's people, who know how to make way for his cart. When he is due,
    // what Mira pays him and what he says to a passer-by are settled here. False while he is out of town.
    private bool Courier(float dt, Vector3 viewer)
    {
        var p = _courier;
        if (Bazaar is not { Open: true } bazaar) return false;
        bool near = viewer.DistanceSquaredTo(Ground(Stall)) < (_attended ? 73 * 73 : 65 * 65);
        if (near && p.Person.Plan(_day))
        {
            // His meals and his rest are not taken in the lane.
            if (p.Person.Goal != Errand.Deliver) p.Person.Finish(_day, true);
            else if (bazaar.Send(!_attended)) _expected = true;
            else p.Person.Finish(_day, false);
        }
        _attended = near;
        var (doing, at, yaw, served) = bazaar.Hari;
        p.Chat = Math.Max(0, p.Chat - dt);
        p.Cooldown = Math.Max(0, p.Cooldown - dt);
        p.Body.Position = Ground(at);
        p.Body.Rotation = Vector3.Up * (yaw + Mathf.Pi);
        if (_expected && doing == Asan.Crowd.Turn.Handing) Exchange(p);
        else if (_expected && doing is Asan.Crowd.Turn.Away or Asan.Crowd.Turn.Going) p.Person.Finish(_day, false);
        _expected &= p.Person.Travelling;
        if (_paid && served)
        {
            _paid = false;
            _tray!.Show(_day.Stock);
        }
        return doing != Asan.Crowd.Turn.Away && viewer.DistanceSquaredTo(p.Body.Position) < 73 * 73;
    }

    private void MarketAction(Walker p, Vector3 viewer, float dt)
    {
        // Sample after the clip and breathing, once per tick. The walker's
        // planted feet and the economy remain under their original owners.
        if (p == _sweeper)
        {
            bool open = !_day.Bandh && _day.Minute is >= 330 and < 600;
            bool sweep = open && p.Chat <= 0 && viewer.DistanceSquaredTo(p.Body.Position) > 1.65f;
            if (sweep) _sweepTime += dt;
            p.Hands!.Sweep(_broom, _sweepTime, sweep, _grade, p.Body, dt);
        }
        else if (p.ByWall)
        {
            // Off the wheels while they stand and talk, and past the way in.
            var palm = _stupa.Feel(p.Body.Position, .3f);
            bool on = p.Speed > .3f && _stupa.Beside(p.Body.Position).Off < .8f && (palm.Wheel >= 0 || _stupa.Feel(p.Body.Position, .75f).Wheel >= 0 || _stupa.Feel(p.Body.Position, 0).Wheel >= 0);
            if (p.Hands!.Turn(p.Body, palm, on, dt)) _stupa.Brush(palm, p.Speed);
        }
        else if (p == _resident)
        {
            p.Hands!.Explain(p.Chat, _time, dt);
        }
        else if (p == _vendor)
        {
            bool selling = p.Person.Goal is Errand.Prepare or Errand.Sell;
            p.Hands!.Serve(_tray!, p.Body, _guest?.Person.Job == Trade.Buyer ? p.Chat : 0,
                selling && _day.Stock > 0, dt);
        }
        else if (p.Standing && p.Person.Job is Trade.Visitor or Trade.Buyer &&
            p.Work.DistanceSquaredTo(Ason) < 70 * 70 && p.Body.Position.DistanceSquaredTo(Ground(p.Work)) < .26f)
        {
            // Different shoppers inspect the nearest bolt, look up to compare
            // the next shelf and turn to a companion before walking on.
            p.Attention = Mathf.MoveToward(p.Attention, p.Chat > 0 ? 1 : 0, dt * 2);
            p.Expression!.Attend(_time, p.Body.ToLocal(p.Look), p.Attention);
            p.Hands?.Compare(p.Person.Id, p.Chat, dt);
        }
    }
}
