using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Stable distant silhouettes. Stream the nearest nine stands and a
/// narrow overlap. Ground plants follow a much smaller independent grid.</summary>
internal sealed partial class ValleyFlora
{
    private enum Form { Outcrop = 3, Grass, Reed, Rice, Flower }
    internal readonly record struct Planting(Vector3 Foot, Vector3 Along, float Size, float Radius);
    private readonly record struct Plant(Transform3D Pose, Color Tint, int Model = -1, bool Street = false);
    private sealed class Stand
    {
        internal readonly List<Plant> Trees = [];
        internal readonly List<Plant> Stones = [];
        internal MultiMeshInstance3D? Skyline;
    }

    private const int StandSize = 120, PatchSize = 24;
    private readonly Dictionary<Vector2I, Stand> _stands = [];
    private readonly Dictionary<Vector2I, Node3D> _woods = [], _meadows = [];
    private readonly Node3D _root = new() { Name = "ValleyVegetation" };
    private readonly ValleyTerrain _terrain;
    private readonly Dictionary<Form, Mesh> _models = [];
    private readonly Vector3[] _rockHull;
    private readonly ShaderMaterial _leaves = new() { Shader = GD.Load<Shader>("res://shaders/valley_flora.gdshader") };
    private readonly ShaderMaterial _far = new() { Shader = GD.Load<Shader>("res://shaders/valley_crowns.gdshader") };
    private readonly Dictionary<int, ArrayMesh> _trees = [];
    private readonly Dictionary<int, ArrayMesh> _close = [];
    private readonly Dictionary<Vector2I, List<Canopy>> _canopies = [];
    private Vector3? _lastEye;
    private readonly Dictionary<TreeSpecies, ShaderMaterial> _materials = [];
    private readonly int _patchRadius;
    private readonly List<Vector2I> _expired = [];
    private bool _pending;
    private float _monsoon;

    internal ValleyFlora(Node3D root, ValleyTerrain terrain, int streetRange, List<Planting> avenue)
    {
        _terrain = terrain;
        _patchRadius = streetRange > 120 ? 2 : 1;
        root.AddChild(_root);
        var profiles = new Profiles();
        var bark = GD.Load<Texture2D>("res://swayambhu/bark.jpg");
        var shader = GD.Load<Shader>("res://shaders/valley_tree.gdshader");
        foreach (var species in Enum.GetValues<TreeSpecies>())
        {
            var material = new ShaderMaterial { Shader = shader };
            material.SetShaderParameter("sprig", TreeFoliage.Spray(species));
            material.SetShaderParameter("blade", TreeFoliage.Blade(species));
            material.SetShaderParameter("bark", bark);
            _materials.Add(species, material);
            for (int shape = 0; shape < 2; shape++)
            {
                int model = (int)species * 2 + shape;
                _trees[model] = Grow(species, model, profiles, out var close);
                _close[model] = close;
            }
        }
        _far.SetShaderParameter("crowns", profiles.Texture());
        foreach (var form in Enum.GetValues<Form>()) _models[form] = Model(form);
        _rockHull = [.. new HashSet<Vector3>(_models[Form.Outcrop].GetFaces())];
        var crown = Silhouette();
        foreach (var planting in avenue) Avenue(planting);
        var rng = new Random(67194);
        int trees = 0;
        for (int z = -29; z < 29; z++)
            for (int x = -29; x < 29; x++)
            {
                var stand = _stands.GetValueOrDefault(new(x,z)) ?? new Stand();
                for (int j = 0; j < StandSize; j += 12)
                    for (int i = 0; i < StandSize; i += 12)
                        PlantSite(stand, rng, x * StandSize + i + 1 + rng.NextSingle() * 10,
                            z * StandSize + j + 1 + rng.NextSingle() * 10);
                if (stand.Trees.Count + stand.Stones.Count == 0) continue;
                _stands[new(x, z)] = stand;
                if (stand.Trees.Count == 0) continue;
                trees += stand.Trees.Count;
                stand.Skyline = Batch(_root, crown, stand.Trees, _far, false);
                stand.Skyline.VisibilityRangeEnd = 3600;
            }
        GD.Print($"Kathmandu vegetation: {trees} trees in {_stands.Count} stands");
    }

