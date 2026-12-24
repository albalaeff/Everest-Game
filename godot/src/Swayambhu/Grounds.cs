using System;
using System.Collections.Generic;
using Everest.Core.Swayambhu;
using Everest.Kathmandu.Shrine;
using Godot;
using static System.MathF;

namespace Everest.Swayambhu;

using Kit = Everest.Kathmandu.Shrine.Kit;

/// <summary>What a line of the temple is to a monkey.</summary>
internal enum LineKind { Ledge, Rail, Flags }

/// <summary>A narrow thing to walk along, sit on, slide down or hang from.</summary>
internal sealed record Line(LineKind Kind, Vector3[] Points, float Radius);

/// <summary>Swayambhu's hill and everything built on it. Each file builds one part; this one holds what they share.</summary>
internal sealed partial class Grounds
{
    private readonly Node3D _root;
    private readonly Forge _f;
    private readonly Random _dice = new(365);
    private readonly Finishes _finishes;
    private readonly FlagLines _flags;
    private readonly Fires _fires;

    internal readonly Kit Kit;
    /// <summary>Rails, walls' tops and flag lines, for the monkeys.</summary>
    internal readonly List<Line> Lines = [];
    internal readonly List<WheelRow> Wheels = [];
    /// <summary>Where each row of wheels hangs: x along it, z out of it, how high, and half its length.</summary>
    internal readonly List<(Transform3D Place, float High, float Half)> Racks = [];
    /// <summary>Everything one can stand on or bump into.</summary>
    internal List<System.Numerics.Vector3> Hard => _f.Hard;
    /// <summary>Outlines of what stands on the platform: nothing else is put there, and the paving is darker beside them.</summary>
    private readonly List<Vector2[]> _taken = [];

    internal static Vector2 V(System.Numerics.Vector2 v) => new(v.X, v.Y);
    internal static Vector3 V(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
    internal static System.Numerics.Vector2 N(Vector2 v) => new(v.X, v.Y);
    private static readonly Vector2 Centre = V(HillPlan.Stupa);
    private float Roll(float a, float b) => a + (b - a) * _dice.NextSingle();

    internal Grounds(Node3D root, Texture2D grain)
    {
        _root = root;
        Kit = new Kit(grain, 365);
        _finishes = new Finishes(Kit);
        _f = new Forge(root, _finishes.Of);
        _flags = new FlagLines(Kit, root);
        _fires = new Fires(Kit, root);
        Stupa();
        VajraStone();
        Towers();
        Temples();
        Houses();
        Votives();
        Tables();
        Edge();
        Paved();
        Stair();
        Foot();
        Slopes();
        Prayers();
        Lamps();
        _f.Finish();
        _flags.Tie();
        _fires.Light();
    }

    /// <summary>Keeps a patch of the platform for what is about to be built there.</summary>
    private void Take(float x, float z, float wide, float deep, float yaw = 0)
    {
        var turn = new Transform2D(-yaw, new(x, z));
        _taken.Add([turn * new Vector2(-wide / 2, -deep / 2), turn * new Vector2(wide / 2, -deep / 2), turn * new Vector2(wide / 2, deep / 2), turn * new Vector2(-wide / 2, deep / 2)]);
    }

    private static Vector2[] Circle(Vector2 at, float radius, int sides = 32, float turn = 0)
    {
        var p = new Vector2[sides];
        for (int i = 0; i < sides; i++) p[i] = at + Vector2.FromAngle(turn + Tau * i / sides) * radius;
        return p;
    }

    internal void Step(float dt, float rain, float daylight, float away)
    {
        Kit.Step(dt, rain, daylight);
        _fires.Step(Kit.Dusk(daylight), away);
        _finishes.Step(rain);
        foreach (var row in Wheels) row.Settle();
    }
}
