using Godot;
using PassingMode = Everest.Core.Kathmandu.Crowds.Passing;

namespace Everest.Kathmandu;

public partial class City
{
    private const float PushOff = .067f, Gravity = 14.8f;
    private float _jumpBuffer, _prepare, _progress, _upSpeed, _airTime, _recovery, _impact;
    private Vector3 _launch;
    private VaultPlan? _vault;
    private bool _airborne, _retreat;
    private StaticBody3D? _ignoredCar, _emergencyDeck;
    private const uint DeckLayer = 1u << 22;
    private bool FlightActive => _airborne || _prepare > 0;
    private bool CanJump => !Shechen.Site.Protected(Player) && Trip.Stowed && !Driving && !Loading && !AtDoor && !_turning &&
        _onWheels == 0 && _pets == null && _onFur == 0 && _low == 0 &&
        !GreetingRudi && !FlightActive && _ignoredCar == null;

    private void ResetFlight()
    {
        ReleaseHood();
        _airborne = _retreat = false;
        _jumpBuffer = _prepare = _progress = _recovery = _upSpeed = _airTime = 0;
        if (_traveller != null) _traveller.Air = default;
    }

    private void ReleaseHood()
    {
        if (_ignoredCar != null && IsInstanceValid(_ignoredCar)) _feet.RemoveCollisionExceptionWith(_ignoredCar);
        _ignoredCar = null;
        if (_emergencyDeck != null)
        {
            _feet.CollisionMask &= ~DeckLayer;
            _emergencyDeck.QueueFree();
            _emergencyDeck = null;
        }
        _vault = null;
    }

    private void Travel(float dt, Vector3 wish)
    {
        if (_emergencyDeck != null && BeyondCar()) ReleaseHood();
        _recovery = Mathf.Max(0, _recovery - dt);
        if (_jumpBuffer > 0 && CanJump && _feet.IsOnFloor())
        {
            _jumpBuffer = 0;
            _passage.Refresh();
            _launch = _feet.Velocity with { Y = 0 };
            float speed = _launch.Length();
            var direction = _launch.Normalized();
            bool forward = direction.Dot(Vector3.Forward.Rotated(Vector3.Up, _yaw)) > .78f &&
                direction.Dot(wish.Normalized()) > .85f;
            if (forward && TryVault(direction, speed, out var plan))
            {
                _vault = plan;
                _prepare = PushOff;
            }
            else if (_passage.Press.Passing == PassingMode.Free &&
                VaultCrowdClear(Player, Player + _launch * .59f, .59f) &&
                !_feet.TestMove(_feet.Transform, Vector3.Up * .28f))
                _prepare = PushOff;
        }
        _jumpBuffer = Mathf.Max(0, _jumpBuffer - dt);

        if (_prepare > 0)
        {
            // Keep moving through a running push-off. On a planned crossing the front
            // shoe braces on the take-off mark until the hips start travelling.
            if (_vault == null)
            {
                _passage.Walk(dt, _yaw, wish, EyeLead);
                _launch = _feet.Velocity with { Y = 0 };
            }
            else _passage.Rest(dt, _yaw);
            _prepare = Mathf.Max(0, _prepare - dt);
            if (_prepare == 0)
            {
                var end = _vault?.End ?? Player + _launch * .59f;
                if (!_feet.IsOnFloor() || !VaultCrowdClear(Player, end, _vault?.Duration ?? .59f) ||
                    (_vault is { } held && (!VaultSweep(held) || wish.Dot(_launch) < 0)))
                {
                    ResetFlight();
                    return;
                }
                _progress = _airTime = 0;
                _airborne = true;
                _retreat = false;
                _upSpeed = Mathf.Lerp(3.48f, 4.35f, Mathf.SmoothStep(.6f, 5.5f, _launch.Length()));
                if (_vault?.Hood is { } car)
                {
                    _ignoredCar = car;
                    _feet.AddCollisionExceptionWith(car);
                }
            }
        }
        else if (_vault is { } crossing) Cross(dt, crossing);
        else if (_airborne) Jump(dt, wish);
        else
        {
            _passage.Walk(dt, _yaw, wish, EyeLead);
            // A walk off a ledge also has a landing. The normal floor snap
            // deals with paving joints and the descending stair ramp.
            if (Trip.Stowed && !_feet.IsOnFloor() && _feet.Velocity.Y < -1)
            {
                _launch = _feet.Velocity with { Y = 0 };
                _airborne = true;
                _airTime = _progress = 0;
                _upSpeed = _feet.Velocity.Y;
            }
        }

        float wind = _prepare > 0 ? Mathf.SmoothStep(0, PushOff, PushOff - _prepare) : 0;
        float push = _airborne ? 1 - Mathf.SmoothStep(0, .09f, _airTime) : wind;
        float settle = .26f - _recovery;
        float dip = _impact * Mathf.SmoothStep(0, .065f, settle) * (1 - Mathf.SmoothStep(.065f, .26f, settle));
        _traveller.Air = new(_airborne, _vault, _progress, _airTime, _launch, .095f * push + dip);
    }