    private void Avenue(Planting planting)
    {
        var (foot, along, h, radius) = planting;
        var key = new Vector2I(Mathf.FloorToInt(foot.X / StandSize), Mathf.FloorToInt(foot.Z / StandSize));
        if (!_stands.TryGetValue(key, out var stand)) _stands[key] = stand = new Stand();
        bool park = along == Vector3.Zero;
        var rng = new Random(unchecked((int)(foot.X * 14231) ^ (int)(foot.Z * 65407)));
        float pick = rng.NextSingle();
        var species = radius is > 0 and < 2 ? TreeSpecies.Pipal :
            park && pick < .24f ? TreeSpecies.Chir :
            pick < .69f ? TreeSpecies.Pipal : TreeSpecies.Schima;
        float turn = park ? rng.NextSingle() * Mathf.Tau :
            Mathf.Atan2(-along.Z, along.X) + rng.Next(2) * Mathf.Pi;
        // Prune across the footway. The facade is only 1.73 m behind the stem.
        float width = radius > 0 ? radius : park ? 2.85f + .1f * h : 2.6f;
        float height = radius > 0 ? h : (park ? .93f : .64f) * h + (species == TreeSpecies.Chir ? 6 : 4);
        var pose = Pose(foot, turn, new(width, height, park ? width : 1.26f));
        float tone = .89f + rng.NextSingle() * .11f;
        stand.Trees.Add(new(pose, new(tone, tone, tone), (int)species * 2 + rng.Next(2), true));
    }

    private void PlantSite(Stand stand, Random rng, float x, float z)
    {
        if (Math.Abs(x) > 3450 || Math.Abs(z) > 3450) return;
        var site = _terrain.Sample(x, z);
        if (site.Bank < 1 || site.Paddy > .15f) return;
        var basePoint = new Vector3(x, site.Height, z);
        float turn = rng.NextSingle() * Mathf.Tau;
        if (site.Rock > .45f && rng.NextSingle() < site.Rock)
        {
            float rockWidth = 1 + rng.NextSingle() * 3.8f;
            if (!_terrain.Clear(x, z, rockWidth * 1.4f)) return;
            var size = new Vector3(rockWidth, rockWidth * (.32f + rng.NextSingle() * .52f), rockWidth * .73f);
            stand.Stones.Add(new(Pose(basePoint, turn, size), Colors.White));
            return;
        }

        // Groves on the alluvial banks, occasional shade trees on vacant plots.
        float grove = (1 - Mathf.SmoothStep(4, 33, site.Bank)) * .7f;
        float density = Math.Max(grove, .108f + site.Forest * .88f);
        if (rng.NextSingle() >= density) return;
        float pick = rng.NextSingle();
        // Negative Z is north. A drop in elevation to the south favours chir.
        float south = site.Height > 19 && site.Height < 240 ?
            (_terrain.Sample(x, z - 8).Height - _terrain.Sample(x, z + 8).Height) / 16 : 0;
        var species = TreeHabitat.Valley(site.Height, site.Bank, south, pick);
        float scale = .76f + rng.NextSingle() * .49f;
        var (radius, metres) = species switch
        {
            TreeSpecies.Pipal => (4.8f, 10.1f), TreeSpecies.Oak => (5.2f, 11.6f),
            TreeSpecies.Chir => (3.65f, 15.8f), TreeSpecies.Alder => (3.45f, 12.4f),
            TreeSpecies.Rhododendron => (2.85f, 6.4f), _ => (3.75f, 10.8f)
        };
        float width = scale * radius, height = scale * metres;
        height *= .87f + rng.NextSingle() * .26f;
        if (!_terrain.Clear(x, z, width * 1.2f + .5f)) return;
        float tone = .96f - site.Forest * .14f + rng.NextSingle() * .13f;
        var tint = new Color(tone, tone, tone * (.87f + rng.NextSingle() * .25f));
        int model = (int)species * 2 + ((int)(turn * 11) & 1);
        stand.Trees.Add(new(Pose(basePoint, turn, new(width, height, width)), tint, model));
    }

    private static Transform3D Pose(Vector3 p, float turn, Vector3 size) =>
        new(new Basis(Vector3.Up, turn) * Basis.FromScale(size), p);

    internal void Step(Vector3 player, float monsoon, Vector3 lead)
    {
        if (_monsoon != monsoon)
        {
            _monsoon = monsoon;
            _leaves.SetShaderParameter("monsoon", monsoon);
            foreach (var material in _materials.Values) material.SetShaderParameter("monsoon", monsoon);
        }
        bool jump = _lastEye is not { } old || old.DistanceSquaredTo(player) > 20 * 20;
        if (!jump && !_pending && _lastEye is { } eye && eye.DistanceSquaredTo(player) < 1) return;
        _lastEye = player;
        // Service both grids even when the other still has work. A fresh
        // view needs its original neighbourhood on the very first draw.
        _pending = Stream(_woods, player, lead, StandSize, 1, jump);
        _pending |= Stream(_meadows, player, lead, PatchSize, _patchRadius, jump);
        foreach (var groups in _canopies.Values)
            foreach (var group in groups) group.Focus(player);
    }

