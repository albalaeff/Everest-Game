using System;
using System.Collections.Generic;
using Everest.Core;
using Everest.Core.Devices;
using Everest.Simulation;
using Godot;

namespace Everest.Devices;

/// <summary>What a device's screen reads this frame: the climb's readings, the words in the player's
/// language, the seconds since the last frame, and whether the device is out in the hand, all the way.</summary>
internal readonly record struct DeviceFrame(DeviceReadings Readings, Texts Texts, double Seconds, bool InHand);

/// <summary>
/// A device's own screen, drawn live on the glass of its model (#486, today's <c>DeviceFace</c>, #284):
/// a picture of its LCD drawn by the device as the climb has it, a few pixels to the millimetre, in a
/// viewport of its own, laid on the model's glass (<see cref="DeviceModel.Plane"/>), so it turns and
/// tilts and catches the light with the device. Unlit, the screen is as dark as the light on it, the
/// sun's or the headlamp's; a press lights its backlight for a few seconds, as a real one's does, and
/// it glows. Each device is a subclass, which says what its caps do and draws its screen in
/// millimetres of the glass.
/// </summary>
internal abstract class DeviceFace
{
    /// <summary>How long a press keeps the screen lit unless the device says, in seconds of play
    /// (today's <c>LIGHT_SECONDS</c>); and how brightly a lit screen glows.</summary>
    private const double LightSeconds = 8;
    private const float Glow = 0.85f;

    private readonly FontFile _lettering;
    private readonly Dictionary<int, FontVariation> _faces = [];

    private readonly SubViewport _port;
    private readonly StandardMaterial3D _material;
    private readonly double _lightFor;
    private double _lit;
    private CapPresses? _presses;

    protected DeviceFace(DeviceModel model, Node3D root, double pixelsAMillimetre, double lightFor = LightSeconds)
    {
        Model = model;
        _lettering = GD.Load<FontFile>(model.Kind == HandDevice.Radio
            ? "res://fonts/RobotoMono.ttf" : "res://fonts/Roboto.ttf");
        _lightFor = lightFor;
        Scale = (float)pixelsAMillimetre;
        var plane = model.Plane;
        Width = (float)plane.Width;
        Height = (float)plane.Height;
        _port = new SubViewport
        {
            Name = "Screen",
            Size = new Vector2I((int)Math.Ceiling(Width * Scale), (int)Math.Ceiling(Height * Scale)),
            TransparentBg = false,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Linear,
        };
        Canvas = new Control { Size = _port.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
        Canvas.Draw += () => Paint(Canvas);
        _port.AddChild(Canvas);
        root.AddChild(_port);
        var texture = _port.GetTexture();
        _material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            Roughness = 0.22f,
            MetallicSpecular = 0.7f,
            EmissionEnabled = true,
            EmissionTexture = texture,
            Emission = Colors.White,
            EmissionEnergyMultiplier = 0,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
        };
        // On the glass, a hair in front of the pane under it.
        var middle = plane.Corner + plane.Across * (plane.Width / 2) + plane.Down * (plane.Height / 2);
        var glass = new MeshInstance3D
        {
            Name = "Glass",
            // A round screen a disc of glass, its picture's middle on it.
            Mesh = model.RoundScreen ? Disc(Width / 2000f) : new QuadMesh { Size = new Vector2(Width / 1000f, Height / 1000f) },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = DeviceMeshes.Vector(middle) + new Vector3(0, 0, 0.00003f),
        };
        root.AddChild(glass);
    }

    public DeviceModel Model { get; }

