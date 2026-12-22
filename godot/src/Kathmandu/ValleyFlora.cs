using System;
using System.Collections.Generic;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Stable distant silhouettes. Only the nine stands nearest the observer need
/// branches and colliders. Ground plants follow a much smaller independent grid.</summary>
internal sealed partial class ValleyFlora
{
    private enum Form { Oak, Rhododendron, Broadleaf, Outcrop, Grass, Reed, Rice, Flower }
    private readonly record struct Plant(Form Form, Transform3D Pose, Color Tint);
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
    private readonly StandardMaterial3D _far = new()
    {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 1
    };
    private readonly int _patchRadius;
    private Vector2I? _lastPatch;
    private float _monsoon;

    internal ValleyFlora(Node3D root, ValleyTerrain terrain, int streetRange)
    {
        _terrain = terrain;
        _patchRadius = streetRange > 120 ? 2 : 1;
        root.AddChild(_root);
        _far.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
        _far.AlphaScissorThreshold = .22f;
        _far.AlbedoTexture = Crown();
        _leaves.SetShaderParameter("sprig", Sprig());
        foreach (var form in Enum.GetValues<Form>()) _models[form] = Model(form);
        _rockHull = [.. new HashSet<Vector3>(_models[Form.Outcrop].GetFaces())];
        var crown = Silhouette();
        var rng = new Random(67194);
        int trees = 0;
        for (int z = -29; z < 29; z++)
            for (int x = -29; x < 29; x++)
            {
                var stand = new Stand();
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
            stand.Stones.Add(new(Form.Outcrop, Pose(basePoint, turn, size), Colors.White));
            return;
        }

        // Groves on the alluvial banks, occasional shade trees on vacant plots.
        float grove = (1 - Mathf.SmoothStep(4, 33, site.Bank)) * .7f;
        float density = Math.Max(grove, .108f + site.Forest * .88f);
        if (rng.NextSingle() >= density) return;
        float pick = rng.NextSingle();
        Form form = pick < site.Forest * .25f ? Form.Rhododendron :
            pick < .24f + site.Forest * .53f ? Form.Oak : Form.Broadleaf;
        float scale = .76f + rng.NextSingle() * .49f;
        float width = scale * (form switch { Form.Rhododendron => 2.85f, Form.Oak => 5.2f, _ => 3.55f });
        float height = scale * (form switch { Form.Rhododendron => 6.4f, Form.Oak => 11.6f, _ => 10.1f });
        height *= .87f + rng.NextSingle() * .26f;
        if (!_terrain.Clear(x, z, width * 1.2f + .5f)) return;
        float tone = .96f - site.Forest * .14f + rng.NextSingle() * .13f;
        var tint = new Color(tone, tone, tone * (.87f + rng.NextSingle() * .25f));
        stand.Trees.Add(new(form, Pose(basePoint, turn, new(width, height, width)), tint));
    }

    private static Transform3D Pose(Vector3 p, float turn, Vector3 size) =>
        new(new Basis(Vector3.Up, turn) * Basis.FromScale(size), p);

    internal void Step(Vector3 player, float monsoon)
    {
        if (_monsoon != monsoon)
        {
            _monsoon = monsoon;
            _leaves.SetShaderParameter("monsoon", monsoon);
        }
        var patch = new Vector2I(Mathf.FloorToInt(player.X / PatchSize), Mathf.FloorToInt(player.Z / PatchSize));
        if (patch == _lastPatch) return;
        _lastPatch = patch;
        var stand = new Vector2I(Mathf.FloorToInt(player.X / StandSize), Mathf.FloorToInt(player.Z / StandSize));
        Stream(_woods, stand, 1, true);
        Stream(_meadows, patch, _patchRadius, false);
    }

    private void Stream(Dictionary<Vector2I, Node3D> loaded, Vector2I centre, int radius, bool woods)
    {
        List<Vector2I> old = [];
        foreach (var (key, node) in loaded)
        {
            if (Math.Abs(key.X - centre.X) <= radius && Math.Abs(key.Y - centre.Y) <= radius) continue;
            if (woods && _stands[key].Skyline is { } skyline) skyline.Visible = true;
            node.Visible = false;
            node.QueueFree();
            old.Add(key);
        }
        foreach (var key in old) loaded.Remove(key);
        for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                var key = centre + new Vector2I(x, z);
                if (loaded.ContainsKey(key) || (woods && !_stands.ContainsKey(key))) continue;
                var tile = new Node3D();
                if (woods) Woodlot(tile, _stands[key]);
                else Meadow(tile, key);
                loaded[key] = tile;
                _root.AddChild(tile);
            }
    }

    private void Woodlot(Node3D tile, Stand stand)
    {
        if (stand.Skyline != null) stand.Skyline.Visible = false;
        var body = new StaticBody3D { CollisionLayer = 1 };
        tile.AddChild(body);
        foreach (var tree in stand.Trees)
        {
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
        foreach (Form form in new[] { Form.Oak, Form.Broadleaf, Form.Rhododendron })
        {
            var group = stand.Trees.FindAll(p => p.Form == form);
            if (group.Count > 0) Batch(tile, _models[form], group, _leaves, true);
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
                group.Add(new(form, pose, tint));
            }
        foreach (var (form, group) in plants) Batch(tile, _models[form], group, _leaves, form == Form.Reed);
    }

    private static MultiMeshInstance3D Batch(Node3D parent, Mesh model, List<Plant> group, Material surface, bool shadows)
    {
        var batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = model,
            UseColors = true, InstanceCount = group.Count
        };
        for (int i = 0; i < group.Count; i++)
        {
            batch.SetInstanceTransform(i, group[i].Pose);
            batch.SetInstanceColor(i, group[i].Tint);
        }
        var node = new MultiMeshInstance3D
        {
            Multimesh = batch, MaterialOverride = surface,
            CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(node);
        return node;
    }
}
