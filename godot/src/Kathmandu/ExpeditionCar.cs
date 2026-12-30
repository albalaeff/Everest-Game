using System;
using Godot;
using Everest.Core.Kathmandu;

namespace Everest.Kathmandu;

/// <summary>Four independently sprung tyres. Body origin is the centre of mass, 67 cm above
/// the road at rest. Forces are applied at the patches, so braking and turns transfer load.</summary>
public partial class ExpeditionCar : RigidBody3D
{
    private readonly MeshInstance3D[] _wheels = new MeshInstance3D[4];
    private readonly PhysicsRayQueryParameters3D[] _rays = new PhysicsRayQueryParameters3D[4];
    private float _steer;
    private readonly ExpeditionHandling.RearSlip[] _rearSlip = new ExpeditionHandling.RearSlip[2];
    private readonly float[] _rotation = new float[4];
    internal float Rain { private get; set; }
    internal RoadContacts? Contacts { private get; set; }
    private ExpeditionBody _body = null!;
    private ExpeditionWipers _wipers = null!;
    private ExpeditionLights _lights = null!;
    internal Tailgate Hatch { get; private set; } = null!;
    internal DriverDoor Door => _body.Door;
    private bool _driving;
    private RoadGrade _grade = null!;
    public bool Driving
    {
        get => _driving;
        set
        {
            _driving = Running = value;
            if (!value) _lights?.Off();
        }
    }
    /// <summary>The engine runs: from the turn of the key, a moment before the driver drives.</summary>
    internal bool Running { get; set; }
    /// <summary>Stopped with the handbrake by a driver who is about to get out.</summary>
    internal bool Held { get; set; }
    internal Key CheckKey { get; set; }
    public float Speed => -LinearVelocity.Dot(GlobalBasis.Z);
    public float Rpm { get; private set; }
    internal bool Pulling { get; private set; }
    internal bool Braking { get; private set; }
    internal float SoundRpm { get; private set; }
    internal float GroundedShare { get; private set; }
    internal float LooseShare { get; private set; }
    internal Action<float>? Impact { private get; set; }
    private Vector3 _previousVelocity;
    public int Gear { get; private set; } = 1;
    private static readonly float[] Ratios = [3.78f, 2.18f, 1.53f, 1.12f, .85f, .68f];

