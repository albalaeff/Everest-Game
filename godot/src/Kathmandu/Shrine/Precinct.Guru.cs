using System;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;
using static Everest.Core.Kathmandu.GuruPlan;
using static Everest.Kathmandu.Shrine.GuruJoinery.Finish;

namespace Everest.Kathmandu.Shrine;

internal sealed partial class Precinct
{
    private const string Oxblood = "872c23", Vermilion = "b4432a", Saffron = "e5ae53", Indigo = "214b66",
        Teal = "1e7272", Leaf = "efbc58", Umber = "4a231f", Ivory = "f6e6bd", Slate = "5a4541", Sand = "c68b66";
    private readonly Node3D _guru = new() { Name = "GuruLhakhang" };
    private readonly Node3D _hall = new() { Name = "Hall", Position = Vector3.Up * Porch };
    private readonly Node3D _chapel = new() { Name = "UpperRoom", Position = Vector3.Up * Balcony };
    private readonly Node3D _terrace = new() { Name = "LampCourt", Position = Vector3.Up * RoofY };
    private readonly StaticBody3D _slopes = new() { Name = "Flights", CollisionLayer = 4, CollisionMask = 0 };
    internal StaticBody3D Treads { get; } = new() { Name = "Treads", CollisionLayer = 2, CollisionMask = 0 };
    private readonly StaticBody3D _walls = new() { Name = "Joinery" };
    private Transform3D _toHouse;
    private StandardMaterial3D _roofStone = null!;
    private GuruJoinery _j = null!;

    internal bool GuruPanelsClear() => _j.PanelsClear();

    internal Vector3 InGuru(Vector3 world) => _toHouse * world;
    internal static bool InHouse(Vector3 p) => Abs(p.X) < HalfWidth && p.Z is >= -7.8f and <= .72f && p.Y < 14;

    private void Guru(Transform3D frame)
    {
        _j = new(_guru);
        _root.AddChild(_guru);
        _guru.Transform = frame;
        _toHouse = new Transform3D(frame.Basis, Centre + frame.Origin).AffineInverse();
        foreach (var node in new Node3D[] { _hall, _chapel, _terrace, _walls, Treads, _slopes }) _guru.AddChild(node);
        // The shell and the two landings are real slabs. Never span the stair opening.
        Slab(-HalfWidth, HalfWidth, -7.8f, 0, Porch, "b06d4b", .38f);
        Slab(-HalfWidth, Divider, -7.8f, 0, Balcony, "bf7856");
        Slab(Divider, HalfWidth, -Front, 0, Balcony, Sand);
        Slab(-HalfWidth, Divider, -7.8f, 0, RoofY, Slate);
        Slab(Divider, HalfWidth, -Front, 0, RoofY, Slate);
        ShellWall(new(-.90f, 5.31f, -7.69f), new(14.6f, 10.22f, .22f), "e5cba8");
        ShellWall(new(7.94f, 5.31f, -7.69f), new(.52f, 10.22f, .22f), "e5cba8");
        float low = .20f;
        foreach (float level in new[] { Porch, Balcony })
        {
            float sill = level + 3.49f;
            ShellWall(new(7.04f, (low + sill) / 2, -7.69f), new(1.28f, sill - low, .22f), "b9553e");
            Window(7.04f, sill, -7.69f, 1.28f, 1.23f, 2, true);
            low = sill + 1.23f;
        }
        ShellWall(new(7.04f, (low + RoofY) / 2, -7.69f), new(1.28f, RoofY - low, .22f), "b9553e");
        foreach (int s in new[] { -1, 1 })
        {
            // The plaster returns 12 mm past the plinth at the front corners.
            Hit(new(s * 8.1f, 5.31f, -3.79f), new(.20f, 10.22f, 7.58f));
            ShellBlock(new(s * 8.1f, 5.31f, -3.784f), new(.20f, 10.22f, 7.592f), Saffron);
            ShellWall(new(s * Divider, 5.28f, -4.81f), new(.2f, 9.88f, 5.54f), "af5740");
        }
        // The neighbouring great wheel is already a separate, working room.
        ShellWall(new(-6.17f, 5.28f, -2.15f), new(3.66f, 9.88f, .22f), Saffron);
        foreach (float y in new[] { Porch, Balcony })
        {
            Slab(4.34f, 5.82f, -7.58f, -Rear, y + 2.34f, Sand);
            Slab(6.46f, 8, -7.58f, -Rear, y + 2.70f, Sand);
        }
        _j.Mount(_guru, "Structure", 900);
        Stair(Entrance);
        _j.Mount(_guru, "Entrance", 165);
        foreach (var f in Flights) Stair(f);
        // Stop before the void under the returning flight and over the last upward run.
        Wall(new(Right, Porch + 1.36f, -2.14f), new(1.84f, 2.72f, .15f), "bb735b");
        Rail(new(4.34f, RoofY, -2.09f), new(Spine, RoofY, -2.09f), Vector3.Zero, 5);
        Hit(new(5.24f, RoofY + .49f, -2.09f), new(1.8f, .98f, .085f));
        _j.Mount(_guru, "Steps", 37);
        Frontage();
        Room(_hall, Porch, false);
        Room(_chapel, Balcony, true);
        GuruArt(_hall, _chapel);
        LampCourt();
        TeachingWheel(frame);
    }

