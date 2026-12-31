using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Everest.Core;
using Everest.Core.Kathmandu;
using Everest.Core.Swayambhu;
using Everest.Core.Swayambhu.Monkeys;
using Everest.Interface;
using Everest.Kathmandu;
using Godot;
using N3 = System.Numerics.Vector3;

namespace Everest.Swayambhu;

/// <summary>Swayambhu, the Monkey Temple: the level's root. The visitor climbs the eastern stair, walks about the temple,
/// photographs it and lives with its monkeys. This file holds the walking and the eyes; Temple.Doings.cs what the hands do,
/// Temple.Pages.cs the keys and pages. See docs/swayambhu.md.</summary>
public partial class Temple : Node3D
{
    /// <summary>What the player asks for in one step, from the keys or from a check.</summary>
    internal struct Wish
    {
        internal float Ahead, Side, Turn;
        internal bool Run, Crouch, Offer, Aim, Touch;
    }

    private const float Tall = City.StandingEye, Slow = 2.55f, Fast = 5.55f;
    /// <summary>The highest step taken without a thought.</summary>
    private const float Tread = .38f;

    // The body drawn stands on _feet. What is tested against walls is _at, which goes up a step at once where the body takes a moment.
    private readonly CharacterBody3D _feet = new() { Name = "Visitor", CollisionLayer = 32, CollisionMask = 1 | 16 };
    private readonly Camera3D _camera = new() { Current = true, Near = .045f, Far = 34000, Fov = 71 };
    private readonly PhysicsTestMotionParameters3D _try = new() { Margin = .015f };
    private readonly PhysicsTestMotionResult3D _met = new();
    private readonly TempleHud _hud = new();
    private readonly CityDay _day = new(1);
    private Grounds _place = null!;
    private Panorama _valley = null!;
    private ValleySky _sky = null!;
    private Everest.Kathmandu.Traveller _body = null!;
    private Trifles _trifles = null!;
    private TempleSound _sound = null!;
    private Pilgrims _people = null!;
    private Task<(Ground, Solids)>? _dig;
    private Task<Troop>? _settle;
    private Ground? _ground;
    private Solids? _solids;
    private Troop? _troop;
    private Pelts? _pelts;
    private Partings _partings = new();
    private readonly Vector4[] _guests = new Vector4[Partings.Most];
    private readonly float[] _girths = new float[Partings.Most];
    private Vector3 _at, _good, _velocity;
    private float _yaw = Mathf.Pi / 2, _pitch = .04f, _stride, _fall, _squat, _lean, _slope;

    internal Vector3 Feet => _feet.Position;
    internal float Heading => _yaw;
    internal Troop? Troop => _troop;
    internal CityDay Day => _day;

    public override void _Ready()
    {
        Screens.Sweep();
        LastOut.Wait(GetTree());
        var g = Options.Parse(OS.GetCmdlineUserArgs(), Settings.Load().Graphics).Graphics;
        var view = GetViewport();
        view.Scaling3DScale = (float)g.Scale;
        // The monkeys' fur is drawn by covering part of each pixel, which needs several samples to one.
        view.Msaa3D = g.Msaa switch { 0 => Viewport.Msaa.Disabled, 4 => Viewport.Msaa.Msaa4X, 8 => Viewport.Msaa.Msaa8X, _ => Viewport.Msaa.Msaa2X };
        view.ScreenSpaceAA = g.Fxaa ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
        RenderingServer.DirectionalShadowAtlasSetSize(g.ShadowSize, true);
        _sky = new ValleySky(this, g, _day);
        _sky.Overlook(-100);
        var grain = StreetMesh.Noise();
        _place = new Grounds(this, grain);
        _valley = new Panorama(this);
        _dig = Warren.Dig(_place);
        _people = new Pilgrims(this, _place, grain);
        AddChild(_feet);
        float shoulders = Everest.Core.Kathmandu.Crowds.Build.Traveller.Across(0);
        _feet.AddChild(new CollisionShape3D { Shape = Column(shoulders, Tread + .02f, City.StandingHeight) });
        _body = new Everest.Kathmandu.Traveller(this) { Underfoot = p => Under(p, Tread, .5f) ?? _at.Y };
        _trifles = new Trifles(this);
        _sound = new TempleSound(this, _place);
        AddChild(_camera);
        var layer = new CanvasLayer { ProcessMode = ProcessModeEnum.Always };
        AddChild(layer);
        layer.AddChild(_hud);
        _hud.Game = this;
        Remember();
        SetOut();
        ToFoot();
        Input.MouseMode = Input.MouseModeEnum.Captured;
        if (OS.IsDebugBuild() && OS.GetEnvironment("EVEREST_TEMPLE") != "") CallDeferred(nameof(Check));
    }