    internal void Build(CityFleet fleet, RoadGrade grade, Action<ShaderMaterial> register)
    {
        _grade = grade;
        Mass = 1830;
        MaxContactsReported = 4;
        ContactMonitor = true;
        CollisionLayer = 4;
        CollisionMask = 1 | 2 | 8;
        CenterOfMassMode = CenterOfMassModeEnum.Custom;
        CenterOfMass = Vector3.Zero;
        Inertia = new(3200, 3550, 1030);
        ContinuousCd = true;
        CanSleep = false;
        LinearDampMode = DampMode.Replace;
        LinearDamp = 0;
        AngularDamp = .28f;
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(1.97f, .78f, 4.43f) }, Position = Vector3.Up * .015f });
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(1.79f, .86f, 2.99f) }, Position = new(0, .84f, .57f) });
        _body = new ExpeditionBody(this, fleet, register);
        (_wipers, Hatch) = (_body.Wipers, _body.Hatch);
        _lights = new ExpeditionLights(this, _body.Shell);
        BuildCabin();
        BuildCharm();
        for (int i = 0; i < 4; i++)
        {
            _wheels[i] = _body.Tyre(this, Tread(i, .67f));
            _rays[i] = PhysicsRayQueryParameters3D.Create(Vector3.Zero, Vector3.Down, 2);
        }
        Position = Streets.Car + Vector3.Up * .71f;
        Rotation = Vector3.Up * (Mathf.Pi / 2);
    }

    // Where a wheel is drawn, its centre so far under its spring's top.
    private static Vector3 Tread(int i, float travel) => Mount(i) with { X = i % 2 == 0 ? -ExpeditionBody.Track : ExpeditionBody.Track, Y = .38f - travel };

    // The ones on the left are the others turned about.
    private static Basis Roll(int i, Basis steer, float angle) => steer * new Basis(Vector3.Right, angle) * FleetKind.Facing(Mount(i));

    private static Vector3 Mount(int i) => new(i % 2 == 0 ? -.907f : .907f, 0, i < 2 ? -1.39f : 1.39f);

    public void Recover()
    {
        Vector3 p = Position;
        p.Y = 0;
        Street best = Streets.Roads[0];
        foreach (var r in Streets.Roads) if (r.Distance(p) < best.Distance(p)) best = r;
        var forward = best.Dir.Dot(-Basis.Z) < 0 ? -best.Dir : best.Dir;
        GlobalTransform = _grade.AxlePose(best.Nearest(p), forward).Translated(Vector3.Up * .83f);
        LinearVelocity = AngularVelocity = Vector3.Zero;
        _previousVelocity = Vector3.Zero;
        Array.Clear(_rearSlip);
        ResetCharm();
        ResetPhysicsInterpolation();
    }

    internal void ToggleLights() => _lights.Toggle();
    internal void Shine(NightLights lights) => lights.Glares(_body.Heads, _body.Tails, Transform, _lights.Level, _lights.Stopping);

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        bool Down(Key k) => Driving && !Held && (CheckKey == k || Input.IsPhysicalKeyPressed(k));
        int pedal = (Down(Key.W) ? 1 : 0) - (Down(Key.S) ? 1 : 0);
        int turn = (Down(Key.A) ? 1 : 0) - (Down(Key.D) ? 1 : 0);
        float speed = Speed, v = MathF.Abs(speed);
        // The tyres use rays. Only a physical chassis contact with a sudden
        // change of velocity can knock the bodywork, never a service stop.
        if (Driving && GetContactCount() > 0)
        {
            float change = _previousVelocity.DistanceTo(LinearVelocity);
            if (change > 1.1f + 12 * dt) Impact?.Invoke(change);
        }
        _previousVelocity = LinearVelocity;
        _steer = ExpeditionHandling.Steer(_steer, turn, v, dt);
        bool braking = pedal * speed < -.4f;
        bool handbrake = Down(Key.Space);
        bool park = !Driving || Held || handbrake;
        _wipers.Step(dt, Driving, _cabin.Visible, Rain);
        _lights.Step(dt, Driving && (braking || park));
        _body.Pass(speed * dt);
        float rpm = v * Ratios[Gear - 1] * 97;
        if (rpm > 4600 && Gear < Ratios.Length) Gear++;
        else if (rpm < 1900 && Gear > 1) Gear--;
        float ratio = pedal < 0 ? 3.5f : Ratios[Gear - 1];
        Rpm = Mathf.Lerp(Rpm, Math.Max(820 + Math.Abs(pedal) * 560, v * ratio * 97), Math.Min(1, dt * 10));
        StepCharm(dt);
        TurnWheel();
        if (_cabin.Visible) Instruments();
        float torque = 270 - 85 * Mathf.Pow((Rpm - 3100) / 3000, 2);
        float drive = braking || park || Rpm > 5500 || (pedal < 0 && speed < -8) ? 0 : pedal * torque * ratio * 3.85f * .88f / .38f;
        // Braking with S selects the reverse ratio for the drivetrain calculation.
        // Hear the engaged forward gear until actual travel changes direction.
        Pulling = drive != 0;
        Braking = Driving && (braking || park);
        SoundRpm = Math.Max(Pulling ? 1380 : 820, v * (speed < 0 ? 3.5f : Ratios[Gear - 1]) * 97);
        GroundedShare = LooseShare = 0;
        var space = GetWorld3D().DirectSpaceState;
        var basis = GlobalBasis;
        for (int i = 0; i < 4; i++)
        {
            var mount = Mount(i);
            var ray = _rays[i];
            ray.From = GlobalPosition + basis * mount;
            ray.To = ray.From - basis.Y * .88f;
            var hit = RoadGrade.Contact(space, ray);
            float angle = i < 2 ? Mathf.Atan2(2.78f * Mathf.Tan(_steer), 2.78f + mount.X * Mathf.Tan(_steer)) : 0;
            float travel = hit.Count == 0 ? .88f : ray.From.DistanceTo(hit["position"].AsVector3());
            _wheels[i].Position = Tread(i, travel);
            var yaw = new Basis(Vector3.Up, angle);
            if (hit.Count == 0)
            {
                if (i >= 2) _rearSlip[i - 2] = default;
                _wheels[i].Basis = Roll(i, yaw, _rotation[i]);
                continue;
            }
            var normal = hit["normal"].AsVector3();
            var contact = hit["position"].AsVector3();
            var point = contact - GlobalPosition;
            // Sample each tyre separately when straddling a soft shoulder. The
            // ray already follows the actual rut, so never add a second impulse.
            var surface = RoadSurface.At(contact);
            float grip = surface.Grip(Rain);
            var velocity = LinearVelocity + AngularVelocity.Cross(point);
            float load = Mathf.Clamp((.79f - travel) * 37400 - velocity.Dot(normal) * 4520, 0, 18000);
            var forward = (-basis.Z).Rotated(basis.Y, angle).Slide(normal).Normalized();
            var right = forward.Cross(normal);
            // The outside hub travels farther through a turn. Exclude sideways slip.
            _rotation[i] = Mathf.Wrap(_rotation[i] - velocity.Dot(forward) * dt / .38f, -Mathf.Pi, Mathf.Pi);
            _wheels[i].Basis = Roll(i, yaw, _rotation[i]);
            float brake = park && i >= 2 ? 1 : braking
                ? ExpeditionHandling.ServiceBrake(i >= 2, load, grip, _steer)
                : pedal == 0 ? .054f : 0;
            bool loose = surface.Kind is GroundKind.Dirt or GroundKind.Soil;
            float traction = i < 2 ? grip : _rearSlip[i - 2].Apply(grip,
                handbrake && loose && load > 0, speed, _steer, dt);
            var force = Tyre.Forces(load, velocity.Dot(forward), velocity.Dot(right), drive * .25f, brake, traction);
            var shear = forward * (float)force.Along + right * (float)force.Across;
            if (park && velocity.LengthSquared() < .04f && normal.Y is > .9f and < 1f)
            {
                // Slip-based braking alone needs downhill motion to develop force.
                // At rest on the grade, balance the horizontal push of each spring
                // with static friction in the contact plane, within the same grip limit.
                var hold = (Vector3.Up / normal.Y - normal) * load;
                shear = (shear + hold).LimitLength(traction * load);
            }
            ApplyForce(normal * load + shear, point);
            if (Driving && load > 0)
            {
                GroundedShare += .25f;
                if (loose || surface.Kind == GroundKind.Gravel) LooseShare += .25f;
                Contacts?.Tyre(contact, velocity.Slide(normal), right * Math.Sign(mount.X), surface, Rain, dt);
            }
        }
        ApplyCentralForce(-LinearVelocity * LinearVelocity.Length() * .61f);
    }
}
