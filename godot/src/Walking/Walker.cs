using System;
using Everest.Climbing;
using Everest.Core;
using Footpath = Everest.Core.Climbers.Footpath;
using GaitMode = Everest.Core.Climbers.GaitMode;
using Everest.Core.Level;
using Everest.World;
using Godot;

namespace Everest.Walking;

/// <summary>
/// The player's eyes on the route (#393): 1.62 m over their boots, where the climb (#451) has the
/// player on the route's line, over the ladders as the line crosses them and up them on the walls,
/// looking where the climb's look is turned. Each step presses a boot's print into the snow, and so
/// does Pemba's, where the climb has him ahead on the same line, so the player walks in his steps as
/// climbers do. Under the benchmark the climb doesn't run, and the benchmark puts and holds the eyes itself.
/// </summary>
public sealed partial class Walker : Node3D
{
    public const double Eyes = 1.62;
    public const double Pace = 1.1;
    public const double PembaAhead = 7;

    private Route _route = null!;
    private PrintMap _prints = null!;
    private Climb _climb = null!;
    private double _pressedTo;
    private double _pembaTo;
    private bool _held;
    private Daylight _daylight = null!;
    private DrawnGround _ground = null!;
    public SnowTracks Tracks { get; private set; } = null!;

    public Camera3D Camera { get; } = new() { Fov = 70, Near = 0.03f, Far = 40000 };

    public SpotLight3D Lamp { get; } = new()
    {
        SpotRange = 45,
        // Bright to 16° off its axis and gone by 36°, as today's headlamp (SceneLight).
        SpotAngle = 36,
        SpotAngleAttenuation = 1.3f,
        LightEnergy = 3,
        ShadowEnabled = true,
        LightColor = new Color(1f, 0.96f, 0.9f),
        Visible = false,
    };

    /// <summary>How far along the route's line the player is, in metres walked.</summary>
    public double Distance { get; private set; }

    /// <summary>Which way the head is turned from the trail's way (to the left) and tipped (up), while
    /// the climb doesn't run: the benchmark's.</summary>
    public double Yaw { get; set; }
    public double Pitch { get; set; }

    /// <summary>True while the benchmark holds the eyes still.</summary>
    public bool Still { get; set; }

    /// <summary>Whether the eyes go where the climb has the player, and look where it looks.</summary>
    private bool Climbing => _climb.Running && !Still;

    // The posed carry eye survives Walker’s later orientation update in the same frame.
    internal Vector3? CarriedEye { get; set; }

    public void Build(Route route, PrintMap prints, Climb climb, DrawnGround ground, Daylight daylight)
    {
        _route = route;
        _prints = prints;
        _climb = climb;
        _ground = ground;
        _daylight = daylight;
        Tracks = new SnowTracks(prints, ground, climb.Physics, climb.Rules.Weather);
        _climb.God.Put += _ => Tracks.Arrive();
        _climb.Began += Afresh;
        AddChild(Camera);
        Camera.AddChild(Lamp);
        Lamp.Position = new Vector3(0, 0.08f, 0);
        // EVEREST_LOOK "lamp_shadow=0", for timing what the headlamp's shadows cost at night.
        Lamp.ShadowEnabled = Everest.World.Daylight.Look("lamp_shadow", 1f) > 0;
        Camera.Current = true;
    }

    /// <summary>Reposition without laying tracks between the old and new locations.</summary>
    public void Teleport(double distance)
    {
        if (_climb.Running)
        {
            _climb.God.Teleport(_route.At(Math.Clamp(distance, 0, _route.Length)).Along);
            Arrive();
            return;
        }
        Show(distance);
    }

    /// <summary>A new climb begun: the prints the last one left smoothed away, the trench trodden
    /// before the player as it was, and the eyes at Base Camp.</summary>
    private void Afresh()
    {
        _prints.ResetTracks();
        _climb.God.Put += _ => Tracks.Arrive();
        Arrive();
    }

    /// <summary>Begin or resume the climb at the player's current position.</summary>
    public void Arrive() => Show(_route.DistanceAt(_climb.Along));

    private void Show(double distance)
    {
        _held = false;
        Distance = Math.Clamp(distance, 0, _route.Length);
        Tracks.Arrive();
        if (!_climb.Running)
        {
            _pressedTo = Math.Max(_pressedTo, Distance - 30);
            _pembaTo = Math.Max(_pembaTo, Distance - 23);
            Preview();
        }
        Place();
    }