    // A column with flat ends. A capsule would slide up and off every low edge; this one stops at what is higher than a step.
    private static ConvexPolygonShape3D Column(float wide, float low, float high)
    {
        var p = new List<Vector3>();
        for (int i = 0; i < 12; i++)
        {
            var way = new Vector3(Mathf.Cos(i * Mathf.Tau / 12), 0, Mathf.Sin(i * Mathf.Tau / 12)) * wide;
            p.Add(way + Vector3.Up * low);
            p.Add(way + Vector3.Up * high);
        }
        return new() { Points = [.. p] };
    }

    /// <summary>Stands the visitor somewhere, looking one way.</summary>
    internal void Stand(Vector3 at, float yaw)
    {
        _at = _good = at;
        _at.Y = Under(at, 1, 3) ?? at.Y;
        (_yaw, _pitch, _velocity, _fall) = (yaw, .04f, Vector3.Zero, 0);
        _feet.Position = _at;
        _body.ResetStance();
    }

    private void ToFoot() => Stand(new(285.5f, HillPlan.Foot, 47), Mathf.Pi / 2);
    private void ToPlaza() => Stand(new(31, 0, 1.2f), Mathf.Pi / 2);

    // The ground under a place, from a step above it to so far below. Steeper than a roof is no ground.
    private float? Under(Vector3 p, float above, float below)
    {
        using var ray = PhysicsRayQueryParameters3D.Create(p with { Y = p.Y + above }, p with { Y = p.Y - below }, 1);
        using var hit = GetWorld3D().DirectSpaceState.IntersectRay(ray);
        return hit.Count == 0 || hit["normal"].AsVector3().Y < .55f ? null : hit["position"].AsVector3().Y;
    }

    // One stands on the highest thing beneath either foot.
    private float? Floor(Vector3 p)
    {
        float? high = Under(p, Tread, .8f);
        for (int i = 0; i < 6; i++)
            if (Under(p + new Vector3(Mathf.Cos(i * Mathf.Tau / 6), 0, Mathf.Sin(i * Mathf.Tau / 6)) * .12f, Tread, .8f) is { } y && (high is null || y > high)) high = y;
        return high;
    }

    private static bool Allowed(Vector3 p)
    {
        var at = new System.Numerics.Vector2(p.X, p.Z);
        return HillPlan.Outside(HillPlan.Platform, at) < .6f || HillPlan.Terrace(at) < 6 || Math.Abs(HillPlan.Beside(at).Off) < HillPlan.StairWide / 2 + .5f;
    }

