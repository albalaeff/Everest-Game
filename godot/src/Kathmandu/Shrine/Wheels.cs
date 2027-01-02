using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>The wall round the stupa, with a row of prayer wheels in each of its sides, and where a hand lies on it.</summary>
internal sealed partial class Precinct
{
    private readonly WheelRow[] _rows = new WheelRow[BoudhaPlan.Sides];
    private const float HandHigh = (BoudhaPlan.Sill + BoudhaPlan.Lintel) / 2;
    /// <summary>A wheel was set turning: where in the city, and how fast, for the sound.</summary>
    internal event Action<Vector3, float>? Turned;

    /// <summary>The wheels of one side, counted from the south towards the east.</summary>
    internal WheelRow Row(int side) => _rows[side];

    private static Transform3D Side(int side)
    {
        float a = side * Tau / BoudhaPlan.Sides;
        return new(new Basis(Vector3.Up, a), Kit.Way(a) * BoudhaPlan.Wall);
    }

    private void Wall()
    {
        for (int i = 0; i < BoudhaPlan.Sides; i++)
        {
            Put(i == BoudhaPlan.North ? "SideGate" : "Side", Side(i), 24, 85, 700);
            float b = (i + .5f) * Tau / BoudhaPlan.Sides;
            Put(Array.IndexOf(BoudhaSquare.Corners, i) < 0 ? "Pier" : "Nook", new(new Basis(Vector3.Up, b), Kit.Way(b) * 47.84f), 26, 90, 700);
            _rows[i] = new(_kit, _root, Side(i), BoudhaPlan.Wheels(i), HandHigh, BoudhaPlan.Hung) { Turned = (at, speed) => Turned?.Invoke(at, speed) };
        }

        // Facing in from the square, Nepali is on the left and English on the right.
        const float post = (BoudhaPlan.Gate + BoudhaPlan.Half - 3 * BoudhaPlan.Bay) / 2;
        Plaque(-post, "ne", "बौद्धनाथ\nमहाचैत्य",
            "यो नेपालको\nसबैभन्दा ठूलो स्तूप हो।", "श्रद्धालुहरू माने घुमाउँदै\nस्तूपलाई दाहिने पारेर\nपरिक्रमा गर्छन्।");
        Plaque(post, "en", "Boudhanath\nStupa",
            "This is Nepal’s\nlargest stupa.", "Pilgrims circle it\nclockwise, turning\nthe prayer wheels.");
    }

    private void Plaque(float x, string language, string title, string fact, string walk)
    {
        // side_gate in tools/boudha/build.py leaves a 74 × 100 cm painted face at z = .195.
        // Keep the gold display lettering separate from the smaller Laila text.
        var board = Side(BoudhaPlan.North) * At(x, 1.42f, .199f);
        _root.AddChild(new MeshInstance3D
        {
            Name = "Plaque_" + language,
            Transform = board * At(0, 0, -.002f),
            Mesh = new QuadMesh { Size = new(.738f, .998f) },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = GD.Load<Texture2D>("res://textures/kora_plate.svg"),
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
                Roughness = .62f
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = 24
        });
        var titleFace = GD.Load<Font>("res://fonts/YatraOne.ttf");
        var body = GD.Load<Font>("res://fonts/Laila.ttf");
        var ivory = new Color("fff1ce");
        Paint(title, titleFace, new("ffd16e"), .30f, .25f);
        Paint(fact, body, ivory, .015f, .18f);
        Paint(walk, body, ivory, -.27f, .27f);

        // Fit whole shaped lines, keeping the vowel marks and conjuncts with their letters.
        void Paint(string text, Font face, Color ink, float height, float span)
        {
            const int size = 96;
            var bounds = face.GetMultilineStringSize(text, fontSize: size);
            _root.AddChild(new Label3D
            {
                Transform = board * At(0, height, 0),
                Language = language, Text = text, Font = face, FontSize = size,
                PixelSize = Min(.64f / bounds.X, span / bounds.Y),
                Modulate = ink, OutlineSize = 0, Shaded = true, DoubleSided = false,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = 18
            });
        }
    }