    /// <summary>A disc of <paramref name="radius"/> metres facing ahead, the picture's middle laid on it.</summary>
    private static ArrayMesh Disc(float radius)
    {
        const int Sides = 64;
        var points = new Vector3[Sides + 1];
        var uvs = new Vector2[Sides + 1];
        var normals = new Vector3[Sides + 1];
        var corners = new int[Sides * 3];
        uvs[0] = new Vector2(0.5f, 0.5f);
        normals[0] = Vector3.Back;
        for (var side = 0; side < Sides; side++)
        {
            var turn = side * Mathf.Tau / Sides;
            var (sin, cos) = Mathf.SinCos(turn);
            points[side + 1] = new Vector3(cos * radius, sin * radius, 0);
            uvs[side + 1] = new Vector2(0.5f + cos / 2, 0.5f - sin / 2);
            normals[side + 1] = Vector3.Back;
            // Godot's fronts go round clockwise as they're seen.
            corners[side * 3] = 0;
            corners[side * 3 + 1] = (side + 1) % Sides + 1;
            corners[side * 3 + 2] = side + 1;
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = corners;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>The caps that do something when held, and for how many seconds.</summary>
    public virtual IReadOnlyDictionary<string, double> Longs { get; } = new Dictionary<string, double>();

    /// <summary>The caps the device holds down itself: the radio's push-to-talk while a phrase is said.</summary>
    public virtual IEnumerable<string> HeldCaps => [];

    /// <summary>The cap held for its long press, and the share of it held so far.</summary>
    protected (string Cap, double Share)? Holding => _presses?.Holding;

    /// <summary>Whether the backlight is on.</summary>
    public bool Lit => _lit > 0;

    /// <summary>The glass's size, in millimetres, and the screen's pixels to a millimetre.</summary>
    protected float Width { get; }

    protected float Height { get; }

    protected float Scale { get; }

    protected Control Canvas { get; }

    /// <summary>The screen this frame: what it reads, drawn while the device is out.</summary>
    public void Step(DeviceFrame frame)
    {
        _lit = Math.Max(0, _lit - frame.Seconds);
        Read(frame);
        _port.RenderTargetUpdateMode = frame.InHand ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if (frame.InHand)
        {
            _material.EmissionEnergyMultiplier = Lit ? Glow : 0;
            Canvas.QueueRedraw();
        }
    }

    /// <summary>The caps under the thumb this frame, held down as <paramref name="down"/> says: each that
    /// comes down lights the screen and does what it does.</summary>
    public void Work(IReadOnlySet<string> down, DeviceFrame frame)
    {
        _presses ??= new CapPresses(Longs);
        foreach (var (cap, press) in _presses.Step(down, frame.Seconds))
        {
            if (press == CapPress.Down)
            {
                LightUp();
            }
            Press(cap, press, frame);
        }
    }

    /// <summary>Forgets the caps under the thumb without triggering their release actions.</summary>
    public void CancelPresses() => _presses?.Cancel();

    /// <summary>The device coming out of its pocket: its screen lights, as a press does.</summary>
    public virtual void TakenOut(DeviceFrame frame) => LightUp();

    /// <summary>What cap <paramref name="name"/> did: came down, came up, or was held long.</summary>
    public abstract void Press(string name, CapPress press, DeviceFrame frame);

    /// <summary>Lights the screen, as a press does.</summary>
    public void LightUp() => _lit = _lightFor;

    /// <summary>Puts the screen's light out, as switching the device off does.</summary>
    protected void Dark() => _lit = 0;

    /// <summary>The screen's readings this frame, whether or not it's out: a radio still hears, a
    /// watch still takes its fixes on the wrist.</summary>
    protected abstract void Read(DeviceFrame frame);

    /// <summary>Draws the screen onto <paramref name="canvas"/>, in its pixels.</summary>
    protected abstract void Paint(Control canvas);

    /// <summary>A length on the glass, in millimetres, in the screen's pixels.</summary>
    protected float P(double millimetres) => (float)(millimetres * Scale);

    protected Vector2 P(double x, double y) => new(P(x), P(y));

    /// <summary>Fixed cells on the radio, narrow annunciators on the meter and
    /// tabular figures that hold their columns as the watch and tracker update.</summary>
    protected Font Face(int weight)
    {
        if (!_faces.TryGetValue(weight, out var face))
        {
            bool radio = Model.Kind == HandDevice.Radio;
            var server = TextServerManager.GetPrimaryInterface();
            var axes = new Godot.Collections.Dictionary
            {
                [server.NameToTag("wght")] = radio ? Math.Min(700, weight) : weight,
            };
            if (!radio)
            {
                axes[server.NameToTag("wdth")] = Model.Kind switch
                {
                    HandDevice.Wind => 75,
                    HandDevice.Gps => 88,
                    _ => 100,
                };
            }
            face = new FontVariation
            {
                BaseFont = _lettering,
                VariationOpentype = axes,
            };
            if (Model.Kind is HandDevice.Gps or HandDevice.Tracker)
            {
                face.OpentypeFeatures = new Godot.Collections.Dictionary { [server.NameToTag("tnum")] = 1 };
            }
            _faces[weight] = face;
        }
        return face;
    }

    /// <summary>The glass's ground: an LCD's grey-green or the backlight's colour, darker down, with
    /// its top edge in shadow.</summary>
    protected void Ground(Control canvas, Color top, Color bottom)
    {
        var size = canvas.Size;
        canvas.DrawPolygon([Vector2.Zero, new Vector2(size.X, 0), size, new Vector2(0, size.Y)], [top, top, bottom, bottom]);
        // The glass's inner edge, shadowed from above.
        var shade = new Color(0, 0, 0, 0.22f);
        var none = new Color(0, 0, 0, 0);
        canvas.DrawPolygon([Vector2.Zero, new Vector2(size.X, 0), new Vector2(size.X, P(1.2)), new Vector2(0, P(1.2))], [shade, shade, none, none]);
    }

    /// <summary>The glass's sheen, light from the top left fading by the middle.</summary>
    protected void Sheen(Control canvas)
    {
        var size = canvas.Size;
        var shine = new Color(1, 1, 1, 0.18f);
        var none = new Color(1, 1, 1, 0);
        canvas.DrawPolygon(
            [Vector2.Zero, new Vector2(size.X * 0.62f, 0), new Vector2(size.X * 0.3f, size.Y), new Vector2(0, size.Y)],
            [shine, none, none, new Color(1, 1, 1, 0.06f)]);
    }

    /// <summary><paramref name="text"/> in <paramref name="font"/> at <paramref name="millimetres"/>
    /// high, made smaller to fit <paramref name="room"/> mm across, its baseline at
    /// <paramref name="baseline"/>, laid from <paramref name="left"/> as <paramref name="align"/> says
    /// within the room.</summary>
    protected void Words(Control canvas, string text, Font font, double millimetres, double left, double baseline, double room, Color ink, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var size = Math.Max(4, (int)P(millimetres));
        var wide = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        if (wide > P(room))
        {
            size = Math.Max(4, (int)(size * P(room) / wide));
        }
        canvas.DrawString(font, P(left, baseline), text, align, P(room), size, ink);
    }

    /// <summary>A segment screen's figures, <paramref name="height"/> mm high, from
    /// <paramref name="left"/>, <paramref name="top"/>: its lit bars in <paramref name="ink"/>, the
    /// others faint, or not there with <paramref name="faint"/> nought.</summary>
    protected void Segments(Control canvas, SegmentDigits digits, string text, double left, double top, Color ink, float faint = 0.06f)
    {
        foreach (var bar in digits.Draw(text))
        {
            if (!bar.Lit && faint <= 0)
            {
                continue;
            }
            var points = new Vector2[bar.Corners.Count];
            for (var at = 0; at < points.Length; at++)
            {
                points[at] = P(left + bar.Corners[at].X, top + bar.Corners[at].Y);
            }
            canvas.DrawColoredPolygon(points, bar.Lit ? ink : new Color(ink, faint));
        }
    }
}