    private void Walk(Wish wish, float dt)
    {
        _yaw += wish.Turn * dt * 1.9f;
        _squat = Mathf.Lerp(_squat, wish.Crouch ? .60f : 0, 1 - Mathf.Exp(-7 * dt));
        var want = new Vector3(wish.Side, 0, -wish.Ahead).LimitLength().Rotated(Vector3.Up, _yaw);
        float speed = _squat > .2f ? 1.05f : wish.Run && !wish.Aim ? Fast : wish.Aim ? 1.3f : Slow;
        // The upper flights are as steep as a ladder.
        speed *= 1 - .52f * Mathf.Clamp(_slope, 0, .8f) - .30f * Mathf.Clamp(-_slope, 0, .8f);
        _velocity = _velocity.MoveToward(want * speed, dt * (_velocity.LengthSquared() > want.LengthSquared() * speed * speed ? 16 : 11));
        var (start, move) = (_at, _velocity * dt);
        for (int i = 0; i < 4 && move.LengthSquared() > 1e-9f; i++)
        {
            (_try.From, _try.Motion) = (new(Basis.Identity, _at), move);
            if (!PhysicsServer3D.BodyTestMotion(_feet.GetRid(), _try, _met)) { _at += move; break; }
            _at += _met.GetTravel() with { Y = 0 };
            var wall = _met.GetCollisionNormal() with { Y = 0 };
            if (wall.LengthSquared() < 1e-6f) break;
            wall = wall.Normalized();
            move = (_met.GetRemainder() with { Y = 0 }).Slide(wall);
            if (_velocity.Dot(wall) < 0) _velocity = _velocity.Slide(wall);
        }
        if (Floor(_at) is { } floor && _fall < 4) (_at.Y, _fall) = (floor, 0);
        else
        {
            _fall += 9.8f * dt;
            _at.Y -= _fall * dt;
        }
        if (Allowed(_at) && _fall == 0) _good = _at;
        else if (!Allowed(_at) || _at.Y < _good.Y - 6) (_at, _velocity, _fall) = (_good, Vector3.Zero, 0);
        var was = _feet.Position;
        float rise = Mathf.Clamp(Mathf.Lerp(was.Y, _at.Y, 1 - Mathf.Exp(-11 * dt)), _at.Y - .4f, _at.Y + .4f);
        _feet.Position = _at with { Y = rise };
        var travel = (_at - start) with { Y = 0 };
        float gone = travel.Length();
        _slope = Mathf.Lerp(_slope, gone > .004f ? Mathf.Clamp((rise - was.Y) / gone, -1, 1) : 0, 1 - Mathf.Exp(-5 * dt));
        _stride += _body.Step(_feet, travel, _yaw, dt);
        Laps();
    }

    // The visitor's own eyes, a little ahead of the collar so that a glance down doesn't look into it.
    private Transform3D Eye()
    {
        float lead = Mathf.Lerp(City.EyeForward, City.DownwardLead, Mathf.SmoothStep(.25f, 1.4f, -_pitch)), bend = .22f * _lean;
        float high = Tall + .019f * Mathf.Sin(_stride) - _squat - bend;
        var shake = _jolt > 0 ? new Vector3(Mathf.Sin(_jolt * 61), Mathf.Sin(_jolt * 47 + 1), 0) * .012f * _jolt : Vector3.Zero;
        return new(Basis.FromEuler(new(_pitch + shake.Y, _yaw + shake.X, 0)), _feet.Position + new Vector3(0, high, -lead - bend + _squat * .1f).Rotated(Vector3.Up, _yaw));
    }

    public override void _Process(double delta)
    {
        if (_checking) return;
        float dt = Math.Min((float)delta, .1f);
        Tick(Keys(), dt);
        Draw();
    }

