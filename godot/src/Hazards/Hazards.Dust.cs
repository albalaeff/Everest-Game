using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Core.Hazards;
using Godot;

namespace Everest.Hazards;

public sealed partial class Hazards
{
    /// <summary>The most puffs drawn at once: the nearest, when more are up; and how many more
    /// room is made for at a time, so the buffer sent each frame is about as big as the puffs up.</summary>
    private const int MostPuffs = 1536;
    private const int PuffRoom = 256;

    /// <summary>How much of the wind's speed the puffs drift at: the air near the ground is slower.</summary>
    private const double Drifts = 0.7;

    /// <summary>How quickly a cloud the eye is in whitens the view, a share of the puffs round it.</summary>
    private const double Whitens = 0.6;

    private readonly List<Drawn> _drawn = [];
    private MultiMesh _puffs = null!;
    private MultiMeshInstance3D _dust = null!;
    private ShaderMaterial _dustMaterial = null!;
    private MeshInstance3D _whiteout = null!;
    private ShaderMaterial _whiteoutMaterial = null!;
    private float[] _buffer = [];
    private Vector3 _veil = new(0.9f, 0.9f, 0.9f);
    private PuffGround _ground = new((_, _) => double.NegativeInfinity);

    /// <summary>How far a puff off the ground is reckoned above it: too far for the ground to cut it.</summary>
    private const float NoGround = 1e4f;

    /// <summary>A puff as it's drawn this frame: where, how big, how much of it shows, its seed, how
    /// white it is, and how far it is from the eye.</summary>
    private readonly record struct Drawn(Vector3 At, float Radius, float Shows, float Seed, float Snow, float Distance);

    /// <summary>A snow bridge's hole: its top, which marks it, then what's seen down it, the walls and
    /// the snow that fell in, in that order and before the dust over it.</summary>
    private void MakePits()
    {
        var down = GD.Load<Shader>("res://shaders/hazard_pit.gdshader");
        _pitTop = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/hazard_pit_cap.gdshader"), RenderPriority = -3 };
        _pitDown = new ShaderMaterial { Shader = down, RenderPriority = -2 };
        _pitLumps = new ShaderMaterial { Shader = down, RenderPriority = -1 };
        _pitLumps.SetShaderParameter("coloured", 0f);
    }

