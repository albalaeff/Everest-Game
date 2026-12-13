using System;
using Everest.Core;
using Godot;

namespace Everest.Walking;

/// <summary>
/// The player's eyes on the route (#393): 1.62 m over their boots, walking the route's line with W
/// and S (Shift to hurry), over the ladders as the line crosses them and up them on the walls,
/// looking about with the mouse. Each step presses a boot's print into the snow, and so does
/// Pemba's, a few metres ahead on the same line, so the player walks in his steps as climbers do.
/// </summary>
public sealed partial class Walker : Node3D
{
    public const double Eyes = 1.62;
    public const double Pace = 1.1;
    public const double PembaAhead = 7;

    private Route _route = null!;
    private PrintMap _prints = null!;
    private double _pressedTo;
    private double _pembaTo;
    private bool _held;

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

    /// <summary>Which way the head is turned from the trail's way (to the left) and tipped (up).</summary>
    public double Yaw { get; set; }
    public double Pitch { get; set; }

    /// <summary>True while the benchmark holds the eyes still.</summary>
    public bool Still { get; set; }

    public void Build(Route route, PrintMap prints)
    {
        _route = route;
        _prints = prints;
        AddChild(Camera);
        Camera.AddChild(Lamp);
        Lamp.Position = new Vector3(0, 0.08f, 0);
        Camera.Current = true;
    }

    /// <summary>Puts the player <paramref name="distance"/> metres along the line, with the prints
    /// they and Pemba left in the last stretch.</summary>
    public void Teleport(double distance)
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
        if (!Still)
        {
            var move = (Input.IsKeyPressed(Key.W) ? 1 : 0) - (Input.IsKeyPressed(Key.S) ? 1 : 0);
            if (move != 0)
            {
                _held = false;
                var hurry = Input.IsKeyPressed(Key.Shift) ? 4 : 1;
                Distance = Math.Clamp(Distance + move * Pace * hurry * delta, 0, _route.Length);
            }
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
            case InputEventMouseMotion motion when Input.MouseMode == Input.MouseModeEnum.Captured:
                _held = false;
                Yaw -= motion.Relative.X * 0.0025;
                Pitch = Math.Clamp(Pitch - motion.Relative.Y * 0.0025, -1.45, 1.45);
                break;
            case InputEventMouseButton { Pressed: true }:
                Input.MouseMode = Input.MouseModeEnum.Captured;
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
        foreach (var step in Footfalls.Walk(_route, _pressedTo + 1e-6, Distance, Footfalls.Gait.Player))
        {
            _prints.Press(step.X, step.Z, step.Heading, step.Left, 0.032, 0);
        }
        _pressedTo = Math.Max(_pressedTo, Distance);
        var pemba = Math.Min(Distance + PembaAhead, _route.Length);
        foreach (var step in Footfalls.Walk(_route, _pembaTo + 1e-6, pemba, Footfalls.Gait.Pemba))
        {
            _prints.Press(step.X, step.Z, step.Heading, step.Left, 0.036, 0);
        }
        _pembaTo = Math.Max(_pembaTo, pemba);
    }

    private void Place()
    {
        var at = _route.At(Distance);
        var heading = at.Heading;
        var eye = new Vector3((float)at.X, (float)(at.Y + Eyes), (float)at.Z);
        if (Math.Abs(_route.Steepness(Distance)) > 0.8)
        {
            // Up a ladder on a wall: the eyes stand off it, a little lower than walking.
            eye += new Vector3((float)Math.Sin(heading), -0.25f, (float)Math.Cos(heading)) * 0.45f;
        }
        Camera.GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3((float)Pitch, (float)(heading + Yaw), 0), EulerOrder.Yxz), eye);
    }
}
