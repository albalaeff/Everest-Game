using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Climbers;

/// <summary>
/// One channel of a mesh's points: <see cref="Size"/> numbers a point, as a three.js
/// <c>BufferAttribute</c> holds them (bones as whole numbers, shares and colours as fractions).
/// </summary>
public sealed class Channel(float[] data, int size)
{
    public float[] Data { get; } = data;
    public int Size { get; } = size;
    public int Count => Data.Length / Size;

    public float this[int point, int component]
    {
        get => Data[point * Size + component];
        set => Data[point * Size + component] = value;
    }

    public V3 Vector(int point) => new(Data[point * Size], Data[point * Size + 1], Data[point * Size + 2]);

    public void Set(int point, V3 value)
    {
        Data[point * Size] = (float)value.X;
        Data[point * Size + 1] = (float)value.Y;
        Data[point * Size + 2] = (float)value.Z;
    }

    public Channel Clone() => new((float[])Data.Clone(), Size);

    /// <summary>A channel of <paramref name="count"/> points, each the same numbers.</summary>
    public static Channel Filled(int count, params float[] value)
    {
        var data = new float[count * value.Length];
        for (var point = 0; point < count; point++)
        {
            value.CopyTo(data, point * value.Length);
        }
        return new Channel(data, value.Length);
    }
}

/// <summary>
/// A mesh's points, by channel, and its triangles' corners: what today's 3D game builds as a
/// three.js <c>BufferGeometry</c> (<c>position</c>, <c>normal</c>, <c>aColor</c>, <c>skinIndex</c>...),
/// built and moved the same way, for the engine to draw.
/// </summary>
public sealed class Geometry
{
    public const string Position = "position";
    public const string Normal = "normal";
    public const string Uv = "uv";
    public const string Tangent = "tangent";
    public const string Colour = "color";
    public const string Bones = "skinIndex";
    public const string Weights = "skinWeight";

    private readonly List<string> _order = [];
    private readonly Dictionary<string, Channel> _channels = [];

    /// <summary>The triangles' corners, three a triangle; none: each three points a triangle.</summary>
    public int[]? Index { get; set; }

    public int Count => _channels.TryGetValue(Position, out var position) ? position.Count : 0;

    public int Triangles => (Index?.Length ?? Count) / 3;

    public IReadOnlyList<string> Names => _order;

    public Channel this[string name] =>
        _channels.TryGetValue(name, out var channel) ? channel : throw new KeyNotFoundException($"No {name} in the geometry");

    public bool Has(string name) => _channels.ContainsKey(name);

    public Geometry Set(string name, Channel channel)
    {
        if (!_channels.ContainsKey(name))
        {
            _order.Add(name);
        }
        _channels[name] = channel;
        return this;
    }

    public Geometry Set(string name, float[] data, int size) => Set(name, new Channel(data, size));

    public void Remove(string name)
    {
        if (_channels.Remove(name))
        {
            _order.Remove(name);
        }
    }

    public Geometry Clone()
    {
        var clone = new Geometry { Index = Index is null ? null : (int[])Index.Clone() };
        foreach (var name in _order)
        {
            clone.Set(name, _channels[name].Clone());
        }
        return clone;
    }

    /// <summary>The points moved by <paramref name="matrix"/>, as three.js's <c>applyMatrix4</c>:
    /// places as points, normals by the inverse transpose and made unit again, tangents as
    /// directions.</summary>
    public Geometry Apply(Affine matrix)
    {
        if (_channels.TryGetValue(Position, out var position))
        {
            for (var point = 0; point < position.Count; point++)
            {
                position.Set(point, matrix.Point(position.Vector(point)));
            }
        }
        if (_channels.TryGetValue(Normal, out var normal))
        {
            var normals = matrix.Inverse().Transposed();
            for (var point = 0; point < normal.Count; point++)
            {
                normal.Set(point, normals.Direction(normal.Vector(point)).Normalized());
            }
        }
        if (_channels.TryGetValue(Tangent, out var tangent))
        {
            for (var point = 0; point < tangent.Count; point++)
            {
                var way = matrix.TurnedWay(tangent.Vector(point));
                tangent[point, 0] = (float)way.X;
                tangent[point, 1] = (float)way.Y;
                tangent[point, 2] = (float)way.Z;
            }
        }
        return this;
    }

    /// <summary>Each triangle turned the other way round, its front the other side.</summary>
    public void Flip()
    {
        if (Index is null)
        {
            throw new InvalidOperationException("Only an indexed geometry turns its triangles");
        }
        for (var corner = 0; corner < Index.Length; corner += 3)
        {
            (Index[corner + 1], Index[corner + 2]) = (Index[corner + 2], Index[corner + 1]);
        }
    }