    /// <summary>Holds the eyes where today's game had them for the same view.</summary>
    public void Hold(Vector3 position, Quaternion rotation, float fov)
    {
        _held = true;
        Camera.GlobalTransform = new Transform3D(new Basis(rotation), position);
        Camera.Fov = fov;
    }

    public override void _Process(double delta)
    {
        if (Climbing)
        {
            _held = false;
            Distance = _route.DistanceAt(_climb.Along);
            Lamp.Visible = _climb.Dark;
        }
        // Include both expedition weather and the existing visual weather preview.
        var weather = _climb.Rules.Weather.Turn;
        Tracks.Frame(Climbing && _climb.Underway ? delta : 0,
            PrintMap.Erosion(weather) > PrintMap.Erosion(_daylight.Turn) ? weather : _daylight.Turn);
        if (!Still && !_climb.Running)
        {
            Preview();
        }
        if (!_held)
        {
            Place();
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        switch (input)
        {
            // The climb's look turns with the mouse; a click first takes the mouse, and swings nothing.
            case InputEventMouseButton { Pressed: true } when Input.MouseMode != Input.MouseModeEnum.Captured:
                Input.MouseMode = Input.MouseModeEnum.Captured;
                GetViewport().SetInputAsHandled();
                break;
            // Esc lets the mouse go; a second leaves the test.
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }:
                if (Input.MouseMode == Input.MouseModeEnum.Visible)
                {
                    GetTree().Quit();
                }
                Input.MouseMode = Input.MouseModeEnum.Visible;
                break;
        }
    }

    // Called after both paths have followed the current frame. No pose or input changes.
    public void Landings(Footpath own, Footpath pemba, double lead)
    {
        if (!Climbing || !_climb.Underway)
        {
            Tracks.Arrive();
            return;
        }
        Follow(own, Distance, _climb.Player, true);
        if (_climb.Sherpa is { } sherpa)
        {
            Follow(pemba, lead, sherpa, false);
        }
    }

    private void Follow(Footpath path, double distance, string id, bool own)
    {
        var body = _climb.Physics.Climber(id);
        var grounded = !path.Jumped && path.Mode == GaitMode.Ground && (!own || _climb.Passing is null)
            && body.Ladder is null && body.OnLine is null && body.CarriedBy is null
            && !body.Falling && !body.Hanging && !body.OnIce && !body.Lowering && !body.Dead
            && !body.Down && !body.Hauled && !body.Sheltered;
        Tracks.Move(path.Track ?? _route, path.Off ? path.OnTrack : distance, own, grounded, path.Off);
    }

    // Only the camera benchmark pre-fills a short approach to each view.
    private void Preview()
    {
        void Walk(double from, double to, Footfalls.Gait gait, double depth)
        {
            foreach (var step in Footfalls.Walk(_route, from + 1e-6, to, gait))
            {
                if (_ground.SurfaceAt(step.X, step.Z).Cover > 0)
                {
                    _prints.Press(step.X, step.Z, step.Heading, step.Left, depth, 0);
                }
            }
        }
        Walk(_pressedTo, Distance, Footfalls.Gait.Player, 0.032);
        _pressedTo = Math.Max(_pressedTo, Distance);
        var pemba = Math.Min(Distance + PembaAhead, _route.Length);
        Walk(_pembaTo, pemba, Footfalls.Gait.Pemba, 0.036);
        _pembaTo = Math.Max(_pembaTo, pemba);
    }

    private void Place()
    {
        var at = _route.At(Distance);
        var heading = at.Heading;
        var eye = new Vector3((float)at.X, (float)(at.Y + Eyes), (float)at.Z);
        if (Climbing && _climb.Drawn is { } drawn && Math.Abs(drawn.Side) > Core.Climbers.Footpath.Aside)
        {
            // Across the glacier, on its ground as it's drawn there (#338).
            var spot = _climb.Stands(drawn.Along, drawn.Side);
            eye = new Vector3((float)spot.X, (float)(spot.Y + Eyes), (float)spot.Z);
        }
        if (Math.Abs(_route.Steepness(Distance)) > 0.8)
        {
            // Up a ladder on a wall: the eyes stand off it, a little lower than walking.
            eye += new Vector3((float)Math.Sin(heading), -0.25f, (float)Math.Cos(heading)) * 0.45f;
        }
        if (Climbing && CarriedEye is { } carriedEye)
        {
            eye = carriedEye;
        }
        var (pitch, yaw) = Climbing ? (_climb.Look.Pitch, _climb.Look.Yaw) : (Pitch, heading + Yaw);
        Camera.GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3((float)pitch, (float)yaw, 0), EulerOrder.Yxz), eye);
    }
}
