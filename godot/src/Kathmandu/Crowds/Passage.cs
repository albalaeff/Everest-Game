using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Crowds;
using Godot;
using static System.MathF;
using N2 = System.Numerics.Vector2;

namespace Everest.Kathmandu.Crowds;

/// <summary>A crowd that knows who of its people are near a place.</summary>
internal interface IThrong
{
    /// <summary>Everybody within some metres of a place, with where they stand and what they are at brought up to date.</summary>
    void Near(Vector3 at, float within, List<Passer> into);
}

/// <summary>The player's legs among people. The walls are the engine's, the people are not: they have no capsules for the
/// player to slide round, but bodies with shoulders (<see cref="Press"/>), and they answer.</summary>
internal sealed class Passage : IGround
{
    private const uint Walls = 1 | 4 | 8, Wheels = 8;
    // What the capsule keeps clear beyond the body, and how far off people are looked for.
    private const float Spare = .021f, Within = Press.Outlook + .3f;
    internal static float Radius => Build.Traveller.Across(0) + Spare;

    internal readonly Press Press = new();
    internal readonly List<IThrong> Throngs = [];
    private readonly CharacterBody3D _feet;
    private readonly CapsuleShape3D _capsule;
    private readonly float _wide;
    private readonly List<Passer> _near = [];
    private readonly CylinderShape3D _probe = new() { Height = 1.15f };
    private readonly PhysicsShapeQueryParameters3D _cast;
    private readonly PhysicsRayQueryParameters3D _ray;
    private PhysicsDirectSpaceState3D _space = null!;
    private float _floor;

    internal IReadOnlyList<Passer> People => _near;
    /// <summary>Those near enough to touch.</summary>
    internal readonly List<Passer> Beside = [];
    /// <summary>The player's body as it stands.</summary>
    internal Body You => Press.You with { At = Plan(_feet.Position) };
    /// <summary>How high the ground is somewhere, for looking past people on a slope.</summary>
    internal Func<Vector3, float>? Height;

    internal Passage(CharacterBody3D feet, CapsuleShape3D capsule)
    {
        (_feet, _capsule, _wide) = (feet, capsule, capsule.Radius);
        _cast = new() { Shape = _probe, CollisionMask = Walls, Margin = 0 };
        _ray = PhysicsRayQueryParameters3D.Create(Vector3.Zero, Vector3.Zero, Walls);
    }

    internal static N2 Plan(Vector3 p) => new(p.X, p.Z);
    /// <summary>So high above the ground there.</summary>
    internal Vector3 World(N2 p, float high)
    {
        var at = new Vector3(p.X, _floor, p.Y);
        return at with { Y = (Height?.Invoke(at) ?? _floor) + high };
    }

    /// <summary>One tick on foot, the way the keys say, with the eyes so far ahead of the spine. Returns how far it went on the plan.</summary>
    internal Vector3 Walk(float dt, float yaw, Vector3 wish, float eyes = .16f, float? vertical = null)
    {
        Press.Eyes = eyes;
        bool steep = !vertical.HasValue && _feet.IsOnFloor() && _feet.GetFloorNormal().Y is > .68f and < .985f;
        var velocity = vertical.HasValue ? Plan(wish) : GroundStride.Steer(Plan(_feet.Velocity), Plan(wish), dt);
        Look();
        var allowed = Press.Step(dt, Plan(_feet.Position), yaw + PI, Plan(wish), velocity, _near, this);
        allowed = Behind(Before(allowed, dt));
        Fit();
        var last = _feet.Position;
        // Pushing down at 2 m/s projects almost a metre per second downhill
        // on the east stair. Let floor snap hold the capsule against this ramp.
        _feet.Velocity = new(allowed.X, vertical ?? (steep ? -.025f : -2), allowed.Y);
        float snap = _feet.FloorSnapLength;
        bool constant = _feet.FloorConstantSpeed;
        if (steep) _feet.FloorConstantSpeed = true;
        if (vertical.HasValue) _feet.FloorSnapLength = 0;
        _feet.MoveAndSlide();
        if (steep) _feet.FloorConstantSpeed = constant;
        if (vertical.HasValue) _feet.FloorSnapLength = snap;
        // What the walls have turned aside must not end in somebody.
        if (Press.Kept(Plan(last), Plan(_feet.Position), _near) is var kept && kept != Plan(_feet.Position))
        {
            _feet.Position = new(kept.X, _feet.Position.Y, kept.Y);
            _feet.Velocity = new((kept.X - last.X) / dt, _feet.Velocity.Y, (kept.Y - last.Z) / dt);
        }
        Settle();
        Press.Stands(Plan(_feet.Position));
        return (_feet.Position - last) with { Y = 0 };
    }