    /// <summary>The geometries as one, as three.js's <c>mergeGeometries</c>: each must carry the
    /// same channels, and all be indexed or none.</summary>
    public static Geometry Merge(IReadOnlyList<Geometry> pieces)
    {
        if (pieces.Count == 0)
        {
            throw new ArgumentException("Nothing to merge");
        }
        var first = pieces[0];
        var indexed = first.Index is not null;
        foreach (var piece in pieces)
        {
            if ((piece.Index is not null) != indexed)
            {
                throw new ArgumentException("All the pieces indexed, or none");
            }
            if (piece._order.Count != first._order.Count || piece._order.Any(name => !first.Has(name)))
            {
                throw new ArgumentException($"The pieces carry different channels: {string.Join(",", first._order)} and {string.Join(",", piece._order)}");
            }
        }
        var merged = new Geometry();
        foreach (var name in first._order)
        {
            var size = first[name].Size;
            var data = new float[pieces.Sum(piece => piece[name].Data.Length)];
            var at = 0;
            foreach (var piece in pieces)
            {
                var channel = piece[name];
                if (channel.Size != size)
                {
                    throw new ArgumentException($"The pieces' {name} differ in size");
                }
                channel.Data.CopyTo(data, at);
                at += channel.Data.Length;
            }
            merged.Set(name, data, size);
        }
        if (indexed)
        {
            var index = new int[pieces.Sum(piece => piece.Index!.Length)];
            var at = 0;
            var offset = 0;
            foreach (var piece in pieces)
            {
                foreach (var corner in piece.Index!)
                {
                    index[at++] = corner + offset;
                }
                offset += piece.Count;
            }
            merged.Index = index;
        }
        return merged;
    }

    /// <summary>Each point's tangent and handedness (<c>tangent</c>, four numbers), as three.js's
    /// <c>computeTangents</c> works them out from the texture places.</summary>
    public void ComputeTangents()
    {
        if (Index is null || !Has(Position) || !Has(Normal) || !Has(Uv))
        {
            throw new InvalidOperationException("Tangents need the corners, places, normals and texture places");
        }
        var position = this[Position];
        var normal = this[Normal];
        var uv = this[Uv];
        var count = position.Count;
        var tan1 = new V3[count];
        var tan2 = new V3[count];
        var used = new bool[count];
        for (var corner = 0; corner < Index.Length; corner += 3)
        {
            int a = Index[corner], b = Index[corner + 1], c = Index[corner + 2];
            used[a] = used[b] = used[c] = true;
            var vA = position.Vector(a);
            var vB = position.Vector(b) - vA;
            var vC = position.Vector(c) - vA;
            double uA = uv[a, 0], wA = uv[a, 1];
            double uB = uv[b, 0] - uA, wB = uv[b, 1] - wA;
            double uC = uv[c, 0] - uA, wC = uv[c, 1] - wA;
            var r = 1.0 / (uB * wC - uC * wB);
            if (!double.IsFinite(r))
            {
                continue;
            }
            var sdir = (vB * wC + vC * -wB) * r;
            var tdir = (vC * uB + vB * -uC) * r;
            tan1[a] += sdir;
            tan1[b] += sdir;
            tan1[c] += sdir;
            tan2[a] += tdir;
            tan2[b] += tdir;
            tan2[c] += tdir;
        }
        var tangents = new float[count * 4];
        for (var point = 0; point < count; point++)
        {
            if (!used[point])
            {
                continue;
            }
            var n = normal.Vector(point);
            var t = tan1[point];
            var along = (t - n * n.Dot(t)).Normalized();
            var w = n.Cross(t).Dot(tan2[point]) < 0 ? -1f : 1f;
            tangents[point * 4] = (float)along.X;
            tangents[point * 4 + 1] = (float)along.Y;
            tangents[point * 4 + 2] = (float)along.Z;
            tangents[point * 4 + 3] = w;
        }
        Set(Tangent, tangents, 4);
    }

    /// <summary>The box round its points.</summary>
    public (V3 Min, V3 Max) Bounds()
    {
        var position = this[Position];
        var min = new V3(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
        var max = -min;
        for (var point = 0; point < position.Count; point++)
        {
            var at = position.Vector(point);
            min = min.Min(at);
            max = max.Max(at);
        }
        return (min, max);
    }
}

/// <summary>Colours as three.js keeps them: given as sRGB numbers (<c>0xc8321f</c>), worked in linear
/// light.</summary>
public static class Colours
{
    /// <summary>A channel of an sRGB colour, 0 to 1, in linear light.</summary>
    public static double Linear(double srgb) =>
        srgb < 0.04045 ? srgb * 0.0773993808 : Math.Pow(srgb * 0.9478672986 + 0.0521327014, 2.4);

    /// <summary>An sRGB colour as linear light, red, green and blue.</summary>
    public static V3 Linear(int hex) => new(
        Linear(((hex >> 16) & 255) / 255.0),
        Linear(((hex >> 8) & 255) / 255.0),
        Linear((hex & 255) / 255.0));
}
