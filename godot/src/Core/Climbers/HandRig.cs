using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Climbers;

/// <summary>
/// A hand's skeleton and its skin (#342, today's <c>HandRig</c>): the scanned hand
/// (<see cref="HandScan"/>), its points weighted to its bones (the arm; the hand, about the wrist;
/// each finger's three from its knuckle, and the thumb's from its root), posed by turning each bone
/// about its joint, and its skin laid over the bones on the CPU, so what the hand touches can be
/// tested point by point. Everything in the hand's own frame, in metres: its origin the wrist's
/// joint, the fingers up <c>y</c>, the palm facing <c>z</c>, the thumb towards <c>x</c> (a right
/// hand; a left one is the same, mirrored).
/// </summary>
public sealed class HandRig
{
    /// <summary>The fingers, the index first.</summary>
    public static readonly string[] Fingers = ["index", "middle", "ring", "pinky"];

    /// <summary>How far each of a finger's joints bends, radians from straight: its knuckle, its
    /// middle joint and its last; back (a finger bent backwards) and forwards. A thumb's two outer
    /// joints likewise.</summary>
    private static readonly (double Back, double Forwards)[] FingerBends = [(-0.3, 1.57), (0, 1.85), (-0.1, 1.4)];
    private static readonly (double Back, double Forwards)[] ThumbBends = [(-0.4, 1.0), (-0.35, 1.4)];

    private readonly Dictionary<string, int> _index = [];
    private readonly float[] _positions;
    private readonly float[] _normals;
    private readonly float[] _bones;
    private readonly float[] _shares;
    /// <summary>Each joint's bend axis as the hand rests: turning about it by a positive angle
    /// closes the finger.</summary>
    private readonly V3[] _bendAxes;
    /// <summary>How bent each joint is as the hand rests, radians from straight.</summary>
    private readonly double[] _restBends;

    public HandRig(Geometry geometry, IReadOnlyList<HandBone> bones)
    {
        Bones = bones;
        for (var place = 0; place < bones.Count; place++)
        {
            _index[bones[place].Name] = place;
        }
        Turns = bones.Select(_ => Quat.Identity).ToArray();
        Matrices = bones.Select(_ => Affine.Identity).ToArray();
        _positions = (float[])geometry[Geometry.Position].Data.Clone();
        _normals = (float[])geometry[Geometry.Normal].Data.Clone();
        _bones = geometry[Geometry.Bones].Data;
        _shares = geometry[Geometry.Weights].Data;
        var wrist = Joint("hand");
        Along = (Joint("middle1") - wrist).Normalized();
        var across = Joint("index1") - Joint("pinky1");
        Palmar = across.Cross(Along).Normalized();
        // The palm faces the side the fingers curl to: the fingertips are that way of their knuckles.
        if ((Joint("middle3") - Joint("middle1")).Dot(Palmar) < 0)
        {
            Palmar = -Palmar;
        }
        Across = Along.Cross(Palmar).Normalized();
        // The thumb closes across the palm, towards the middle finger's knuckle.
        var thumbPalmar = Joint("middle1") - Joint("thumb2");
        _bendAxes = bones.Select((bone, place) =>
        {
            var towards = bone.Name.StartsWith("thumb", StringComparison.Ordinal) ? thumbPalmar : Palmar;
            var axis = Direction(place).Cross(towards);
            return axis.LengthSquared < 1e-12 ? Across : axis.Normalized();
        }).ToArray();
        _restBends = bones.Select((bone, place) =>
        {
            if (bone.Parent < 1)
            {
                return 0;
            }
            // A knuckle's bend is from the line of its bone in the palm, from the wrist.
            var before = bones[bone.Parent].Name == "hand" ? (Joint(bone.Name) - wrist).Normalized() : Direction(bone.Parent);
            var way = Direction(place);
            var angle = before.AngleTo(way);
            return before.Cross(way).Dot(_bendAxes[place]) < 0 ? -angle : angle;
        }).ToArray();
        Update();
    }

