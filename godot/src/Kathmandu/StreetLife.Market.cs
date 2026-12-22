using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    internal static readonly Vector3 CourtResident =
        StreetDetail.Centre + StreetDetail.Axis * 2.8f - StreetDetail.Across * 1.65f;
    private Walker _resident = null!, _courier = null!, _sweeper = null!;
    private Walker _passing = null!, _flowerSeller = null!, _clothSeller = null!, _grainSeller = null!;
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

        // Visits end facing the displays, followed by a walk back along the same
        // clear footway. Keep the delivery doorway at 28.7 and the passage free.
        void Browse(float from, float to, string goods)
        {
            var a = At(from, -4.36f);
            var b = At(to, -4.36f);
            var p = Person(a, b, Heading(a.DirectionTo(b)), NextStyle(a), Trade.Visitor);
            p.Body.Position = Ground(a);
            p.Work = b;
            p.Facing = -MarketSide;
            p.Place = goods;
            p.Awning = Vector3.Zero;
        }
        Browse(21.3f, 14.2f, "the flower seller");
        Browse(32.4f, 42.8f, "the lengths of cloth");
        Browse(24.2f, 26.9f, "the carved bay");
        _flowerSeller = Stop(At(12.86f, -4.43f), MarketWay, "the flower baskets");
        _clothSeller = Stop(At(44.06f, -4.43f), -MarketWay, "the cloth stalls");
        _sweeper = Stop(At(45.2f, -4.42f), MarketWay, "the cloth stalls");
        _broom = MarketPose.Broom(_sweeper.Body);
        // Keep a through route in both directions. The innermost walker steps
        // out to pass Hari, then eases back to the edge of the lane.
        Walker Through(float from, float to, float offset)
        {
            var a = At(from, offset);
            var b = At(to, offset);
            var p = Person(a, b, Heading(a.DirectionTo(b)), NextStyle(a), Trade.Runner);
            p.Body.Position = Ground(a);
            p.Place = "the market junction";
            return p;
        }
        _passing = Through(51, 63, 2.34f);
        Through(47, 10, 2.32f);
        Through(10, 36, -2.29f);
        Through(60, 39, -2.24f);
        Through(12, 18, 3.92f);
        Through(19, 10, -3.27f);

        // Both neighbours stand on the lower brick floor, clear of the steps,
        // projecting screens and the ramp at the opposite end of the courtyard.
        _resident = Stop(CourtResident, -MarketWay, "the lattice window");
        Stop(CourtResident - MarketWay * 1.38f - MarketSide * .32f, MarketWay, "the courtyard");

        // One side of each counter serves the queue. Visitors approaching
        // from the Ratna footway need never step into the turning traffic.
        Stop(Ason + P(5.08f,-9.17f),Vector3.Back,"the spice bags");
        _grainSeller = Stop(Ason + P(11.42f,5.02f),Vector3.Left,"the grain counter");
        Stop(Ason + P(-9.57f,.96f),Vector3.Forward,"the dried chillies");
        var customer = Person(Ason + P(7.46f,5.1f),Ason + P(10.27f,5.1f),Heading(Vector3.Right),
            NextStyle(Ason),Trade.Visitor);
        customer.Work = customer.B;
        customer.Facing = Vector3.Back;
        customer.Place = "the grain counter";
        customer.Awning = Vector3.Zero;
        Stop(Ason + P(5.05f,-7.96f),Vector3.Forward,"the spice bags");
    }

    private Vector3 PassCart(Vector3 here, Vector3 target)
    {
        float distance = Mathf.Abs((_courier.Body.Position - here).Dot(MarketWay));
        float clear = _courier.Body.Visible ? 1 - Mathf.SmoothStep(2, 4.3f, distance) : 0;
        float cross = (target - here).Dot(MarketSide) - .81f * clear;
        float along = (target - here).Dot(MarketWay);
        return MarketWay * Mathf.Clamp(along, -1.6f, 1.6f) + MarketSide * cross;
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