    // Everything that changes with time.
    private void Tick(Wish wish, float dt)
    {
        if (_leaving) return;
        _day.Advance(dt);
        // A slow picture is no reason to walk through a wall.
        var start = _at;
        for (float left = dt; left > 1e-5f; left -= 1 / 40f) Walk(wish, Math.Min(left, 1 / 40f));
        _camera.GlobalTransform = _spy?.Invoke() ?? Eye();
        Handle(wish, dt);
        Settle();
        if (_troop is { } troop)
        {
            See(troop.Visitor, wish);
            troop.Heat = Mathf.SmoothStep(10, 12.5f, (float)_day.LocalHour) * Mathf.SmoothStep(16, 14, (float)_day.LocalHour);
            troop.Night = 1 - Mathf.SmoothStep(5.4f, 6.3f, (float)_day.LocalHour) * Mathf.SmoothStep(18.9f, 17.9f, (float)_day.LocalHour);
            for (float left = dt; left > 1e-5f; left -= 1 / 30f) troop.Step(Math.Min(left, 1 / 30f));
            Part(troop, dt);
            Mislaid(dt);
        }
        _people.Step(dt, _feet.Position, _troop, (float)_day.LocalHour);
        _body.Walk(_feet, _yaw, dt, _cue);
        _sound.Walk(dt, _at - start, _fall == 0, _cue.Free ? _body.Footfalls != 0 : null);
        _place.Step(dt, _day.Rain, _day.Daylight, 0);
        _valley.Step(1 - _day.Daylight);
        _sky.Step(dt);
        _sound.Step(dt, _camera.GlobalPosition, _day, _troop);
        Glow(dt);
        _hud.QueueRedraw();
    }

    // The flags make way for whoever hangs from their line.
    private void Part(Troop troop, float dt)
    {
        _partings.Step(troop.Monkeys, dt);
        for (int i = 0; i < Partings.Most; i++)
        {
            var (at, open, half) = _partings.Places[i];
            (_guests[i], _girths[i]) = (new(at.X, at.Y, at.Z, open), half);
        }
        _place.Kit.Flag.SetShaderParameter("guests", _guests);
        _place.Kit.Flag.SetShaderParameter("girths", _girths);
    }

    // Everything that is only drawn.
    private void Draw()
    {
        if (_spy is null) _camera.Fov = Mathf.Lerp(71, _zoom, Mathf.SmoothStep(0, 1, _aiming));
        _pelts?.Wet(_day.Rain);
        _pelts?.Show(_camera.GlobalPosition, _camera.GetFrustum(), 71 / _camera.Fov);
        _people.Show(_camera);
        _trifles.Show(_troop?.Things ?? _early, Hand);
    }

    // The monkeys' paths are dug beside the game, and then the troop comes out.
    private void Settle()
    {
        if (_dig is { IsCompleted: true } dug)
        {
            _dig = null;
            (_ground, _solids) = dug.Result;
        }
        if (_ground is { } ground && _solids is { } solids && _settle is null && (_troop is null || _troop.Tuning != _tuning))
        {
            var tuning = _tuning;
            _settle = Task.Run(() => Den.Settle(ground, solids, _place, tuning));
        }
        if (_settle is not { IsCompleted: true } settled) return;
        _settle = null;
        var things = _troop?.Things ?? _early;
        _troop = settled.Result;
        _pelts?.Clear();
        _pelts = new Pelts(this, _troop);
        _partings = new();
        Meet(_troop, things);
    }

    private void See(Visitor v, Wish wish)
    {
        static N3 N(Vector3 p) => new(p.X, p.Y, p.Z);
        var eye = _camera.GlobalTransform;
        (v.Here, v.At, v.Eyes, v.Look, v.Velocity, v.Crouched) = (true, N(_at), N(eye.Origin), N(-eye.Basis.Z), N(_velocity), _squat > .3f);
        (v.Offering, v.Hand, v.HandAt) = (wish.Offer && Hand is not null || Hand is { Edible: true } && _out > .5f, Hand, N(_palm));
        // Where each thing hangs on the visitor, for whoever wants it.
        var body = new Transform3D(new Basis(Vector3.Up, _yaw), _feet.Position - Vector3.Up * _squat);
        foreach (var t in _satchel.Own)
            if (t.Worn)
                t.At = N(body * (t.Kind switch
                {
                    ThingKind.Glasses => new Vector3(0, Tall + .03f, -.12f),
                    ThingKind.Cap => new(0, Tall + .15f, -.02f),
                    ThingKind.Phone => new(.18f, 1.0f, .13f),
                    _ => new(-.21f, 1.10f, .17f)
                }));
    }

    public override void _ExitTree() => Input.MouseMode = Input.MouseModeEnum.Visible;
}