    public IReadOnlyList<HandBone> Bones { get; }

    /// <summary>Each bone's turn about its joint, in the hand's frame as it rests; and where it
    /// has taken the hand's points, from the root out.</summary>
    public Quat[] Turns { get; }
    public Affine[] Matrices { get; }

    /// <summary>The palm's own directions as it rests: along it from the wrist to the middle
    /// finger's knuckle, across it from the little finger to the index, and out of its face.</summary>
    public V3 Along { get; }
    public V3 Across { get; }
    public V3 Palmar { get; }

    /// <summary>How many points the skin has.</summary>
    public int Count => _positions.Length / 3;

    /// <summary>A bone's place in the list, by its name.</summary>
    public int Bone(string name) =>
        _index.TryGetValue(name, out var place) ? place : throw new KeyNotFoundException($"The hand has no bone {name}");

    /// <summary>Where a bone's joint is as the hand rests.</summary>
    public V3 Joint(string name) => Bones[Bone(name)].Joint;

    /// <summary>Where a bone's joint is as the hand is posed.</summary>
    public V3 Posed(string name)
    {
        var place = Bone(name);
        return Matrices[place].Point(Bones[place].Joint);
    }

    /// <summary>The way a bone runs as the hand rests, from its joint to the next one out; the last
    /// bone of a finger runs the way the one before it does, towards the fingertip.</summary>
    public V3 Direction(int place)
    {
        if (place < 0 || place >= Bones.Count)
        {
            return V3.Up;
        }
        var bone = Bones[place];
        if (bone.Name is "hand" or "arm")
        {
            return Along;
        }
        foreach (var next in Bones)
        {
            if (next.Parent == place)
            {
                return (next.Joint - bone.Joint).Normalized();
            }
        }
        return Direction(bone.Parent);
    }

    /// <summary>How far a finger is spread as the hand rests: its first bone's angle about the
    /// palm's face from the palm's length, towards the thumb.</summary>
    public double Splay(string finger)
    {
        var way = Direction(Bone($"{finger}1"));
        return Math.Atan2(way.Dot(Across), way.Dot(Along));
    }

    /// <summary>The axis a finger's or the thumb's joint bends about as the hand rests.</summary>
    public V3 BendAxis(string name) => _bendAxes[Bone(name)];

    /// <summary>How bent a joint is as the hand rests, from straight.</summary>
    public double RestBend(string name) => _restBends[Bone(name)];

    /// <summary>How far a joint may bend from the way it rests, back (negative) and forwards: a
    /// hand's range, less what it's bent already.</summary>
    public (double Low, double High) Range(string name)
    {
        var thumb = name.StartsWith("thumb", StringComparison.Ordinal);
        var digit = name.Length > 0 && char.IsAsciiDigit(name[^1]) ? name[^1] - '0' : -1;
        var joint = digit < 0 ? -1 : digit - (thumb ? 2 : 1);
        var bends = thumb ? ThumbBends : FingerBends;
        if (joint < 0 || joint >= bends.Length)
        {
            return (-Math.PI, Math.PI);
        }
        var rest = RestBend(name);
        return (bends[joint].Back - rest, bends[joint].Forwards - rest);
    }

    /// <summary>Bends a joint <paramref name="angle"/> from the way it rests, within its range,
    /// and turns the knuckle <paramref name="spread"/> about the palm's face, towards the thumb; the
    /// bones' places want an <see cref="Update"/>.</summary>
    public void Bend(string name, double angle, double spread = 0)
    {
        var place = Bone(name);
        var (low, high) = Range(name);
        var turn = Quat.FromAxisAngle(BendAxis(name), Math.Clamp(angle, low, high));
        if (spread != 0)
        {
            turn = Quat.FromAxisAngle(Palmar, spread) * turn;
        }
        Turns[place] = turn;
    }

