using System;
using System.Runtime.InteropServices;
using Everest.Core.Climbers;
using Everest.Core.Ropes;
using Godot;

namespace Everest.Kit;

/// <summary>
/// A rope's tube as the graphics card draws it (<c>rope.gdshader</c>, #453): each point on the
/// rope's line (the vertex), with the way out from it and how far along the rope it is (CUSTOM0),
/// the way along it and the rope's radius (CUSTOM1), how far round it is (CUSTOM2) and its colour;
/// the shader puts it out round the line by the radius, or by a pixel and a half, whichever is
/// more. A fixed line's mesh holds its strand's whole capacity and is written over in place as the
/// rope moves, only as many points as are drawn, the triangles past them folded to nothing.
/// </summary>
public sealed class StrandMesh
{
    private const int Margin = 1;

    private readonly ArrayMesh _mesh;
    private readonly Rid _rid;
    private readonly int _vertexStride;
    private readonly int _positionAt;
    private readonly int _attributeStride;
    private readonly int _customAt0;
    private readonly int _customAt1;
    private readonly int _customAt2;
    private readonly int _indexStride;
    private readonly byte[] _vertices;
    private readonly byte[] _attributes;
    private readonly byte[] _indices;
    private readonly int[] _turned;
    private int _drawnIndices = -1;

    private StrandMesh(ArrayMesh mesh, int points, int[] turned)
    {
        _mesh = mesh;
        _rid = mesh.GetRid();
        _turned = turned;
        var format = (RenderingServer.ArrayFormat)mesh.SurfaceGetFormat(0);
        _vertexStride = (int)RenderingServer.MeshSurfaceGetFormatVertexStride(format, points);
        _positionAt = (int)RenderingServer.MeshSurfaceGetFormatOffset(format, points, (int)Godot.Mesh.ArrayType.Vertex);
        _attributeStride = (int)RenderingServer.MeshSurfaceGetFormatAttributeStride(format, points);
        _customAt0 = (int)RenderingServer.MeshSurfaceGetFormatOffset(format, points, (int)Godot.Mesh.ArrayType.Custom0);
        _customAt1 = (int)RenderingServer.MeshSurfaceGetFormatOffset(format, points, (int)Godot.Mesh.ArrayType.Custom1);
        _customAt2 = (int)RenderingServer.MeshSurfaceGetFormatOffset(format, points, (int)Godot.Mesh.ArrayType.Custom2);
        _indexStride = (int)RenderingServer.MeshSurfaceGetFormatIndexStride(format, points);
        var surface = RenderingServer.MeshGetSurface(_rid, 0);
        _vertices = surface["vertex_data"].AsByteArray();
        _attributes = surface["attribute_data"].AsByteArray();
        _indices = new byte[turned.Length * _indexStride];
    }

    public ArrayMesh Mesh => _mesh;

    /// <summary>A mesh for a strand that moves, its whole capacity, nothing drawn yet.</summary>
    public static StrandMesh Moving(RopeStrand strand)
    {
        var points = strand.Capacity * RopeStrand.Ring;
        var colour = Colours.Linear(strand.Colour);
        var turned = Turned(strand.Index);
        var mesh = Made(strand.Centres, strand.Acrosses, strand.Alongs, strand.Aheads, Filled(points, (float)strand.Radius), strand.Rounds,
            Filled(points, new Color((float)colour.X, (float)colour.Y, (float)colour.Z)), new int[turned.Length]);
        return new StrandMesh(mesh, points, turned);
    }

    /// <summary>A still mesh of strands made as one geometry (<see cref="RopeStrand.Whole"/>,
    /// merged): the anchors' knots.</summary>
    public static ArrayMesh Still(Geometry geometry)
    {
        var count = geometry.Count;
        var colour = geometry["aColor"];
        var colours = new Color[count];
        for (var point = 0; point < count; point++)
        {
            colours[point] = new Color(colour[point, 0], colour[point, 1], colour[point, 2]);
        }
        return Made(geometry[Geometry.Position].Data, geometry["aAcross"].Data, geometry["aAlong"].Data, geometry["aAhead"].Data,
            geometry["aRadius"].Data, geometry["aRound"].Data, colours, Turned(geometry.Index ?? []));
    }

