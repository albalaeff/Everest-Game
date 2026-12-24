using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    internal static readonly Vector3 CourtResident =
        StreetDetail.Centre + StreetDetail.Axis * 2.8f - StreetDetail.Across * 1.65f;
    private Walker _resident = null!, _courier = null!, _sweeper = null!;
    private Barrow _barrow = null!;
    private MeshInstance3D _broom = null!;
    private float _sweepTime;
    private bool _delivered;

    private static float Heading(Vector3 direction) => Mathf.Atan2(-direction.X, -direction.Z);

    // Keep authored appointments independent of the number of plots generated on
    // either side of the bend. The handcart has its own strip below the kerb.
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
        Person(At(49.64f, 4.33f), At(55.76f, 4.33f), Heading(MarketWay), 22, Trade.Buyer);
        _courier = Person(At(62, 3.08f), At(57.19f, 3.08f), Heading(-MarketWay), 29, Trade.Supplier);
        _barrow = new Barrow(_root, _grade, _courier.Body);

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

    private void MarketAction(Walker p, Vector3 viewer, float dt)
    {
        // Sample after the clip and breathing, once per tick. The walker's
        // planted feet and the economy remain under their original owners.
        if (p == _courier)
        {
            if (p.Person.Goal == Errand.Deliver && p.Person.Travelling) _delivered = false;
            _barrow.Follow(p.Body, !_delivered, viewer);
            p.Hands!.Push(_barrow.Handle(p.Body), p.Chat > 0, p.Standing, _delivered, dt);
        }
        else if (p == _sweeper)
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