    private void Jump(float dt, Vector3 wish)
    {
        _airTime += dt;
        _upSpeed -= Gravity * dt;
        _progress = Mathf.Min(1, _airTime / Mathf.Lerp(.47f, .59f, Mathf.SmoothStep(.6f, 5.5f, _launch.Length())));
        // Retain take-off momentum but let the player trim a landing. Run the
        // horizontal part through the same people and wall constraints as walking.
        var carry = (_feet.Velocity with { Y = 0 }).MoveToward(wish, dt * 4.8f);
        _passage.Walk(dt, _yaw, carry, EyeLead, _upSpeed);
        if (_feet.IsOnCeiling()) _upSpeed = Mathf.Min(_upSpeed, 0);
        if (_feet.IsOnFloor() && _upSpeed < 0) Land(-_upSpeed);
    }

    private void Cross(float dt, VaultPlan plan)
    {
        _passage.Rest(dt, _yaw);
        // Two arrivals can close opposite ends while the middle remains clear.
        // A reversal or later change of direction never resets this budget.
        if (_airTime >= 2 * plan.Duration + dt)
        {
            Interrupt(plan);
            return;
        }
        bool forward = VaultCrowdClear(Player, plan.End, (1 - _progress) * plan.Duration, true);
        bool back = VaultCrowdClear(Player, plan.Start, _progress * plan.Duration, true);
        if (!forward) _retreat = true;
        else if (!back) _retreat = false;

        // A predicted route may have been cut off after push-off. Try the other side
        // before abandoning the arc. A blocking body is never a reason to skip a sample.
        for (int attempt = 0; attempt < 2; attempt++, _retreat = !_retreat)
        {
            if (_retreat ? !back : !forward) continue;
            float next = Mathf.MoveToward(_progress, _retreat ? 0 : 1, dt / plan.Duration);
            var to = plan.At(next);
            bool end = next is 0 or 1;
            if (end && !VaultLanding(to, _launch.Normalized().Cross(Vector3.Up), out _)) continue;
            var move = to - Player;
            if (!VaultCrowdClear(Player, to, dt, true)) continue;
            using var hit = _feet.MoveAndCollide(move, testOnly: true);
            if (hit != null && (!end || hit.GetNormal().Y < .96f || hit.GetRemainder().Length() > .013f)) continue;
            using var actual = _feet.MoveAndCollide(move);
            if ((actual != null && !end) || Player.DistanceTo(to) > .013f)
            {
                Interrupt(plan);
                return;
            }
            _airTime += dt;
            _progress = next;
            if (!end) return;
            var outSpeed = _retreat ? Vector3.Zero : _launch * (plan.Mantle ? .4f : .92f);
            _feet.Velocity = Vector3.Down * 2;
            _feet.MoveAndSlide();
            if (!_feet.IsOnFloor() || !BeyondCar())
            {
                Interrupt(plan);
                return;
            }
            _feet.Velocity = outSpeed;
            Land(3.25f + 1.8f * plan.Height);
            return;
        }
        Interrupt(plan);
    }

    private bool BeyondCar()
    {
        if (_ignoredCar == null || !IsInstanceValid(_ignoredCar)) return true;
        using var shape = new CapsuleShape3D { Height = StandingHeight, Radius = StandingRadius + .004f };
        using var query = new PhysicsShapeQueryParameters3D
        {
            Shape = shape, CollisionMask = Traffic, Transform = new(Basis.Identity, Player + Vector3.Up * CentreHeight)
        };
        var hits = GetWorld3D().DirectSpaceState.IntersectShape(query);
        foreach (var hit in hits)
            if (hit["collider"].AsGodotObject() == _ignoredCar) return false;
        return true;
    }

    private void Interrupt(VaultPlan plan)
    {
        // Return control in place, under gravity. Never reinstate a roof-high box
        // around the player. In a blocked crossing only, retain support on the hood
        // and keep the cabin solid until the capsule is clear of the original car.
        if (BeyondCar()) ReleaseHood();
        else if (plan.Hood is { } car)
        {
            var shell = car.GetNode<MeshInstance3D>("Body");
            var box = shell.Mesh.GetAabb();
            float nose = box.Position.Z;
            float depth = Mathf.Min(box.Size.Z, Mathf.Max(.9f, shell.ToLocal(Player).Z - nose + .35f));
            float surface = Mathf.Min(plan.Peak - .055f, Player.Y);
            var deck = new StaticBody3D { CollisionLayer = DeckLayer, CollisionMask = 0 };
            AddChild(deck);
            deck.GlobalTransform = new(new Basis(Vector3.Up, car.GlobalRotation.Y), car.GlobalPosition);
            var centre = deck.ToLocal(shell.ToGlobal(box.GetCenter()));
            float top = surface - deck.GlobalPosition.Y;
            deck.AddChild(new CollisionShape3D
            {
                Position = new(centre.X, top - .10f, nose + depth / 2),
                Shape = new BoxShape3D { Size = new(box.Size.X, .20f, depth) }
            });
            deck.AddChild(new CollisionShape3D
            {
                Position = new(centre.X, centre.Y, nose + (depth + box.Size.Z) / 2),
                Shape = new BoxShape3D { Size = new(box.Size.X, box.Size.Y, box.Size.Z - depth) }
            });
            _emergencyDeck = deck;
            _feet.CollisionMask |= DeckLayer;
        }
        _feet.Velocity = Vector3.Zero;
        _vault = null;
        _upSpeed = 0;
        _progress = 1;
    }

    private void Land(float speed)
    {
        if (_emergencyDeck == null || BeyondCar()) ReleaseHood();
        _airborne = _retreat = false;
        _recovery = .26f;
        _impact = Mathf.Lerp(.069f, .176f, Mathf.SmoothStep(3.5f, 6.3f, speed));
    }
}