    /// <summary>The strand as it's drawn now: its points written over the mesh's, and, when it's
    /// drawn along more or fewer of them than last time, the triangles to draw. The box the rope is
    /// in, for the eye's culling.</summary>
    public Aabb Write(RopeStrand strand)
    {
        var points = strand.Count * RopeStrand.Ring;
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = -min;
        for (var point = 0; point < points; point++)
        {
            var three = point * 3;
            var centre = new Vector3(strand.Centres[three], strand.Centres[three + 1], strand.Centres[three + 2]);
            min = min.Min(centre);
            max = max.Max(centre);
            var vertex = MemoryMarshal.Cast<byte, float>(_vertices.AsSpan(point * _vertexStride + _positionAt, 12));
            vertex[0] = centre.X;
            vertex[1] = centre.Y;
            vertex[2] = centre.Z;
            var at = point * _attributeStride;
            var first = MemoryMarshal.Cast<byte, float>(_attributes.AsSpan(at + _customAt0, 16));
            first[0] = strand.Acrosses[three];
            first[1] = strand.Acrosses[three + 1];
            first[2] = strand.Acrosses[three + 2];
            first[3] = strand.Alongs[point];
            var second = MemoryMarshal.Cast<byte, float>(_attributes.AsSpan(at + _customAt1, 12));
            second[0] = strand.Aheads[three];
            second[1] = strand.Aheads[three + 1];
            second[2] = strand.Aheads[three + 2];
            MemoryMarshal.Cast<byte, float>(_attributes.AsSpan(at + _customAt2, 4))[0] = strand.Rounds[point];
        }
        if (points > 0)
        {
            RenderingServer.MeshSurfaceUpdateVertexRegion(_rid, 0, 0, _vertices.AsSpan(0, points * _vertexStride));
            RenderingServer.MeshSurfaceUpdateAttributeRegion(_rid, 0, 0, _attributes.AsSpan(0, points * _attributeStride));
        }
        if (strand.Drawn != _drawnIndices)
        {
            WriteIndices(strand.Drawn);
        }
        return points == 0 ? new Aabb() : new Aabb(min, max - min).Grow(Margin);
    }

    /// <summary>The first <paramref name="drawn"/> corners as the strand's, the rest all the first
    /// point: triangles of no size, which draw nothing.</summary>
    private void WriteIndices(int drawn)
    {
        Array.Clear(_indices);
        for (var corner = 0; corner < drawn; corner++)
        {
            if (_indexStride == 2)
            {
                MemoryMarshal.Cast<byte, ushort>(_indices.AsSpan(corner * 2, 2))[0] = (ushort)_turned[corner];
            }
            else
            {
                MemoryMarshal.Cast<byte, int>(_indices.AsSpan(corner * 4, 4))[0] = _turned[corner];
            }
        }
        RenderingServer.MeshSurfaceUpdateIndexRegion(_rid, 0, 0, _indices);
        _drawnIndices = drawn;
    }

    private static ArrayMesh Made(float[] centres, float[] acrosses, float[] alongs, float[] aheads, float[] radii, float[] rounds, Color[] colours, int[] index)
    {
        var count = colours.Length;
        var vertices = new Vector3[count];
        var first = new float[count * 4];
        var second = new float[count * 4];
        for (var point = 0; point < count; point++)
        {
            var three = point * 3;
            vertices[point] = new Vector3(centres[three], centres[three + 1], centres[three + 2]);
            first[point * 4] = acrosses[three];
            first[point * 4 + 1] = acrosses[three + 1];
            first[point * 4 + 2] = acrosses[three + 2];
            first[point * 4 + 3] = alongs[point];
            second[point * 4] = aheads[three];
            second[point * 4 + 1] = aheads[three + 1];
            second[point * 4 + 2] = aheads[three + 2];
            second[point * 4 + 3] = radii[point];
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Godot.Mesh.ArrayType.Color] = colours;
        arrays[(int)Godot.Mesh.ArrayType.Custom0] = first;
        arrays[(int)Godot.Mesh.ArrayType.Custom1] = second;
        arrays[(int)Godot.Mesh.ArrayType.Custom2] = (float[])rounds.Clone();
        arrays[(int)Godot.Mesh.ArrayType.Index] = index;
        var format = Format(Godot.Mesh.ArrayCustomFormat.RgbaFloat, Godot.Mesh.ArrayFormat.FormatCustom0Shift)
            | Format(Godot.Mesh.ArrayCustomFormat.RgbaFloat, Godot.Mesh.ArrayFormat.FormatCustom1Shift)
            | Format(Godot.Mesh.ArrayCustomFormat.RFloat, Godot.Mesh.ArrayFormat.FormatCustom2Shift);
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays, null, null, (Godot.Mesh.ArrayFormat)format);
        return mesh;
    }

    private static long Format(Godot.Mesh.ArrayCustomFormat format, Godot.Mesh.ArrayFormat shift) => (long)format << (int)shift;

    private static T[] Filled<T>(int count, T value)
    {
        var values = new T[count];
        Array.Fill(values, value);
        return values;
    }

    /// <summary>The triangles' corners, each triangle turned round: three.js's fronts as Godot's.</summary>
    internal static int[] Turned(int[] index)
    {
        var corners = (int[])index.Clone();
        for (var corner = 0; corner + 2 < corners.Length; corner += 3)
        {
            (corners[corner + 1], corners[corner + 2]) = (corners[corner + 2], corners[corner + 1]);
        }
        return corners;
    }
}