    private bool Stream(Dictionary<Vector2I, Node3D> loaded, Vector3 eye, Vector3 lead, int size, int radius, bool jump)
    {
        bool woods = size == StandSize;
        float edge = (radius + .5f) * size;
        float prepare = woods ? 14 : 5, keep = woods ? 32 : 11;
        float Gap(Vector2I key, Vector3 point) =>
            Math.Max(Math.Abs((key.X + .5f) * size - point.X), Math.Abs((key.Y + .5f) * size - point.Z)) - edge;

        _expired.Clear();
        foreach (var (key, node) in loaded)
        {
            if (Gap(key, eye) <= keep) continue;
            if (woods)
            {
                _canopies.Remove(key);
                if (_stands[key].Skyline is { } skyline) skyline.Visible = true;
            }
            node.Visible = false;
            node.QueueFree();
            _expired.Add(key);
        }
        foreach (var key in _expired) loaded.Remove(key);

        var centre = new Vector2I(Mathf.FloorToInt(eye.X / size), Mathf.FloorToInt(eye.Z / size));
        var ahead = eye + lead.LimitLength(woods ? 12 : 5);
        Vector2I next = default;
        float best = float.PositiveInfinity;
        int pending = 0;
        for (int z = -radius - 1; z <= radius + 1; z++)
            for (int x = -radius - 1; x <= radius + 1; x++)
            {
                var key = centre + new Vector2I(x, z);
                if (loaded.ContainsKey(key) || woods && !_stands.ContainsKey(key)) continue;
                float gap = Gap(key, eye);
                if (jump && Math.Abs(x) <= radius && Math.Abs(z) <= radius)
                {
                    Attach(key);
                    continue;
                }
                float priority = Math.Min(gap, Gap(key, ahead));
                if (priority > prepare) continue;
                pending++;
                if (priority < best) (best, next) = (priority, key);
            }
        if (pending > 0) Attach(next);
        return pending > 1;

        void Attach(Vector2I key)
        {
            var tile = new Node3D();
            if (woods) Woodlot(tile, key, _stands[key]);
            else Meadow(tile, key);
            loaded.Add(key, tile);
            _root.AddChild(tile);
            if (woods && _stands[key].Skyline is { } skyline) skyline.Visible = false;
        }
    }

    // Keep the same roots, joints, tint and contacts. Only the final shoots
    // switch detail. Hysteresis prevents flicker when walking along a boundary.
    private sealed class Canopy(Node3D tile, List<Plant> trees, Mesh medium, Mesh detailed, Material material)
    {
        private readonly MultiMesh _main = Batch(tile,medium,trees,material,true).Multimesh;
        private readonly bool[] _near = new bool[trees.Count];
        private MultiMesh? _fine;

        internal void Focus(Vector3 eye)
        {
            bool changed = false;
            for (int i = 0; i < trees.Count; i++)
            {
                var pose = trees[i].Pose;
                float range = _near[i] ? 29 : 24;
                bool show = (pose.Origin + pose.Basis.Y * .56f).DistanceSquaredTo(eye) < range * range;
                if (show == _near[i]) continue;
                _near[i] = show;
                changed = true;
            }
            if (!changed) return;
            _fine ??= Batch(tile,detailed,trees,material,true).Multimesh;
            int far = 0, near = 0;
            for (int i = 0; i < trees.Count; i++)
            {
                var target = _near[i] ? _fine : _main;
                int slot = _near[i] ? near++ : far++;
                target.SetInstanceTransform(slot,trees[i].Pose);
                target.SetInstanceColor(slot,trees[i].Tint);
                target.ResetInstancePhysicsInterpolation(slot);
            }
            _main.VisibleInstanceCount = far;
            _fine.VisibleInstanceCount = near;
        }
    }