    private void Hit(Vector3 at, Vector3 size, Basis? axes = null, StaticBody3D? body = null) =>
        (body ?? _walls).AddChild(new CollisionShape3D { Transform = new(axes ?? Basis.Identity, at), Shape = new BoxShape3D { Size = size } });

    private void Wall(Vector3 at, Vector3 size, string colour, Vector3? facing = null)
    {
        _j.Box(at, facing ?? size, colour, Stone);
        Hit(at, size);
    }

    // Only the permanent masonry can hide the city behind it. Inset each
    // occluder inside its own block so the windows and stairwell stay open.
    private void ShellWall(Vector3 at, Vector3 size, string colour)
    {
        Hit(at, size);
        ShellBlock(at, size, colour);
    }

    private void ShellBlock(Vector3 at, Vector3 size, string colour)
    {
        _j.Box(at, size, colour, Stone);
        _guru.AddChild(new OccluderInstance3D
        {
            Position = at, Occluder = new BoxOccluder3D { Size = size - Vector3.One * .04f }
        });
    }

    private void Slab(float x0, float x1, float z0, float z1, float y, string colour, float depth = .20f)
    {
        // Keep the original floor support. Above the plinth the floor finish
        // stops at the inner wall faces. The plinth projects below the plaster.
        Hit(new((x0 + x1) / 2, y - depth / 2, (z0 + z1) / 2), new(x1 - x0, depth, z1 - z0));
        if (y == Porch)
        {
            x0 -= .02f;
            x1 += .02f;
            z0 -= .02f;
        }
        else if (y == Balcony || y == RoofY)
        {
            x0 = Max(x0, -8);
            x1 = Min(x1, 8);
            z0 = Max(z0, -7.58f);
            z1 += .02f;
        }
        ShellBlock(new((x0 + x1) / 2, y - depth / 2, (z0 + z1) / 2), new(x1 - x0, depth, z1 - z0), colour);
    }