    /// <summary>The puffs, one soft ball each facing the eye, all in one draw; and the veil over the
    /// view inside a cloud.</summary>
    private void MakeDust()
    {
        _dustMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/hazard_dust.gdshader") };
        _dustMaterial.SetShaderParameter("noise", _still.GetShaderParameter("noise"));
        // A cloud's many grains spread the light round, and a puff is reckoned a metre across.
        _dustMaterial.SetShaderParameter("diffuse", 0.6f);
        _dustMaterial.SetShaderParameter("lamp_nearest", 1f);
        _dustMaterial.SetShaderParameter("lamp_share", 0.7f);
        _puffs = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = new QuadMesh { Size = Vector2.One },
            InstanceCount = PuffRoom,
            VisibleInstanceCount = 0,
        };
        _dust = new MultiMeshInstance3D
        {
            Name = "Dust",
            Multimesh = _puffs,
            MaterialOverride = _dustMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        var drawn = World.Daylight.Look("hazards_dust", 1f) > 0;
        if (drawn)
        {
            AddChild(_dust);
        }
        _buffer = new float[PuffRoom * 16];
        _whiteoutMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://shaders/hazard_whiteout.gdshader"),
            RenderPriority = (int)Material.RenderPriorityMax,
        };
        _whiteout = new MeshInstance3D
        {
            Name = "Whiteout",
            Mesh = new QuadMesh { Size = Vector2.One },
            MaterialOverride = _whiteoutMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            // Over the whole screen wherever the camera looks: never culled.
            CustomAabb = new Aabb(new Vector3(-1e5f, -1e5f, -1e5f), new Vector3(2e5f, 2e5f, 2e5f)),
            Visible = false,
        };
        if (drawn)
        {
            AddChild(_whiteout);
        }
    }

    /// <summary>The dust and the whiteout, if the hazards_dust switch left them out of the scene: they
    /// aren't freed with it.</summary>
    private void FreeDust()
    {
        foreach (var node in new Node?[] { _dust, _whiteout })
        {
            if (node is not null && !node.IsInsideTree() && IsInstanceValid(node))
            {
                node.Free();
            }
        }
    }

    /// <summary>Every show's puffs where they are <paramref name="now"/>, drifting on the wind, the
    /// farthest drawn first; the view whitened as thick as the puffs round <paramref name="eye"/> are.</summary>
    private void DrawDust(double now, Vector3 eye)
    {
        _drawn.Clear();
        if (_shows.Count > 0)
        {
            Light();
        }
        var wind = Wind();
        var thick = 0.0;
        var number = 0;
        foreach (var show in _shows)
        {
            var seconds = show.Seconds(now);
            foreach (var puff in show.Puffs)
            {
                number++;
                if (puff.At(seconds) is not { } at)
                {
                    continue;
                }
                // Born before the picture saw it begin (an avalanche's cloud up the wall): it comes up.
                var appears = puff.Born < 0 ? Math.Clamp(seconds / 0.3, 0, 1) : 1;
                var shows = at.Shows * appears;
                if (shows < 1e-3)
                {
                    continue;
                }
                var drift = wind * (Drifts * (seconds - puff.Born));
                var place = Vector(at.At + drift);
                var distance = place.DistanceTo(eye);
                if (distance < at.Radius)
                {
                    var inside = 1 - distance / at.Radius;
                    thick += shows * inside * inside;
                }
                var seed = number * 0.618034 % 1;
                _drawn.Add(new Drawn(place, (float)at.Radius, (float)shows, (float)seed, (float)puff.Snow, distance));
            }
        }
        if (_drawn.Count == 0)
        {
            _dust.Visible = false;
            _whiteout.Visible = false;
            return;
        }
        // The nearest kept, if there are too many; then the farthest first, each blended over those behind.
        _drawn.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        if (_drawn.Count > MostPuffs)
        {
            _drawn.RemoveRange(MostPuffs, _drawn.Count - MostPuffs);
        }
        var room = (_drawn.Count + PuffRoom - 1) / PuffRoom * PuffRoom;
        if (_puffs.InstanceCount != room)
        {
            _puffs.InstanceCount = room;
            _buffer = new float[room * 16];
        }
        var low = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var high = -low;
        for (var index = 0; index < _drawn.Count; index++)
        {
            var puff = _drawn[_drawn.Count - 1 - index];
            var at = index * 16;
            // Each stood square to the ground under it and sized by its radius, with how far above
            // that ground it is: the shader thins it where the ground cuts it.
            var (above, up) = _ground.Under(puff.At.X, puff.At.Z) is { } under
                ? ((float)(puff.At.Y - under.Height), Vector(under.Normal))
                : (NoGround, Vector3.Up);
            var across = (Vector3.Right - up * up.X).Normalized();
            var ahead = across.Cross(up);
            var size = puff.Radius;
            _buffer[at] = across.X * size;
            _buffer[at + 1] = up.X * size;
            _buffer[at + 2] = ahead.X * size;
            _buffer[at + 3] = puff.At.X;
            _buffer[at + 4] = across.Y * size;
            _buffer[at + 5] = up.Y * size;
            _buffer[at + 6] = ahead.Y * size;
            _buffer[at + 7] = puff.At.Y;
            _buffer[at + 8] = across.Z * size;
            _buffer[at + 9] = up.Z * size;
            _buffer[at + 10] = ahead.Z * size;
            _buffer[at + 11] = puff.At.Z;
            _buffer[at + 12] = above;
            _buffer[at + 13] = puff.Shows;
            _buffer[at + 14] = puff.Seed;
            _buffer[at + 15] = puff.Snow;
            var reach = new Vector3(puff.Radius, puff.Radius, puff.Radius);
            low = low.Min(puff.At - reach);
            high = high.Max(puff.At + reach);
        }
        _puffs.VisibleInstanceCount = _drawn.Count;
        // Godot takes the buffer only whole; the instances past the visible ones aren't drawn.
        _puffs.Buffer = _buffer;
        _puffs.CustomAabb = new Aabb(low, high - low);
        _dust.Visible = true;
        var veil = 1 - Math.Exp(-thick * Whitens);
        if (veil > 0.01 && _walker?.Camera is { } camera)
        {
            _whiteout.GlobalPosition = camera.GlobalPosition - camera.GlobalBasis.Z;
            _whiteoutMaterial.SetShaderParameter("thick", (float)veil);
            _whiteoutMaterial.SetShaderParameter("colour", _veil);
            _whiteout.Visible = true;
        }
        else
        {
            _whiteout.Visible = false;
        }
    }

    /// <summary>The wind the puffs drift on, metres a second, level: the weather's the sky shows,
    /// turning from one to the next as it does (as the ropes feel it).</summary>
    private V3 Wind()
    {
        if (_wind is null || _daylight is null)
        {
            return new V3(0.9, 0, -1.8);
        }
        var hour = _daylight.Hour;
        var turn = _daylight.Turn;
        var share = Math.Clamp(turn.Share, 0, 1);
        var from = _wind.At(hour, turn.From, _seconds);
        var kmh = from + (_wind.At(hour, turn.To, _seconds) - from) * share;
        var (fx, fz) = _wind.Towards(hour, turn.From, _seconds);
        var (tx, tz) = _wind.Towards(hour, turn.To, _seconds);
        var way = new V3(fx + (tx - fx) * share, 0, fz + (tz - fz) * share);
        return way.LengthSquared > 1e-6 ? way.Normalized() * (kmh / 3.6) : V3.Zero;
    }

    /// <summary>The scene's light on the puffs, as the snow in the air has it (Snowfall.cs): the sun's
    /// or the moon's, the sky's and the snow's from all round, and the headlamp's; and the veil's.</summary>
    private void Light()
    {
        if (_daylight is null || _walker is null)
        {
            return;
        }
        var sun = _daylight.Sun;
        var sunLight = sun.Visible ? Linear(sun.LightColor) * sun.LightEnergy : Vector3.Zero;
        var sky = (ShaderMaterial)_daylight.Air.Sky.SkyMaterial;
        var skyLight = sky.GetShaderParameter("sky_light").AsVector3();
        var bounce = sky.GetShaderParameter("bounce").AsVector3();
        var lamp = _walker.Lamp;
        var lampLight = lamp.IsVisibleInTree() ? Linear(lamp.LightColor) * lamp.LightEnergy : Vector3.Zero;
        _dustMaterial.SetShaderParameter("sun_light", sunLight);
        _dustMaterial.SetShaderParameter("sky_light", skyLight);
        _dustMaterial.SetShaderParameter("snow_light", bounce);
        _dustMaterial.SetShaderParameter("lamp_light", lampLight);
        _dustMaterial.SetShaderParameter("lamp_position", lamp.GlobalPosition);
        _dustMaterial.SetShaderParameter("lamp_direction", -lamp.GlobalBasis.Z.Normalized());
        _dustMaterial.SetShaderParameter("lamp_range", lamp.SpotRange);
        _dustMaterial.SetShaderParameter("lamp_cutoff", Mathf.Cos(Mathf.DegToRad(lamp.SpotAngle)));
        _dustMaterial.SetShaderParameter("lamp_rim", lamp.SpotAngleAttenuation);
        _dustMaterial.SetShaderParameter("lamp_decay", lamp.SpotAttenuation);
        // Inside the cloud, its light is all round: the evenly spread share of each light, and the lamp's
        // thrown back at the eye.
        _veil = (sunLight * 0.45f + 0.5f * (1.1f * skyLight + bounce) + lampLight * 0.02f) * 0.9f;
        // Down a crevasse, the sky's light and the snow's, spread evenly, and a little of the sun's.
        var down = sunLight * 0.12f + 0.6f * (skyLight + bounce) + lampLight * 0.05f;
        _pitDown?.SetShaderParameter("light", down);
        foreach (var hole in _holes)
        {
            hole.SetShaderParameter("light", down);
        }
    }

    private static Vector3 Linear(Color colour)
    {
        var linear = colour.SrgbToLinear();
        return new Vector3(linear.R, linear.G, linear.B);
    }
}