    private void Woodlot(Node3D tile, Vector2I key, Stand stand)
    {
        var body = new StaticBody3D { CollisionLayer = 1 };
        tile.AddChild(body);
        foreach (var tree in stand.Trees)
        {
            if (tree.Street) continue; // Permanent kerb colliders belong to StreetMesh.
            var size = tree.Pose.Basis.Scale;
            float height = .38f * size.Y;
            body.AddChild(new CollisionShape3D
            {
                Position = tree.Pose.Origin + Vector3.Up * (height / 2 - .25f),
                Shape = new CylinderShape3D { Height = height + .5f, Radius = size.X * .054f }
            });
        }
        foreach (var stone in stand.Stones)
        {
            var size = stone.Pose.Basis.Scale;
            body.AddChild(new CollisionShape3D
            {
                Transform = new(stone.Pose.Basis.Orthonormalized(), stone.Pose.Origin),
                Shape = new ConvexPolygonShape3D { Points = Array.ConvertAll(_rockHull, p => p * size) }
            });
        }
        var groups = _canopies[key] = [];
        foreach (var (model, mesh) in _trees)
        {
            var group = stand.Trees.FindAll(p => p.Model == model);
            if (group.Count > 0)
                groups.Add(new Canopy(tile,group,mesh,_close[model],_materials[(TreeSpecies)(model / 2)]));
        }
        if (stand.Stones.Count > 0) Batch(tile, _models[Form.Outcrop], stand.Stones, _leaves, true);
    }

    private void Meadow(Node3D tile, Vector2I key)
    {
        var rng = new Random(unchecked(key.X * 73856093 ^ key.Y * 19349663 ^ 127));
        var plants = new Dictionary<Form, List<Plant>>();
        for (int j = 0; j < PatchSize * 2; j++)
            for (int i = 0; i < PatchSize * 2; i++)
            {
                float x = key.X * PatchSize + (i + rng.NextSingle()) * .5f;
                float z = key.Y * PatchSize + (j + rng.NextSingle()) * .5f;
                if (Math.Abs(x) > 3450 || Math.Abs(z) > 3450) continue;
                var site = _terrain.Sample(x, z);
                // Small shelves of reeds inside the retaining walls. Keep swimmers,
                // all decks and the open centre of the channel clear.
                bool fringe = z is > -141 and < 301 && Math.Abs(x - 477) is > 7.1f and < 8.5f;
                if (site.Rock > .4f || (site.Bank < -.24f && !fringe)) continue;
                float cover = .48f + .24f * MathF.Sin(.37f * x + MathF.Sin(.63f * z)) + .24f * MathF.Cos(.56f * z - .19f * x);
                Form form;
                if (site.Bank < 1.65f && cover > .3f) form = Form.Reed;
                else if (site.Paddy > .55f) form = Form.Rice;
                else
                {
                    float thinning = site.Bank < 11 ? 1 : .47f - .32f * site.Forest;
                    if (site.Bank < 0 || rng.NextSingle() > cover * thinning) continue;
                    form = cover > .73f && rng.NextSingle() < .18f ? Form.Flower : Form.Grass;
                }
                if (!_terrain.Clear(x, z, .45f)) continue;
                float scale = .67f + rng.NextSingle() * .57f;
                float brightness = .74f + rng.NextSingle() * .26f;
                var tint = new Color(brightness, brightness, brightness);
                var pose = Pose(new(x, site.Height - .035f, z), rng.NextSingle() * Mathf.Tau, Vector3.One * scale);
                if (!plants.TryGetValue(form, out var group)) plants[form] = group = [];
                group.Add(new(pose, tint));
            }
        foreach (var (form, group) in plants) Batch(tile, _models[form], group, _leaves, form == Form.Reed);
    }

    private static MultiMeshInstance3D Batch(Node3D parent, Mesh model, List<Plant> group, Material surface, bool shadows)
    {
        bool profiles = !shadows && group[0].Model >= 0;
        bool crown = group[0].Model >= 0;
        var detail = new Color(model.GetSurfaceCount() == 2 ? 1 : 0,0,0);
        var batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = model,
            UseColors = true, UseCustomData = crown, InstanceCount = group.Count
        };
        for (int i = 0; i < group.Count; i++)
        {
            batch.SetInstanceTransform(i, group[i].Pose);
            batch.SetInstanceColor(i, group[i].Tint);
            if (profiles) batch.SetInstanceCustomData(i, new Color(group[i].Model, 0, 0));
            else if (crown) batch.SetInstanceCustomData(i,detail);
        }
        var node = new MultiMeshInstance3D
        {
            Multimesh = batch, MaterialOverride = surface,
            ExtraCullMargin = group[0].Model >= 0 && !profiles ? .30f : 0,
            CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(node);
        return node;
    }
}