    private void Stair(Flight f)
    {
        var yaw = new Basis(Vector3.Up, f.Way switch { Direction.Across => -PI / 2, Direction.Out => PI, _ => 0 });
        var start = new Vector3(f.X, f.Base, f.Z);
        Vector3 Point(float x, float y, float along) => start + yaw * new Vector3(x, y, -along);
        float lift = f.Top - f.Base;
        float length = Sqrt(lift * lift + f.Run * f.Run);
        var slope = yaw * new Basis(Vector3.Right, Atan2(lift, f.Run));
        var middle = Point(0, lift / 2, f.Run / 2);
        // Only the capsule rides the continuous carrier. Foot rays see level tread tops.
        Hit(middle - slope.Y * .095f, new(f.Width + .04f, .19f, length + .025f), slope, _slopes);
        // Let the stone overhang the support by 20 mm on each side. Flush
        // sides put two different colours in the same plane through the rails.
        // The short crossing also meets the front face of the return landing.
        float width = f.Way == Direction.Across ? f.Width - .02f : f.Width;
        _j.Box(middle - slope.Y * .11f, new(width, .21f, length), "b66851", Stone, slope);
        for (int i = 0; i < f.Count; i++)
        {
            float up = (i + 1) * f.Rise, along = i * f.Going;
            var size = new Vector3(f.Width + .04f, f.Rise + .055f, f.Going);
            var centre = Point(0, up - size.Y / 2, along + f.Going / 2);
            Hit(centre, size, yaw, Treads);
            _j.Box(centre, size, i % 3 == 0 ? "ca9074" : "cf9677", Stone, yaw);
            _j.Box(Point(0, up - .027f, along + .008f), new(f.Width + .045f, .05f, .054f), "996448", Stone, yaw);
            _j.Rod(Point(-f.Width / 2, up - .015f, along - .017f), Point(f.Width / 2, up - .015f, along - .017f), .028f, "e1b590", Stone);
        }
        if (f.Way == Direction.Across || f == Entrance) return;
        // Two independent rails along the spine prevent stepping from the high run to the low one.
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * (f.Width / 2 - .022f);
            var a = Point(x, 0, 0);
            var b = Point(x, lift, f.Run);
            if (Abs(a.X - Spine) > .26f)
            {
                float wall = a.X < Spine ? 4.362f : 7.968f;
                var at = middle with { X = wall };
                _j.Box(at + Vector3.Up * .346f, new(.032f, .369f, length), "973d2b", Paint, slope);
                _j.Box(at + Vector3.Up * .58f, new(.046f, .054f, length), "d69a62", Timber, slope);
            }
            Rail(a, b, Vector3.Up * f.Rise, f.Count);
            Hit((a + b) / 2 + Vector3.Up * .5f, new(.081f, .92f, length), slope);
        }
    }

    private void Rail(Vector3 a, Vector3 b, Vector3 treadRise, int divisions)
    {
        const string steel = "b6b7b6";
        for (int i = 0; i < divisions; i++)
        {
            if (i % 3 != 0 && i != divisions - 1) continue;
            var mid = a.Lerp(b, (i + .5f) / divisions);
            var shoe = mid + treadRise * .5f;
            _j.Rod(shoe, mid + Vector3.Up * .98f, .044f, steel);
            _j.Turned(shoe + Vector3.Up * .017f, .106f, .034f, "8d8b85", Steel);
            _j.Oval(mid + Vector3.Up * .945f, new(.065f, .062f, .065f), steel, Steel);
            // Seated flange and two fixing heads, then the ferrule just
            // beneath the timber grip. The shoe itself rests on the tread.
            _j.Turned(shoe + Vector3.Up * .048f, .067f, .036f, "8f9398", Steel);
            foreach (int sign in new[] { -1, 1 })
                _j.Turned(shoe + Vector3.Up * .038f + ((b - a) with { Y = 0 }).Normalized() * (.039f * sign),
                    .013f, .012f, "4f5257", Steel);
            foreach (float h in new[] { .31f, .51f, .71f, .904f })
                _j.Turned(mid + Vector3.Up * h, h > .90f ? .065f : .055f, .044f, "a3a8a5", Steel);
        }
        foreach (float h in new[] { .31f, .51f, .71f, .98f })
        {
            bool grip = h > .9f;
            _j.Rod(a + Vector3.Up * h, b + Vector3.Up * h, grip ? .075f : .019f,
                grip ? "342526" : steel, grip ? Timber : Steel);
            if (grip)
                foreach (var end in new[] { a, b })
                {
                    var at = end + Vector3.Up * h;
                    var inward = ((a + b) * .5f - end).Normalized();
                    _j.Oval(at, Vector3.One * .078f, "503833", Timber);
                    _j.Rod(at + inward * .031f, at + inward * .061f, .081f, "b79257", Gold);
                }
        }
    }

    internal void Shelter(RainCover rain)
    {
        var world = _toHouse.AffineInverse();
        void Cover(float x, float y, float z, float width, float depth) =>
            rain.Add(world * new Vector3(x, y, z), world.Basis, width, depth);
        Cover(0, RoofY, -3.85f, 16.5f, 7.94f);
        foreach (var (edge, width) in _guruEaves)
            Cover(edge.X, edge.Y, edge.Z / 2, width, edge.Z);
        Cover(6.18f, RoofY + 2.84f, -3.95f, 4.12f, 7.75f);
        Cover(-.96f, RoofY + 3.0f, -6.06f, 10.5f, 3.96f);
        Cover(-7.03f, RoofY + 2.26f, -4.98f, 2.13f, 5.14f);
    }

    private void GuruView(Vector3 view, CityDay day)
    {
        var p = InGuru(view);
        // A window or doorway can be seen from outside. Cull only behind a whole opaque slab.
        bool inStack = InHouse(p) && p.Z < -.15f;
        _hall.Visible = !inStack || p.Y < Balcony;
        _chapel.Visible = !inStack || p.Y is > Balcony - .3f and < RoofY;
        _roofStone.Roughness = .79f - .46f * day.Wetness;
        _roofStone.AlbedoColor = new Color("94816e").Darkened(.23f * day.Wetness);
    }
}
