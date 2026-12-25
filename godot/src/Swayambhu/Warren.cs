using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Swayambhu;
using Everest.Core.Swayambhu.Monkeys;
using Godot;
using N3 = System.Numerics.Vector3;

namespace Everest.Swayambhu;

/// <summary>Works out where monkeys can go: a navmesh of every surface that can be walked on, baked by the engine from what
/// is solid, and the climbs and leaps between its islands. It takes a few seconds and runs beside the game.</summary>
internal static class Warren
{
    private const float Tile = 20;

    internal static Task<(Ground, Solids)> Dig(Grounds place)
    {
        var hard = place.Hard;
        var trees = place.Trees.ToArray();
        return Task.Run(() => Dig(hard, trees));
    }

    // Monkeys keep to the platform, the stair and the slopes near them.
    private static bool Near(float x, float z)
    {
        var p = new System.Numerics.Vector2(x, z);
        return Math.Min(Math.Abs(HillPlan.Beside(p).Off) - HillPlan.StairWide / 2, Math.Min(HillPlan.Outside(HillPlan.Platform, p), HillPlan.Terrace(p))) < 16;
    }

    private static (Ground, Solids) Dig(List<N3> hard, Tree[] trees)
    {
        var solids = new Solids(hard);
        var tiles = new Dictionary<(int, int), List<Vector3>>();
        for (int i = 0; i < hard.Count; i += 3)
        {
            N3 a = hard[i], b = hard[i + 1], c = hard[i + 2], min = N3.Min(a, N3.Min(b, c)), max = N3.Max(a, N3.Max(b, c));
            // A tile hears of everything a metre round it as well.
            for (int x = (int)MathF.Floor((min.X - 1) / Tile); x <= (int)MathF.Floor((max.X + 1) / Tile); x++)
                for (int z = (int)MathF.Floor((min.Z - 1) / Tile); z <= (int)MathF.Floor((max.Z + 1) / Tile); z++)
                {
                    if (!tiles.TryGetValue((x, z), out var list)) tiles[(x, z)] = list = [];
                    list.AddRange([new(a.X, a.Y, a.Z), new(b.X, b.Y, b.Z), new(c.X, c.Y, c.Z)]);
                }
        }
        var wanted = tiles.Where(t => Enumerable.Range(0, 25).Any(k => Near((t.Key.Item1 + (k % 5) / 4f) * Tile, (t.Key.Item2 + (k / 5) / 4f) * Tile))).OrderBy(t => t.Key).ToArray();
        var baked = new (Vector3[] Corners, int[][] Patches)[wanted.Length];
        Parallel.For(0, wanted.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - 1) }, i => baked[i] = Bake(wanted[i].Key, wanted[i].Value));
        var ground = new Ground();
        foreach (var (corners, patches) in baked)
        {
            var keep = patches.Where(p => p.Any(k => Near(corners[k].X, corners[k].Z))).ToArray();
            ground.Add([.. corners.Select(v => new N3(v.X, v.Y, v.Z))], keep);
        }
        ground.Settle();
        var climbs = new Climbs(ground, solids);
        climbs.Build();
        foreach (var tree in trees)
        {
            if (!Near(tree.Trunk[0].X, tree.Trunk[0].Z)) continue;
            foreach (var bough in tree.Boughs)
            {
                var seat = bough[0].Lerp(bough[^1], .35f);
                var way = (bough[^1] - bough[0]).Normalized();
                climbs.Bough([.. tree.Trunk.Select(v => new N3(v.X, v.Y, v.Z))], tree.Radius, new N3(seat.X, seat.Y + tree.BoughRadius, seat.Z), new N3(way.X, way.Y, way.Z));
            }
        }
        ground.Settle();
        return (ground, solids);
    }

    private static (Vector3[], int[][]) Bake((int X, int Z) tile, List<Vector3> faces)
    {
        const float cell = .1f, border = 8 * cell;
        using var source = new NavigationMeshSourceGeometryData3D();
        source.AddFaces(faces.ToArray(), Transform3D.Identity);
        float low = faces.Min(v => v.Y), high = faces.Max(v => v.Y);
        using var mesh = new NavigationMesh
        {
            CellSize = cell, CellHeight = .05f, AgentRadius = 0, AgentHeight = .35f, AgentMaxClimb = .2f, AgentMaxSlope = 52, RegionMinSize = 5, RegionMergeSize = 16,
            EdgeMaxLength = 4, EdgeMaxError = 1.1f, VerticesPerPolygon = 6, DetailSampleDistance = 16, DetailSampleMaxError = 3.5f, BorderSize = border,
            FilterBakingAabb = new Aabb(new(-border, low - 1, -border), new(Tile + 2 * border, high - low + 2, Tile + 2 * border)), FilterBakingAabbOffset = new(tile.X * Tile, 0, tile.Z * Tile)
        };
        NavigationServer3D.BakeFromSourceGeometryData(mesh, source);
        return (mesh.GetVertices(), [.. Enumerable.Range(0, mesh.GetPolygonCount()).Select(mesh.GetPolygon)]);
    }
}