    /// <summary>The player doesn't walk. People go back to what they were at, or round somebody who stands
    /// <paramref name="there"/>, busy with a car.</summary>
    internal void Rest(float dt, float? there = null)
    {
        Look();
        if (there is null) Press.Reset();
        if (_near.Count > 0) Press.Step(dt, there is null ? new(1e5f, 0) : Plan(_feet.Position), (there ?? 0) + PI, default, default, _near, this);
        _capsule.Radius = _wide;
    }

    internal void Refresh() => Look();

    private void Look()
    {
        _space = _feet.GetWorld3D().DirectSpaceState;
        _floor = _feet.Position.Y;
        foreach (var q in _near) q.About = false;
        _near.Clear();
        foreach (var throng in Throngs) throng.Near(_feet.Position, Within, _near);
        foreach (var q in _near) q.About = true;
        Beside.Clear();
        foreach (var q in _near) if ((q.Here - Plan(_feet.Position)).LengthSquared() < 1.1f) Beside.Add(q);
    }

    // After the walls had their say. Whoever has been walked into all the same is let go of.
    private void Settle()
    {
        var you = You;
        foreach (var q in _near)
        {
            var (gap, away, _) = you.From(q.Body);
            if (gap > -.004f || q.Busy == Busy.Fixed) continue;
            float by = -gap, room = Clear(q.Here, -away, by + .05f, q.Build.Deep);
            q.Off -= away * Min(by, room);
            if (room < by) _feet.MoveAndCollide(new Vector3(away.X, 0, away.Y) * Min(.02f, by - room));
        }
    }

    // Sideways the shoulder reaches further ahead than the capsule does.
    private N2 Before(N2 velocity, float dt)
    {
        float speed = velocity.Length(), more = Press.Build.Half * Abs(Sin(Press.Turn));
        if (speed < .05f || more < .03f) return velocity;
        float room = Clear(Plan(_feet.Position), velocity / speed, more + speed * dt + .02f, Press.Build.Deep) - more;
        return room >= speed * dt ? velocity : velocity * Max(0, room / (speed * dt));
    }

    // Behind a cart or a cow that goes on ahead the player falls in at its pace, a few centimetres off. The engine would stop them
    // dead at every touch, ten times a second.
    private N2 Behind(N2 velocity)
    {
        const float Off = .05f, Ease = .12f, Thin = .01f;
        float speed = velocity.Length();
        if (speed < .1f) return velocity;
        var way = velocity / speed;
        var ahead = new Vector3(way.X, 0, way.Y) * (Off + Thin + speed * Ease);
        (_probe.Radius, _cast.CollisionMask) = (_capsule.Radius - Thin, Wheels);
        (_cast.Transform, _cast.Motion) = (new(Basis.Identity, World(Plan(_feet.Position), .95f)), ahead);
        var free = _space.CastMotion(_cast);
        if (free[1] < 1)
        {
            _cast.Transform = _cast.Transform.Translated(ahead * free[1]);
            using var met = _space.GetRestInfo(_cast);
            if (met.Count > 0 && Plan(met["normal"].AsVector3()) is var away && away.Length() is > .1f and var level)
            {
                away /= level;
                float theirs = -N2.Dot(Plan(met["linear_velocity"].AsVector3()), away), square = -N2.Dot(way, away);
                float most = theirs + Max(0, (ahead.Length() * free[0] - Thin) * square - Off) / Ease;
                if (theirs > .05f && speed * square > most) velocity += away * (speed * square - most);
            }
        }
        _cast.CollisionMask = Walls;
        return velocity;
    }

    // The capsule is as narrow as the shoulders are turned, and wide again only where there is room for it.
    private void Fit()
    {
        float want = Min(_wide, Press.Build.Across(Press.Turn) + Spare);
        if (want > _capsule.Radius + .001f)
        {
            _probe.Radius = want;
            _cast.Transform = new(Basis.Identity, _feet.Position + Vector3.Up * .95f);
            bool shut = _space.IntersectShape(_cast, 1).Count > 0;
            if (shut) return;
            want = Min(want, _capsule.Radius + .01f);
        }
        if (Abs(want - _capsule.Radius) > .0005f) _capsule.Radius = want;
    }

    public float Clear(N2 from, N2 way, float far, float radius)
    {
        _probe.Radius = Max(.03f, radius);
        _cast.Transform = new(Basis.Identity, World(from, .95f));
        _cast.Motion = new Vector3(way.X, 0, way.Y) * far;
        float free = _space.CastMotion(_cast)[0] * far;
        if (free > 0) return free;
        // Already touching something, which may well be on the other side.
        _ray.From = World(from, .95f);
        _ray.To = _ray.From + new Vector3(way.X, 0, way.Y) * (far + radius);
        using var hit = _space.IntersectRay(_ray);
        return hit.Count == 0 ? far : Max(0, _ray.From.DistanceTo(hit["position"].AsVector3()) - radius - .01f);
    }
}