    /// <summary>How far a joint is bent now from the way it rests, about its bend axis.</summary>
    public double Bent(string name)
    {
        var turn = Turns[Bone(name)];
        var sin = new V3(turn.X, turn.Y, turn.Z).Dot(BendAxis(name));
        return 2 * Math.Atan2(sin, turn.W);
    }

    /// <summary>Every bone where its parent's turn and its own take it: about its joint, from the
    /// root out.</summary>
    public void Update()
    {
        for (var place = 0; place < Bones.Count; place++)
        {
            var (_, parent, joint) = Bones[place];
            var matrix = Affine.Translation(joint.X, joint.Y, joint.Z) * Affine.Rotation(Turns[place]) * Affine.Translation(-joint.X, -joint.Y, -joint.Z);
            Matrices[place] = parent >= 0 ? Matrices[parent] * matrix : matrix;
        }
    }

    /// <summary>Where a point of the skin is as the hand is posed.</summary>
    public V3 Point(int vertex)
    {
        var rest = new V3(_positions[vertex * 3], _positions[vertex * 3 + 1], _positions[vertex * 3 + 2]);
        var into = V3.Zero;
        for (var k = 0; k < 4; k++)
        {
            double share = _shares[vertex * 4 + k];
            if (share == 0)
            {
                continue;
            }
            into += Matrices[(int)_bones[vertex * 4 + k]].Point(rest) * share;
        }
        return into;
    }

    /// <summary>Lays the skin over the bones as they're posed, into <paramref name="geometry"/>'s
    /// points and normals: every point, or those listed.</summary>
    public void Skin(Geometry geometry, IReadOnlyList<int>? only = null)
    {
        var position = geometry[Geometry.Position];
        var normal = geometry[Geometry.Normal];
        var count = only?.Count ?? Count;
        for (var k = 0; k < count; k++)
        {
            var vertex = only?[k] ?? k;
            position.Set(vertex, Point(vertex));
            var rest = new V3(_normals[vertex * 3], _normals[vertex * 3 + 1], _normals[vertex * 3 + 2]);
            var sum = V3.Zero;
            for (var n = 0; n < 4; n++)
            {
                double share = _shares[vertex * 4 + n];
                if (share == 0)
                {
                    continue;
                }
                sum += Matrices[(int)_bones[vertex * 4 + n]].TurnedWay(rest) * share;
            }
            normal.Set(vertex, sum.Normalized());
        }
    }

    /// <summary>The points a bone carries some of: its link of the finger, and where it joins the
    /// next.</summary>
    public int[] Link(string name)
    {
        var place = Bone(name);
        var found = new List<int>();
        for (var vertex = 0; vertex < Count; vertex++)
        {
            for (var k = 0; k < 4; k++)
            {
                if ((int)_bones[vertex * 4 + k] == place && _shares[vertex * 4 + k] >= 0.05)
                {
                    found.Add(vertex);
                    break;
                }
            }
        }
        return [.. found];
    }

    /// <summary>The points carried mostly by the bones named and those beyond them: a finger's, or
    /// the thumb's.</summary>
    public int[] PointsOf(IEnumerable<string> names)
    {
        var places = new HashSet<int>();
        foreach (var name in names)
        {
            var start = Bone(name);
            places.Add(start);
            for (var place = 0; place < Bones.Count; place++)
            {
                for (var up = Bones[place].Parent; up >= 0; up = Bones[up].Parent)
                {
                    if (up == start)
                    {
                        places.Add(place);
                    }
                }
            }
        }
        var found = new List<int>();
        for (var vertex = 0; vertex < Count; vertex++)
        {
            var share = 0.0;
            for (var k = 0; k < 4; k++)
            {
                if (places.Contains((int)_bones[vertex * 4 + k]))
                {
                    share += _shares[vertex * 4 + k];
                }
            }
            if (share > 0.02)
            {
                found.Add(vertex);
            }
        }
        return [.. found];
    }
}