    /// <summary>The triangles the wall is drawn with near a point, three corners each, in the city.</summary>
    internal void Outline(List<Vector3> to, Vector3 near, float reach)
    {
        void Take(string part, Transform3D place)
        {
            if ((Centre + place.Origin).DistanceTo(near with { Y = Centre.Y }) > reach + BoudhaPlan.Half) return;
            foreach (var corner in _kit.Part(part, 1).GetFaces()) to.Add(Centre + place * corner);
        }
        for (int i = 0; i < BoudhaPlan.Sides; i++)
        {
            Take(i == BoudhaPlan.North ? "SideGate" : "Side", Side(i));
            float b = (i + .5f) * Tau / BoudhaPlan.Sides;
            Take("Pier", new(new Basis(Vector3.Up, b), Kit.Way(b) * 47.84f));
        }
    }

    /// <summary>A palm on the wall: where it touches, which way the wall faces and the way round, which side of the wall
    /// and how far along it the palm is, and the wheel under it, or -1.</summary>
    internal readonly record struct Palm(Vector3 At, Vector3 Out, Vector3 Onward, int Side, float Along, int Wheel);

    /// <summary>How far somebody stands from the wall's face, the side of it they stand at, which way it faces, and the way round.</summary>
    internal (float Off, int Side, Vector3 Out, Vector3 Onward) Beside(Vector3 at)
    {
        var p = at - Centre;
        int side = ((int)Round(Atan2(p.X, p.Z) / (Tau / BoudhaPlan.Sides)) + BoudhaPlan.Sides) % BoudhaPlan.Sides;
        var way = Kit.Way(side * Tau / BoudhaPlan.Sides);
        // Clockwise seen from above: the wall stays on the right hand.
        return (p.X * way.X + p.Z * way.Z - BoudhaPlan.Wall, side, way, way.Cross(Vector3.Up));
    }

    /// <summary>Where a palm lies on the wall for somebody beside it, so many metres further round than they are. It follows
    /// the wheels, comes out over the brick between the niches and over the piers, and goes round the corners.</summary>
    internal Palm Feel(Vector3 at, float ahead)
    {
        const float half = BoudhaPlan.Half;
        int side = Beside(at).Side;
        float x = (Side(side).AffineInverse() * (at - Centre)).X - ahead;
        if (x < -half) (side, x) = ((side + BoudhaPlan.Sides - 1) % BoudhaPlan.Sides, x + 2 * half);
        else if (x > half) (side, x) = ((side + 1) % BoudhaPlan.Sides, x - 2 * half);
        var (wheel, off) = _rows[side].Nearest(x);
        float z = Mathf.Lerp(_rows[side].Skin(x), .21f, Mathf.SmoothStep(half - .46f, half - .3f, Abs(x)));
        var place = Side(side);
        return new(Centre + place * new Vector3(x, HandHigh, z), place.Basis.Z, -place.Basis.X, side, x, Abs(off) < .15f ? wheel : -1);
    }

    /// <summary>Which way a palm lies on it: flat, with the fingers up and leaning the way it goes.</summary>
    internal static Basis Flat(in Palm palm, float lean)
    {
        var fingers = (Vector3.Up * Cos(lean) + palm.Onward * Sin(lean)).Normalized();
        return new(fingers, -palm.Out, fingers.Cross(-palm.Out));
    }

    /// <summary>The player's hand has moved from one place on the wall to the next.</summary>
    internal void Sweep(in Palm from, in Palm to, float speed)
    {
        if (from.Side == to.Side) _rows[to.Side].Sweep(from.Along, to.Along, speed);
    }

    /// <summary>A pilgrim's hand passes at so many metres a second.</summary>
    internal void Brush(in Palm palm, float speed)
    {
        if (palm.Wheel >= 0) _rows[palm.Side].Brush(palm.Wheel, speed);
    }
}
