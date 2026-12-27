using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Everest.Core.Swayambhu.Monkeys;

namespace Everest.Tests.Swayambhu;

using Thread = Everest.Core.Swayambhu.Monkeys.Thread;

/// <summary>A small walled court for the monkeys of the tests: paving, a block to climb with a roof of its own, a low wall
/// and a rail. Made by hand, so that nothing here needs the engine's navmesh.</summary>
internal sealed class Yard
{
    internal const float Half = 12, Block = 1.0f, Roof = 2.6f;
    internal static readonly Macaque Kind = new(File.ReadAllBytes(Path.Combine(Repo(), "swayambhu", "macaque.hide")));
    internal readonly List<Vector3> Hard = [];
    internal readonly Ground Ground = new();
    internal readonly Solids Solids;
    internal readonly Thread Rail = new([new(-9, 1.0f, 6), new(-3, .8f, 6)], true);

    internal static string Repo()
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (at is not null && !File.Exists(Path.Combine(at.FullName, "project.godot"))) at = at.Parent;
        return at?.FullName ?? throw new DirectoryNotFoundException("the Godot project is not above the tests");
    }

    internal Yard()
    {
        // The paving goes round the blocks in squares, like a baked navmesh would.
        var corners = new List<Vector3>();
        var patches = new List<int[]>();
        int Corner(float x, float y, float z)
        {
            // Neighbours share their corners, and so know each other.
            if (corners.IndexOf(new(x, y, z)) is >= 0 and var known) return known;
            corners.Add(new(x, y, z));
            return corners.Count - 1;
        }
        void Square(float x0, float z0, float x1, float z1, float y) => patches.Add([Corner(x0, y, z0), Corner(x1, y, z0), Corner(x1, y, z1), Corner(x0, y, z1)]);
        for (int x = -12; x < 12; x += 3)
            for (int z = -12; z < 12; z += 3)
                if (!(x == 3 && z is 0 or -3) && !(x == 6 && z == 0)) Square(x, z, x + 3, z + 3, 0);
        Square(3, 0, 6, 3, Block);
        Square(6, 0, 9, 3, Roof);
        Square(3, -3, 6, 0, Roof);
        Ground.Add(corners, patches);
        Ground.Settle();
        Box(new(-Half, -.5f, -Half), new(Half, 0, Half));
        Box(new(3, 0, 0), new(6, Block, 3));
        Box(new(6, 0, 0), new(9, Roof, 3));
        Box(new(3, 0, -3), new(6, Roof, 0));
        Solids = new Solids(Hard);
        new Climbs(Ground, Solids).Build();
        Ground.Settle();
    }

    private void Box(Vector3 a, Vector3 b)
    {
        Vector3 P(int i) => new((i & 1) == 0 ? a.X : b.X, (i & 2) == 0 ? a.Y : b.Y, (i & 4) == 0 ? a.Z : b.Z);
        foreach (var q in new[] { new[] { 2, 3, 7, 6 }, [0, 1, 5, 4], [0, 1, 3, 2], [4, 5, 7, 6], [0, 2, 6, 4], [1, 3, 7, 5] })
            Hard.AddRange([P(q[0]), P(q[1]), P(q[2]), P(q[0]), P(q[2]), P(q[3])]);
    }

    internal Troop Settle(Tuning tuning, Thread? line = null) => new(Kind, Ground, Solids, tuning, [new Haunt("the yard", default, 9)], line is null ? [Rail] : [Rail, line]);
}
