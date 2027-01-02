using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu.Houses;

/// <summary>Places the building parts and batches them: one MultiMesh for each part, block and reach.
/// Shapes are modelled once (Fittings) and stretched in the shader, so a street of windows costs one draw a kind.</summary>
internal sealed class HouseParts
{
    /// <summary>How far a piece is drawn: always, down the street, across it, or at arm's length.</summary>
    internal const int Always = 0, Street = 1, Near = 2, Close = 3;
    // What stands on a roof is lost against the city before the house is.
    private const int Skyline = 4;
    private const int Accents = 64;
    private static readonly float[] Blocks = [108, 72, 72, 40, 108];

    private readonly record struct Piece(Transform3D At, Color Paint, Color Data, string? Maker = null);

    private readonly Node3D _root;
    private readonly float _range;
    private readonly Dictionary<Part, ArrayMesh> _shapes = [];
    private readonly Dictionary<(int, int, Part, int), List<Piece>> _cells = [];
    private readonly List<Color> _accents = [];
    internal ShaderMaterial Surface { get; }
    internal int Pieces { get; private set; }
    internal RainCover Roofs { get; } = new();

    /// <summary>The foot of the building being placed. Damp, splashes and floor lines are measured from it.</summary>
    internal float Sill { get; set; }

    private readonly Dictionary<int, int> _looks = [];
    /// <summary>The look of the next shop of a trade. Houses are built street by street, so neighbours never share one.</summary>
    internal int Look(int trade) => _looks[trade] = (_looks.GetValueOrDefault(trade, trade) + 1) % Trading.Looks;

    internal HouseParts(Node3D root, float range, Texture2D grain)
    {
        _root = root;
        _range = range;
        Surface = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/house.gdshader") };
        Surface.SetShaderParameter("facade_range", range);
        Surface.SetShaderParameter("grain", grain);
        Surface.SetShaderParameter("fabric_scan", GD.Load<TextureLayered>("res://climbers/cloth/cloth.jpg"));
        Surface.SetShaderParameter("boards", GD.Load<Texture2D>("res://textures/city_signs.jpg"));
        Surface.SetShaderParameter("notices", GD.Load<Texture2D>("res://textures/boudha_signs.jpg"));
        Surface.SetShaderParameter("windows", GD.Load<Texture2D>("res://textures/shop_windows.jpg"));
        foreach (string name in new[] { "brick", "plaster", "shutter" })
            Surface.SetShaderParameter(name, GD.Load<Texture2D>($"res://textures/kt_{name}.jpg"));
        Surface.SetShaderParameter("cracks", GD.Load<Texture2D>("res://boudha/wall_cracks.png"));
        Surface.SetShaderParameter("slate", GD.Load<Texture2D>("res://textures/rock_albedo.jpg"));
    }

    // Trim colours share a short table, so a piece can carry a second tint in one number.
    private int Accent(Color c)
    {
        int best = -1;
        float gap = float.MaxValue;
        for (int i = 0; i < _accents.Count; i++)
        {
            var d = _accents[i];
            float far = Math.Abs(d.R - c.R) + Math.Abs(d.G - c.G) + Math.Abs(d.B - c.B);
            if (far < gap) (gap, best) = (far, i);
        }
        if (gap < .012f || _accents.Count == Accents) return best;
        _accents.Add(c);
        return _accents.Count - 1;
    }

    /// <summary>Shade is how open to the sky the piece is: 0 to 1, 1 to 2 for dark at the top (less one), 2 to 3 for dark at the foot (less two).</summary>
    internal void Add(Part part, Vector3 p, Vector3 size, Basis turn, Color first, Color second, int reach,
        float seed = 0, float shade = 1, Skin given = Skin.Plaster, int code = 0)
    {
        // Record the actual overhangs before the pieces are batched.
        if (part is (Part.Awning or Part.Lean or Part.RoundSlab or Part.Chajja) && size.Z > 0)
            Roofs.Add(p + turn.Z * (.5f * size.Z), turn, size.X, size.Z,
                part is Part.Awning or Part.Lean ? size.Y : 0);
        else if (part == Part.Canopy)
            Roofs.Add(p + Vector3.Up * (.5f * size.Y - .36f), turn, size.X * 1.1f, Math.Abs(size.Z) * 1.11f, .36f);
        else if (part == Part.Block && size is { Y: > .05f and < .42f, X: > 1, Z: > .5f } && p.Y > Sill + 2)
            Roofs.Add(p + Vector3.Up * (.5f * size.Y), turn, size.X, size.Z);
        // Rails, tanks and slabs less than a metre across: the shells, roofs and big blocks carry the skyline.
        float middle = size.X + size.Y + size.Z - size[(int)size.MaxAxisIndex()] - size[(int)size.MinAxisIndex()];
        if (reach == Always && (part == Part.Block ? middle < 1 : part is not (Part.Shell or Part.Gable or Part.Hip))) reach = Skyline;
        // The sloping tiled roofs complete the shell on the square. Keep
        // their plain distant cut, but leave the little gate caps local.
        if (part is Part.PentCorner or Part.Cheek || part == Part.Pent && size.Z >= 2) reach = Always;
        float block = Blocks[reach];
        var key = ((int)MathF.Floor(p.X / block), (int)MathF.Floor(p.Z / block), part, reach);
        if (!_cells.TryGetValue(key, out var cell)) _cells.Add(key, cell = []);
        first.A = Accent(second) / (float)Accents;
        cell.Add(new(new(turn * Basis.FromScale(size), p), first, new(Sill, seed, shade, (int)given + 32 * code), Seams.Maker()));
        Pieces++;
    }

