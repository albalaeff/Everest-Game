using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

// A detour for a pedestrian already walking past a shop. Their appointment,
// pavement and wardrobe survive the visit. A visit never touches either till.
internal sealed partial class StreetLife
{
    private readonly Dictionary<Walker, Node3D> _doors = [];
    private readonly Dictionary<Walker, ShopVisit> _shopping = [];
    private readonly Dictionary<Walker, Walker> _serving = [];
    private readonly Dictionary<Walker, float> _nextShop = [];

    private void RememberDoors()
    {
        foreach (var p in _people)
        {
            if (p.Person.Job != Trade.Keeper || p.Hawks) continue;
            if (p.Room is { } room) _doors.Add(p, room);
            else
                for (int i = 0; i < Streets.Shops.Length; i++)
                {
                    if (_root.GetNodeOrNull<Node3D>($"ShopRoom{i}") is not { } store) continue;
                    var at = store.ToLocal(p.Body.Position);
                    if (Abs(at.X - 1.02f) < .01f && Abs(at.Z + 6.66f) < .01f) _doors.Add(p, store);
                }
        }
    }

    // Reserve just one clear route. The side opposite a table or dining bench
    // may also be occupied by a fitted workstation, so test both before turning.
    private bool ConsiderShop(Walker p)
    {
        if (p.Person.Job is not (Trade.Neighbour or Trade.Visitor) || p.Shape is null ||
            (!p.Person.Travelling && !p.Leaving) || p.A == p.B || p.Sheltering || p.Chat > 0 || p.Over is { Away: true } ||
            p == _curbWalker || _day.Bandh || _day.Minute is < 360 or >= 1320 ||
            _nextShop.GetValueOrDefault(p) > _time) return false;
        foreach (var keeper in _near)
        {
            if (!_doors.TryGetValue(keeper, out var room) || _serving.ContainsKey(keeper)
                || p.Body.Position.DistanceSquaredTo(room.Position) > 5) continue;
            var at = room.ToLocal(p.Body.Position);
            if (Abs(at.X) > 1.1f || at.Z is < .65f or > 1.75f || Abs(at.Y) > .16f
                || !room.Call("admitting").AsBool()) continue;
            var player = room.ToLocal(_seen);
            if (Abs(player.X) < 2.5f && player.Z is > -8 and < 2.45f) continue;
            _nextShop[p] = _time + 4;
            var entry = room.ToGlobal(new Vector3(.06f, 0, .87f));
            var aisle = room.ToGlobal(new Vector3(.06f, 0, -3.56f));
            using var shape = new CapsuleShape3D { Height = 1.8f, Radius = .41f };
            using var test = new PhysicsShapeQueryParameters3D { Shape = shape, CollisionMask = 1 | 4 | 8 | 32 };
            var space = p.Body.GetWorld3D().DirectSpaceState;
            bool ClearPath(Vector3 a, Vector3 b)
            {
                test.Transform = new(Basis.Identity, a + Vector3.Up * .93f);
                test.Motion = b - a;
                return space.IntersectShape(test, 1).Count == 0 && space.CastMotion(test)[0] >= .999f;
            }
            if (!ClearPath(p.Body.Position, entry) || !ClearPath(entry, aisle)) continue;
            int preferred = p.Person.Id % 2 == 0 ? -1 : 1;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                int side = attempt == 0 ? preferred : -preferred;
                var stop = room.ToGlobal(new Vector3(side * 1.055f, 0, -4.48f));
                if (ClearPath(aisle, stop))
                {
                    _shopping.Add(p, new(room, keeper, entry, aisle, stop));
                    _serving.Add(keeper, p);
                    room.Call("customer_inside", true);
                    p.Nook = null;
                    p.Cooldown = Max(25, p.Cooldown);
                    p.Stuck = p.Dodge = p.Aside = 0;
                    return true;
                }
            }
        }
        return false;
    }

    private void FinishVisit(Walker p, bool unseen = false)
    {
        if (!_shopping.Remove(p, out var visit)) return;
        _serving.Remove(visit.Keeper);
        visit.Room.Call("customer_inside", false);
        _nextShop[p] = _time + 66 + p.Person.Id % 23;
        if (unseen) p.Body.Position = Ground(visit.Entry);
        p.Shape!.Sheltered = false;
        p.Shape.Minds = null;
        p.Think = 0;
    }

    private sealed class ShopVisit(Node3D room, Walker keeper, Vector3 entry, Vector3 aisle, Vector3 stop)
    {
        internal readonly Node3D Room = room;
        internal readonly Walker Keeper = keeper;
        internal readonly Vector3 Entry = entry;
        private enum Leg { Approach, Enter, ApproachDisplay, Browse, Return, Leave }
        private Leg _leg;
        private float _looking, _wait;
        private int _passSide;
        internal bool Browsing => _leg == Leg.Browse;
        internal Vector3 Focus => _looking > 1.4f ? Keeper.Here + Vector3.Up * 1.55f
            : stop + Room.Basis.X * Sign((stop - aisle).Dot(Room.Basis.X)) * .8f + Vector3.Up * 1.08f;

        internal void Step(StreetLife life, Walker p, float dt)
        {
            var body = p.Body;
            var here = Room.ToLocal(body.Position);
            if (_leg == Leg.Leave && here.Z > .68f)
            {
                life.FinishVisit(p);
                return;
            }
            if (_leg < Leg.Browse && !Room.Call("admitting").AsBool())
            {
                if (here.Z > .68f) { life.FinishVisit(p); return; }
                _leg = _leg == Leg.ApproachDisplay ? Leg.Return : Leg.Leave;
            }
            if (Browsing)
            {
                StandAt(Focus);
                _looking += dt;
                if (_looking >= 3.8f + p.Person.Id % 5 * .55f || !Room.Call("admitting").AsBool())
                    _leg = Leg.Return;
                return;
            }
            var to = _leg switch
            {
                Leg.Approach or Leg.Leave => Entry,
                Leg.Enter or Leg.Return => aisle,
                _ => stop
            };
            // Leave on the clear side if someone is standing on the centre
            // line. Keep that side until both shoulders have passed.
            if (_leg >= Leg.Return)
            {
                var player = Room.ToLocal(life._seen);
                if (Abs(player.X) < .65f && player.Z - here.Z is > -.38f and < 1.55f)
                {
                    if (_leg == Leg.Return && here.Z > -3.6f) _leg = Leg.Leave;
                    // Choose the free side before advancing. A person already
                    // browsing on our side must not pin us to the same half.
                    if (_passSide == 0 || player.X * _passSide > .16f)
                        _passSide = Abs(player.X) > .08f ? -Sign(player.X) : here.X < 0 ? -1 : 1;
                    // The island edge is .855 m from centre (.755 m at the
                    // window). Leave room for the .24 m capsule and the turn
                    // around the corner, even after the player is behind us.
                    float side = _passSide * (here.Z < -1.7f ? .55f : .46f);
                    float ahead = Abs(here.X - side) < .13f ? .45f : .04f;
                    to = Room.ToGlobal(new Vector3(side, 0, here.Z + ahead));
                }
                else
                {
                    if (_passSide != 0 && here.Z > -3.6f) { _leg = Leg.Leave; to = Entry; }
                    _passSide = 0;
                }
            }
            var delta = (to - body.Position) with { Y = 0 };
            float left = delta.Length();
            if (left < .09f)
            {
                if (_leg == Leg.Leave) life.FinishVisit(p);
                else _leg++;
                return;
            }
            var towards = delta / left;
            FaceToward(p, towards, dt);
            float align = Max(0, -body.Basis.Z.Dot(towards));
            float pace = (.96f + p.Person.Id % 4 * .055f) * align * align;
            Vector3 drift = default;
            if (p.Pass is { About: true } pass)
            {
                pass.Errand = Crowds.Passage.Plan(towards * pace);
                if (_passSide == 0)
                {
                    pace *= pass.Pace;
                    drift = new(pass.Drift.X, 0, pass.Drift.Y);
                }
            }
            p.Speed = Mathf.MoveToward(p.Speed, Min(pace, .14f + left * 2.2f), dt * 3.4f);
            var by = life.Beside(p, towards * Min(left, dt * p.Speed) + drift * dt);
            // Wait for crossing feet, dogs and people on the pavement. Never
            // squeeze past an obstruction at the jamb or step through the glass.
            // Compare speed rather than frame displacement. After a standing
            // turn the first accelerating step at 60 Hz is less than 1 mm.
            if (align < .3f || by.LengthSquared() < dt * dt * .000001f ||
                body.TestMove(body.Transform, by.Normalized() * Max(.08f, by.Length())))
            {
                StandAt(to);
                if ((_wait += dt) > 2 && _leg < Leg.Browse)
                {
                    if (_leg == Leg.Approach) life.FinishVisit(p);
                    else _leg = _leg == Leg.Enter ? Leg.Leave : Leg.Return;
                }
                return;
            }
            _wait = 0;
            body.Position = Supported(life, body.Position + by);
            p.Shape!.Sheltered = here.Z < 0;
            p.Going = by / dt;
            life.Stride(p, by.Length(), backing: false, covered: here.Z < 0);

            void StandAt(Vector3 at) => life.Stand(p, dt, (at - body.Position) with { Y = 0 }, coast: false);
        }

        // The doorway has a 1:8 bevel, then the slab replaces the street grade.
        private Vector3 Supported(StreetLife life, Vector3 at)
        {
            var local = Room.ToLocal(at);
            float floor = Room.Position.Y + .006f;
            if (local.Z <= 0) return at with { Y = floor };
            return at with { Y = Max(life._grade.Height(at), floor - .125f * local.Z) };
        }
    }
}
