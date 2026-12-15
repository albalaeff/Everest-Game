using System;
using Everest.Climbing;
using Everest.Core;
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
    /// <summary>The climbers, whose own walk puts the player's boots off the trail (#338), and how far
    /// along the player's track off it their prints are pressed: none while they're on the route's line.</summary>
    private Climbers.Climbers? _climbers;
    private bool _climbersSought;
    private double? _pressedOnTrack;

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

    public void Build(Route route, PrintMap prints, Climb climb)
    {
        _route = route;
        _prints = prints;
        _climb = climb;
        _climb.Began += Afresh;
        AddChild(Camera);
        Camera.AddChild(Lamp);
        Lamp.Position = new Vector3(0, 0.08f, 0);
        // EVEREST_LOOK "lamp_shadow=0", for timing what the headlamp's shadows cost at night.
        Lamp.ShadowEnabled = Everest.World.Daylight.Look("lamp_shadow", 1f) > 0;
        Camera.Current = true;
    }

    /// <summary>Puts the player <paramref name="distance"/> metres along the line, with the prints
    /// they and Pemba left in the last stretch: the climb's player too, on their feet where they can
    /// stand nearest (the god mode's teleport), while it runs.</summary>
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
        _prints.Clear();
        Footfalls.Tread(_prints, _route);
        _pressedTo = 0;
        _pembaTo = 0;
        _pressedOnTrack = null;
        Arrive();
    }

    /// <summary>Takes the eyes to where the climb has the player, with the prints they and Pemba left
    /// in the last stretch: the climb begun or resumed.</summary>
    public void Arrive() => Show(_route.DistanceAt(_climb.Along));

    private void Show(double distance)
    {
        _held = false;
        Distance = Math.Clamp(distance, 0, _route.Length);
        _pressedTo = Math.Max(_pressedTo, Distance - 30);
        _pembaTo = Math.Max(_pembaTo, Distance - 23);
        Press();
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
        if (!Still)
        {
            Press();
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
            case InputEventKey { Pressed: true, Keycode: Key.Escape }:
                if (Input.MouseMode == Input.MouseModeEnum.Visible)
                {
                    GetTree().Quit();
                }
                Input.MouseMode = Input.MouseModeEnum.Visible;
                break;
        }
    }

    private void Press()
    {
        if (OwnPath is { Off: true } path)
        {
            // Off the trail's middle, where their own walk puts their boots (#338): their track measures
            // the route's line as the route does as far as they left it.
            var from = _pressedOnTrack ?? _pressedTo;
            foreach (var step in path.Steps(from + 1e-6, path.OnTrack))
            {
                _prints.Press(step.X, step.Z, step.Heading, step.Left, 0.032, 0);
            }
            _pressedOnTrack = Math.Max(from, path.OnTrack);
        }
        else
        {
            if (_pressedOnTrack is not null)
            {
                // Back on the route's walk: its prints from here on.
                _pressedOnTrack = null;
                _pressedTo = Math.Max(_pressedTo, Distance);
            }
            foreach (var step in Footfalls.Walk(_route, _pressedTo + 1e-6, Distance, Footfalls.Gait.Player))
            {
                _prints.Press(step.X, step.Z, step.Heading, step.Left, 0.032, 0);
            }
            _pressedTo = Math.Max(_pressedTo, Distance);
        }
        // Pemba's prints where the climb has him; a few metres ahead of the eyes where none runs.
        var pemba = Math.Min(Climbing && _climb.Sherpa is { } sherpa
            ? _route.DistanceAt(_climb.AlongOf(sherpa))
            : Distance + PembaAhead, _route.Length);
        foreach (var step in Footfalls.Walk(_route, _pembaTo + 1e-6, pemba, Footfalls.Gait.Pemba))
        {
            _prints.Press(step.X, step.Z, step.Heading, step.Left, 0.036, 0);
        }
        _pembaTo = Math.Max(_pembaTo, pemba);
    }

    /// <summary>The player's own walk, as the climbers draw it: none with no climbers.</summary>
    private Core.Climbers.Footpath? OwnPath
    {
        get
        {
            if (!_climbersSought)
            {
                _climbersSought = true;
                _climbers = GetNodeOrNull<Climbers.Climbers>("../Climbers");
            }
            return Climbing ? _climbers?.OwnPath : null;
        }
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
        var (pitch, yaw) = Climbing ? (_climb.Look.Pitch, _climb.Look.Yaw) : (Pitch, heading + Yaw);
        Camera.GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3((float)pitch, (float)yaw, 0), EulerOrder.Yxz), eye);
    }
}