    internal void Cable(Vector3 a, Vector3 b, float sag, int reach = Street, float weight = 1)
    {
        var along = b - a;
        var side = along.Cross(Vector3.Up).Normalized();
        float block = Blocks[reach];
        var mid = (a + b) / 2;
        var key = ((int)MathF.Floor(mid.X / block), (int)MathF.Floor(mid.Z / block), Part.Cable, reach);
        if (!_cells.TryGetValue(key, out var cell)) _cells.Add(key, cell = []);
        // The cable has its own baked enamel finish. Mark the spare finish
        // slot so only these pinned spans respond to crosswind in house.gdshader.
        cell.Add(new(new(new Basis(along, Vector3.Up * sag, side), a), new(weight, 0, 0, 0), new(0, 0, 1, -1)));
        Pieces++;
    }

    private static bool Shadowed(Part part) => part is Part.Block or Part.Shell or Part.Gable or Part.Hip or Part.Skirt or Part.Chajja or Part.Cornice
        or Part.Hood or Part.Bars or Part.Balusters or Part.Panels or Part.Pipes or Part.Jali or Part.RoundSlab or Part.RoundRail or Part.Column
        or Part.Tank or Part.Stand or Part.Canopy or Part.Heater or Part.BayWindow or Part.Vine or Part.Washing or Part.SteelGate or Part.Guava or Part.FalseAshoka
        or Part.Pent or Part.PentCorner or Part.Cheek or Part.Dormer or Part.Umbrella or Part.Lean or Part.Awning or Part.Post or Part.Bay
        or Part.Vault;

    /// <summary>Every flat face of the houses, for the seam check. Plants, cloth and goods move or are too small to matter.</summary>
    internal void Trace(Seams seams)
    {
        int piece = 0;
        var names = new Dictionary<(Part, string), string>();
        var models = new Dictionary<Part, List<(Vector3[] Corners, Vector3[] Metres)>>();
        foreach (var ((_, _, part, _), pieces) in _cells)
        {
            if (part is Part.Guava or Part.FalseAshoka or Part.Bush or Part.Vine or Part.Washing or Part.Pots or Part.Cable or Part.Tulsi) continue;
            foreach (var (at, paint, data, maker) in pieces)
            {
                piece++;
                // A shade that darkens towards one end depends on where the piece ends.
                int look = HashCode.Combine(paint, data, part, data.B > 1 ? at.Origin.Y : 0, data.B > 1 ? at.Basis.Y.Length() : 0);
                if (!names.TryGetValue((part, maker!), out string? name)) names.Add((part, maker!), name = $"{part} {maker}");
                if (part is Part.Block or Part.Shell) { seams.Box(name, piece, look, at); continue; }
                if (!seams.Wants(at.Origin)) continue;
                if (!models.TryGetValue(part, out var model)) models.Add(part, model = Fittings.Make(part).Outline());
                var size = at.Basis.Scale;
                foreach (var (corners, metres) in model)
                {
                    var real = new Vector3[corners.Length];
                    for (int i = 0; i < real.Length; i++) real[i] = at * (corners[i] + metres[i] / size);
                    var n = (real[1] - real[0]).Cross(real[2] - real[0]);
                    if (n.LengthSquared() > 1e-9f) seams.Add(new(name, piece, look, real, n.Normalized()));
                }
            }
        }
    }

    internal void Flush()
    {
        var far = new Dictionary<Part, ArrayMesh?>();
        foreach (var ((_, _, part, reach), pieces) in _cells)
        {
            if (!_shapes.TryGetValue(part, out var shape))
            {
                var model = Fittings.Make(part);
                _shapes.Add(part, shape = model.Commit());
                far.Add(part, model.Halved ? model.Commit(true) : null);
            }
            float end = reach switch { Always => 0, Skyline => _range * 2.2f, Street => _range, Near => _range * .52f, _ => _range * .27f };
            // Fine bars and slats give way to a plainer model. A block's middle can be fifty metres off while its edge is here.
            float fine = Math.Max(_range * .36f, 72);
            if (far[part] is { } plain && (reach == Always || end > fine))
            {
                Batch(shape, part, reach, pieces, 0, fine, terminal: false);
                Batch(plain, part, reach, pieces, fine, end);
            }
            else Batch(shape, part, reach, pieces, 0, end);
        }
        _cells.Clear();
        var table = new Vector3[Accents];
        for (int i = 0; i < _accents.Count; i++) table[i] = new(_accents[i].R, _accents[i].G, _accents[i].B);
        Surface.SetShaderParameter("accents", table);
    }

    private void Batch(ArrayMesh shape, Part part, int reach, List<Piece> pieces, float begin, float end, bool terminal = true)
    {
        const int stride = 20;
        var data = new float[pieces.Count * stride];
        for (int i = 0; i < pieces.Count; i++)
        {
            var (at, paint, custom, _) = pieces[i];
            var to = data.AsSpan(i * stride, stride);
            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 3; column++) to[row * 4 + column] = at.Basis[column][row];
                to[row * 4 + 3] = at.Origin[row];
            }
            for (int k = 0; k < 4; k++) (to[12 + k], to[16 + k]) = (paint[k], custom[k]);
        }
        var batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = true,
            Mesh = shape,
            InstanceCount = pieces.Count,
            Buffer = data
        };
        _root.AddChild(new MultiMeshInstance3D
        {
            Multimesh = batch,
            MaterialOverride = Surface,
            VisibilityRangeBegin = begin,
            // Both sides of a detail handoff must keep exactly the same boundary.
            VisibilityRangeEnd = !terminal ? end :
                StreetMesh.EndRange(batch, end, reach switch { Street => 110, Near => 64, _ => 36 }),
            // Past the fine model a bar's shadow is thinner than a dot of the shadow map.
            CastShadow = begin == 0 && reach is Always or Street or Skyline && Shadowed(part) ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        });
    }
}
