using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Core.Hazards;
using Godot;

namespace Everest.Hazards;

/// <summary>
/// A snow bridge's hole handed to Godot (#315): its top, a fan over its ragged edge laid just over
/// the drawn snow, which marks the hole (shaders/hazard_pit_cap.gdshader); and what's seen down it
/// (shaders/hazard_pit.gdshader), the snow's cut edge round it, white going pale blue, then the
/// crevasse it spanned, a slot of blue ice running across the trail, going down into the dark. Each
/// face turned in, to the hole's middle, and wound Godot's way, clockwise as seen from in front.
/// </summary>
public static class PitMeshes
{
    /// <summary>How far over the drawn snow the hole's top lies, in metres.</summary>
    private const double OverSnow = 0.04;

    // The snow's cut edge (alpha 0: in the open) and the crevasse's ice (alpha 1: under the bridge's
    // snow), sRGB.
    private static readonly Color CutTop = new(0.84f, 0.89f, 0.95f, 0);
    private static readonly Color CutBottom = new(0.62f, 0.76f, 0.9f, 0);
    private static readonly Color IceTop = new(0.42f, 0.68f, 0.88f, 1);
    private static readonly Color IceBottom = new(0.04f, 0.12f, 0.24f, 1);

    /// <summary>The hole's top and what's seen down it, and the height of its edge, over the snow
    /// <paramref name="height"/> gives (minus infinity off it: the hole's own height then).</summary>
    public static (ArrayMesh Top, ArrayMesh Down, float Edge) Of(Crumble.Pit pit, Func<double, double, double> height)
    {
        var rim = new List<V3>();
        var sum = 0.0;
        foreach (var corner in pit.Rim)
        {
            var ground = height(corner.X, corner.Z);
            var y = (double.IsFinite(ground) ? Math.Max(ground, pit.Middle.Y - 0.5) : pit.Middle.Y) + OverSnow;
            rim.Add(new V3(corner.X, y, corner.Z));
            sum += y;
        }
        var middleGround = height(pit.Middle.X, pit.Middle.Z);
        var edge = sum / Math.Max(rim.Count, 1);
        var middle = new V3(pit.Middle.X, Math.Max(edge, double.IsFinite(middleGround) ? middleGround + OverSnow : edge), pit.Middle.Z);

        var top = new Builder(edge);
        for (var index = 0; index < rim.Count; index++)
        {
            top.Triangle(middle, rim[index], rim[(index + 1) % rim.Count], V3.Up, Colors.Black, Colors.Black, Colors.Black);
        }

        var down = new Builder(edge);
        // The snow's cut edge round the hole, a little ragged on its way down.
        var low = edge - pit.Snow;
        for (var index = 0; index < rim.Count; index++)
        {
            var a = rim[index];
            var b = rim[(index + 1) % rim.Count];
            var aLow = Out(a, middle, 0.06 * ((index * 7 % 5) - 2)) with { Y = low };
            var bLow = Out(b, middle, 0.06 * ((((index + 1) % rim.Count) * 7 % 5) - 2)) with { Y = low };
            var inward = middle - (a + b) * 0.5;
            inward = new V3(inward.X, 0, inward.Z).Normalized();
            down.Triangle(a, b, bLow, inward, CutTop, CutTop, CutBottom);
            down.Triangle(a, bLow, aLow, inward, CutTop, CutBottom, CutBottom);
        }
        // The crevasse: its two long walls, its ends and its floor, all faced in.
        var floor = edge - pit.Depth;
        var along = pit.Along * pit.Reach;
        var across = pit.Across * pit.Half;
        V3 At(double a, double c, double y) => new V3(middle.X, y, middle.Z) + along * a + across * c;
        void Wall(V3 a, V3 b, V3 inward)
        {
            var aLow = a with { Y = floor };
            var bLow = b with { Y = floor };
            down.Triangle(a, b, bLow, inward, IceTop, IceTop, IceBottom);
            down.Triangle(a, bLow, aLow, inward, IceTop, IceBottom, IceBottom);
        }
        Wall(At(-1, 1, low), At(1, 1, low), -pit.Across);
        Wall(At(1, -1, low), At(-1, -1, low), pit.Across);
        Wall(At(1, 1, low), At(1, -1, low), -pit.Along);
        Wall(At(-1, -1, low), At(-1, 1, low), pit.Along);
        down.Triangle(At(-1, -1, floor), At(1, -1, floor), At(1, 1, floor), V3.Up, IceBottom, IceBottom, IceBottom);
        down.Triangle(At(-1, -1, floor), At(1, 1, floor), At(-1, 1, floor), V3.Up, IceBottom, IceBottom, IceBottom);
        return (top.Mesh(), down.Mesh(), (float)edge);
    }

    /// <summary><paramref name="point"/> moved <paramref name="by"/> metres out from <paramref name="middle"/>, level.</summary>
    private static V3 Out(V3 point, V3 middle, double by)
    {
        var away = new V3(point.X - middle.X, 0, point.Z - middle.Z);
        return away.LengthSquared > 1e-9 ? point + away.Normalized() * by : point;
    }

    /// <summary>Triangles, each point with how far under the hole's edge (<paramref name="edge"/>) it is in UV.x.</summary>
    private sealed class Builder(double edge)
    {
        private readonly List<Vector3> _points = [];
        private readonly List<Vector2> _under = [];
        private readonly List<Vector3> _normals = [];
        private readonly List<Color> _colours = [];

        /// <summary>A triangle facing <paramref name="facing"/>: wound clockwise as seen from there.</summary>
        public void Triangle(V3 a, V3 b, V3 c, V3 facing, Color ca, Color cb, Color cc)
        {
            var turn = (b - a).Cross(c - a);
            if (turn.Dot(facing) > 0)
            {
                (b, c) = (c, b);
                (cb, cc) = (cc, cb);
            }
            var normal = new Vector3((float)facing.X, (float)facing.Y, (float)facing.Z);
            foreach (var (point, colour) in new[] { (a, ca), (b, cb), (c, cc) })
            {
                _points.Add(new Vector3((float)point.X, (float)point.Y, (float)point.Z));
                _normals.Add(normal);
                _colours.Add(colour);
                _under.Add(new Vector2((float)Math.Max(edge - point.Y, 0), 0));
            }
        }

        public ArrayMesh Mesh()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Godot.Mesh.ArrayType.Max);
            arrays[(int)Godot.Mesh.ArrayType.Vertex] = _points.ToArray();
            arrays[(int)Godot.Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Godot.Mesh.ArrayType.Color] = _colours.ToArray();
            arrays[(int)Godot.Mesh.ArrayType.TexUV] = _under.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }
}
