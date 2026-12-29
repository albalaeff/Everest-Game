using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu.Crowds;
using Godot;

namespace Everest.Kathmandu.Asan;

[Flags]
internal enum Role { Shopper = 1, Keeper = 2, Porter = 4, Pupil = 8, Visitor = 16, Elder = 32, Rider = 64, Cook = 128, Devotee = 256, Courier = 512, Monk = 1024 }

/// <summary>One dressed figure of the crowd, shared by the few people who wear the same cut in other dyes.</summary>
internal sealed class Look
{
    internal Rig Rig = null!;
    internal Role Role;
    /// <summary>Which of the wardrobe's cuts this is, by its letter in the table below.</summary>
    internal char Cut;
    internal float Size = 1;
    internal Prop Load;
    internal Color[] Dyes = [];
    internal ArrayMesh[] Meshes = [];
    internal ShaderMaterial Material = null!;
    internal Moves Moves = null!;
    /// <summary>How thick the clothes are.</summary>
    internal Bulk Bulk = null!;
    /// <summary>How far what hangs on the back reaches behind the middle between the feet, and the head ahead of it.</summary>
    internal float Behind, Ahead;
    internal float PassageBack;
    /// <summary>First row and frame count of each clip in the figure's bone texture.</summary>
    internal Dictionary<Clip, (int From, int Count)> Rows => Moves.Rows;

    /// <summary>The room that they take on their feet, with what they carry or without.</summary>
    internal Build Room(float size, bool laden = true)
    {
        var (half, deep) = Rig.Woman ? (.095f, .135f) : (.105f, .145f);
        bool bent = laden && Load != Prop.Always, packed = bent || Load == Prop.Always;
        // The first few centimetres are clothes.
        return new(half * size, deep * size, packed && PassageBack > deep + .05f ? (PassageBack - deep) * size : 0, bent ? MathF.Max(0, Ahead - deep) * size : 0);
    }
}

/// <summary>Every gesture as staged for one build of figure. Figures of one build share it.</summary>
internal sealed class Moves
{
    internal readonly Dictionary<Clip, (int From, int Count)> Rows = [];
    internal readonly Dictionary<Clip, Cue[]> Cues = [];
    /// <summary>The row in which somebody stands still between two steps of a walk.</summary>
    internal readonly Dictionary<Clip, int> Still = [];
    /// <summary>Where each hand holds things, two to a row.</summary>
    internal Transform3D[] Palms = [];
    /// <summary>The skull in every row.</summary>
    internal Transform3D[] Skulls = [];
    /// <summary>How every bone is turned in every row, and where the hips are, for figures near enough to be posed by hand.</summary>
    internal Quaternion[] Turns = [];
    internal Vector3[] Roots = [];
    /// <summary>For the walks: whether each shoe carries weight, two to a row.</summary>
    internal bool[] Stands = [];
    internal Image Bones = null!;
}

internal static class Looks
{
    // rig, cut, role, dyes. Cuts: k kurta suruwal, s sari, e an older woman's sari, cardigan and shawl, h a Tibetan dress with
    // its striped apron, m a monk's or a nun's robes, d daura and topi, w waistcoat and topi, v a wool jersey and topi,
    // o open jacket and a topi, f a field jacket with a felt hat, u a down jacket, p porter with a doko, q porter with a sack,
    // c layered street clothes, j a jacket or jersey for the road, a apron, b schoolboy, g schoolgirl, i a child on a day
    // off, t a visitor with a daypack, x the same in a down jacket.
    private static readonly (string Rig, char Cut, Role Role, string Dyes)[] Table =
    [
        ("f003", 'k', Role.Shopper | Role.Devotee, "b8324a d98a2b 2f7d6b"), ("f003", 's', Role.Shopper | Role.Devotee, "a3122a 1d6a55 c2571a"),
        ("f008", 's', Role.Shopper | Role.Devotee, "7a1f5c c8202f 20508c"), ("f008", 'k', Role.Keeper, "2d6f8f a43a5e 5f7f3a"),
        ("f011", 'k', Role.Shopper | Role.Rider, "e0b23c 7b2d6e 3c8a94"), ("f011", 's', Role.Keeper, "b5452c 246b45 8c1d3f"),
        ("f012", 's', Role.Shopper | Role.Devotee, "c41e3a 0f6e7a d07a1e"), ("f012", 'g', Role.Pupil, "7fb0d6 dfe6ea 93bfe0"),
        ("f013", 'k', Role.Shopper, "d6d0c0 5a7fa8 b84c6c"), ("f013", 'e', Role.Elder | Role.Devotee, "7c2438 5d4a36 34506a"),
        ("f014", 'k', Role.Keeper | Role.Shopper, "8c3f8e c65a28 2e7a4c"), ("f014", 's', Role.Shopper | Role.Devotee, "da5a86 8a1530 2a6f7a"),
        ("f016", 'e', Role.Keeper | Role.Elder, "8a2a2a 5f6b3b 6a3a5c"), ("f016", 'k', Role.Shopper, "2f5fa0 c2404a d9a441"),
        ("f007", 's', Role.Keeper | Role.Devotee, "d1662a 7d1b3d 1f7a63"), ("f020", 's', Role.Shopper | Role.Devotee, "c9762a 356e9c 9c2f3c"),
        ("f002", 'k', Role.Shopper | Role.Rider, "4c8f6a b02d55 e0a03a"), ("f005", 'e', Role.Elder | Role.Shopper | Role.Devotee, "6d1f2f 3f5a74 7a5a2c"),
        ("f007", 'c', Role.Shopper | Role.Rider, "ffffff"), ("f009", 'g', Role.Pupil, "8ab6d9 e4e8ea a5c9e6"), ("f020", 'k', Role.Shopper | Role.Rider, "7f2f4a 2c7a88 cf6a3a"),
        ("f005", 's', Role.Keeper, "94213a 2c6a4e b8651f"),
        ("m008", 'd', Role.Elder | Role.Shopper | Role.Devotee, "c9c0ab 9fa7ab b9a57e"), ("m008", 'c', Role.Shopper | Role.Rider, "ffffff"),
        ("m013", 'w', Role.Keeper, "dfe0dc a9bccb d2c39a"), ("m013", 'p', Role.Porter, "7a6a4e 5a6b78 84553e"),
        ("m016", 'c', Role.Shopper | Role.Rider, "ffffff"), ("m016", 'v', Role.Keeper, "8a7a62 5b4a44 4c5a5e"),
        ("m017", 'w', Role.Shopper | Role.Elder, "e4e1d6 b7c4cc c8b68c"), ("m017", 'q', Role.Porter, "8a7d66 4f6474 9a5a40"),
        ("m020", 'c', Role.Shopper | Role.Rider, "ffffff"), ("m020", 'a', Role.Cook | Role.Keeper, "e8e6df c0392b 3b6ea5"),
        ("m022", 'd', Role.Keeper | Role.Devotee, "b8a27c d6d2c6 8f9a92"), ("m022", 'c', Role.Shopper | Role.Rider, "ffffff"),
        ("m024", 'a', Role.Cook | Role.Keeper, "d9d4c4 7a2f2f 4a6b52"), ("m024", 'p', Role.Porter, "69705c 7d5f48 4a5866"),
        ("m025", 'b', Role.Pupil, "7fb0d6 e6eaec 8fbfe2"), ("m025", 'w', Role.Keeper | Role.Shopper, "cfd6da e6dcc0 9fb3a6"),
        ("m005", 'v', Role.Elder | Role.Shopper | Role.Devotee, "5f5348 6e6a5e 40505c"), ("m003", 'q', Role.Porter, "586a72 87694c 6a6f5a"),
        ("m009", 'c', Role.Shopper | Role.Rider, "ffffff"), ("m011", 'b', Role.Pupil, "8ab6d9 e2e6e8 7fa9cf"), ("m027", 'c', Role.Shopper | Role.Rider, "ffffff"),
        ("m010", 'w', Role.Keeper, "d8d2c2 a5b4bd c9b487"), ("m003", 'd', Role.Shopper, "aeb4b2 cbbd98 8c8f86"),
        ("f001", 't', Role.Visitor, "ffffff"), ("m002", 't', Role.Visitor, "ffffff"), ("f004", 't', Role.Visitor, "ffffff"),
        ("f015", 't', Role.Visitor, "ffffff"), ("f019", 'x', Role.Visitor, "c23b2a 2f7f8f 6a4c8a"), ("f006", 'x', Role.Visitor, "2f6fb0 d08a1e 3c3f46"),
        ("m001", 'x', Role.Visitor, "d2611f 2b4f7d 4c6b3a"), ("m007", 't', Role.Visitor, "ffffff"), ("m009", 't', Role.Visitor, "ffffff"),
        ("m014", 't', Role.Visitor, "ffffff"), ("m019", 'x', Role.Visitor, "1f6f6a a3262b e0a526"), ("m012", 't', Role.Visitor, "ffffff"),
        // Round Boudhanath: Tibetan and Sherpa women, monks and nuns, old men in jackets, and everybody's winter coats.
        ("f009", 'h', Role.Devotee | Role.Shopper | Role.Elder, "2b2a33 3a2430 24333a"), ("f011", 'h', Role.Devotee | Role.Shopper, "1f2733 43212b 2f2f2f"),
        ("f007", 'h', Role.Devotee | Role.Shopper, "26303f 5a2130 23382f"), ("f020", 'h', Role.Devotee | Role.Shopper, "2d2a3c 3f2a24 1f3338"), ("f003", 'h', Role.Devotee | Role.Shopper, "3c2233 20323c 30271f"),
        ("f002", 'h', Role.Devotee | Role.Elder, "262329 3d3029 2a3340"), ("f013", 'h', Role.Devotee | Role.Elder, "332024 252c35 3b352c"),
        ("m015", 'm', Role.Monk, "671724 741b23 5a152b"), ("m018", 'm', Role.Monk, "6f1a27 5f1624 7a2022"), ("m008", 'm', Role.Monk, "631622 721e29 792120"), ("m016", 'm', Role.Monk, "681827 571524 741f23"), ("m025", 'm', Role.Monk, "5d1323 711b30 651e1b"),
        ("m020", 'm', Role.Monk, "6a1928 591326 711c21"), ("f013", 'm', Role.Monk, "6c1826 611529 771f24"), ("f009", 'm', Role.Monk, "641624 701b28 5b1623"),
        ("m004", 'o', Role.Elder | Role.Shopper | Role.Devotee, "ffffff"), ("m005", 'o', Role.Elder | Role.Shopper, "ffffff"), ("m013", 'o', Role.Shopper | Role.Devotee, "ffffff"),
        ("m018", 'o', Role.Keeper | Role.Shopper | Role.Devotee, "ffffff"), ("m008", 'o', Role.Shopper | Role.Devotee, "ffffff"),
        ("m010", 'f', Role.Elder | Role.Devotee, "ffffff"), ("m012", 'f', Role.Elder | Role.Devotee | Role.Shopper, "ffffff"), ("m009", 'f', Role.Elder | Role.Devotee, "ffffff"),
        ("m016", 'u', Role.Shopper | Role.Devotee, "23262d 5b2027 2d4a63"), ("m025", 'u', Role.Shopper | Role.Devotee, "2a3b57 1f2022 6b3a22"),
        ("m011", 'u', Role.Shopper, "3a4a34 7a2a24 26282e"), ("m004", 'u', Role.Elder | Role.Devotee, "33363c 4a3527 27384a"),
        ("f012", 'u', Role.Shopper | Role.Devotee, "7a2440 2f4f6b c07a35"), ("f020", 'u', Role.Shopper, "8a2f2f 31525a 5b3a63"), ("f005", 'u', Role.Shopper | Role.Devotee, "4b2c50 a34b2c 2b3440"),
        ("f009", 'c', Role.Shopper | Role.Devotee, "ffffff"), ("f017", 'c', Role.Shopper, "ffffff"), ("f018", 'c', Role.Shopper, "ffffff"), ("m010", 'c', Role.Shopper | Role.Elder, "ffffff"),
        ("f012", 'i', Role.Pupil, "ffffff"), ("m027", 'i', Role.Pupil, "ffffff"), ("m011", 'i', Role.Pupil, "ffffff"),
        // Hari, who brings Mira her oranges.
        ("m112", 'c', Role.Courier, "ffffff"),
        // The motorbikes' and the taxis' own.
        ("m003", 'j', Role.Rider, "2b3a55 6b2a2a 3f4a3a"), ("m005", 'j', Role.Rider, "4a4f57 7a5a3a 274a48"), ("m009", 'j', Role.Rider, "a8452f 2f5d86 b9a06a"),
        ("m013", 'j', Role.Rider, "30343a 50603a 5a3226"), ("m017", 'j', Role.Rider, "8f8a7c 33506e 6a3a3a"), ("m024", 'j', Role.Rider, "23404a 8a6a3c 3a3c44"),
        ("m025", 'j', Role.Rider, "b23a2e 2d2f35 4b7291"), ("m004", 'j', Role.Rider, "5b6b4a 7d7468 2e3f63"),
        ("f008", 'j', Role.Rider, "8c2f4a 2f4a5c c9b79a"), ("f014", 'j', Role.Rider, "3b3f4a a85a4a 5f8a86"), ("f016", 'j', Role.Rider, "c8a24a 6a3a58 d9d2c4")
    ];

    /// <summary>Everybody whose figure is among the cast, with the gestures of the bazaar. The temple on the hill asks for some
    /// of the cuts only, each named by its rig and letter, and for gestures of its own.</summary>
    internal static Look[] Make(IReadOnlyList<PackedScene> cast, Node host, Texture2D grain, IReadOnlySet<string>? cuts = null, Clip[]? clips = null)
    {
        ulong start = Time.GetTicksMsec();
        var chosen = Table.Where(t => cuts?.Contains(t.Rig + t.Cut) != false).ToArray();
        // Find each rig's file by the texture names it was made with.
        var wanted = chosen.Select(t => t.Rig).ToHashSet();
        var rigs = new Dictionary<string, Rig>();
        foreach (var scene in cast)
        {
            if (rigs.Count == wanted.Count) break;
            var rig = Rig.Read(scene, host, wanted);
            if (rig is not null) rigs.TryAdd(rig.Id, rig);
        }
        ulong read = Time.GetTicksMsec();
        var list = rigs.Values.ToArray();
        // Many figures were modelled over the same few skeletons. Each of those rehearses once.
        var builds = new List<Rig>();
        var build = new int[list.Length];
        for (int i = 0; i < list.Length; i++)
        {
            build[i] = builds.FindIndex(b => b.Shares(list[i]));
            if (build[i] >= 0) continue;
            build[i] = builds.Count;
            builds.Add(list[i]);
        }
        clips ??= [.. Enum.GetValues<Clip>().Where(c => !Acting.OnTheHill(c))];
        var staging = new Staged[builds.Count * clips.Length];
        Parallel.For(0, staging.Length, i => staging[i] = new Acting(builds[i / clips.Length]).Stage(clips[i % clips.Length]));
        var moves = builds.Select((_, i) => Rehearse(builds[i], clips, staging.AsSpan(i * clips.Length, clips.Length))).ToArray();
        ulong staged = Time.GetTicksMsec();
        var table = chosen.Where(t => rigs.ContainsKey(t.Rig)).ToArray();
        var looks = new Look[table.Length];
        var meshes = new CutMesh[table.Length];
        Parallel.For(0, table.Length, i =>
        {
            var (id, cut, role, dyes) = table[i];
            int at = Array.IndexOf(list, rigs[id]);
            looks[i] = new Look
            {
                Rig = rigs[id], Role = role, Cut = cut, Moves = moves[build[at]], Dyes = dyes.Split(' ').Select(d => new Color(d)).ToArray(),
                Load = cut == 'p' ? Prop.Doko : cut == 'q' ? Prop.Sack : Prop.Always
            };
            // By their place in the whole table: in the lab, with only a few of them, they wear what they wear in the city.
            meshes[i] = Tailor(looks[i], cut, Array.IndexOf(Table, table[i]), clips.Contains(Clip.WalkBeads));
        });
        ulong sewn = Time.GetTicksMsec();
        var shader = GD.Load<Shader>("res://shaders/crowd.gdshader");
        var bones = moves.Select(m => ImageTexture.CreateFromImage(m.Bones)).ToArray();
        foreach (var m in moves) m.Bones.Dispose();
        var textiles = Textiles.Loom();
        var pores = Complexion.Pores();
        var materials = list.Select((rig, i) =>
        {
            var m = new ShaderMaterial { Shader = shader };
            m.SetShaderParameter("bones", bones[build[i]]);
            m.SetShaderParameter("shins", new Vector2I(rig.Legs[0].Lower, rig.Legs[1].Lower));
            m.SetShaderParameter("body_map", rig.BodyMap);
            m.SetShaderParameter("head_map", rig.HeadMap);
            m.SetShaderParameter("pores", pores);
            m.SetShaderParameter("head_bumps", rig.HeadBumps);
            if (rig.HairMap is not null) m.SetShaderParameter("hair_map", rig.HairMap);
            m.SetShaderParameter("grain", grain);
            m.SetShaderParameter("fabric", textiles);
            return m;
        }).ToArray();
        long triangles = 0;
        for (int i = 0; i < looks.Length; i++)
        {
            looks[i].Material = materials[Array.IndexOf(list, looks[i].Rig)];
            looks[i].Meshes = Levels(meshes[i]);
            triangles += looks[i].Meshes[0].SurfaceGetArrayIndexLen(0) / 3;
        }
        GD.Print($"Asan's people: {looks.Length} looks from {list.Length} figures of {builds.Count} builds, {triangles / Math.Max(1, looks.Length)} triangles each, read {read - start} ms, staged {staged - read} ms, sewn {sewn - staged} ms, ready {Time.GetTicksMsec() - sewn} ms");
        return looks;
    }

    private static Moves Rehearse(Rig rig, Clip[] clips, ReadOnlySpan<Staged> staged)
    {
        var acting = new Acting(rig);
        var moves = new Moves();
        var all = new List<Transform3D[]>();
        for (int i = 0; i < clips.Length; i++)
        {
            moves.Rows[clips[i]] = (all.Count, staged[i].Frames.Length - 1);
            moves.Cues[clips[i]] = staged[i].Cues;
            all.AddRange(staged[i].Frames);
        }
        foreach (var clip in clips)
        {
            if (!Acting.Gait(clip)) continue;
            moves.Still[clip] = all.Count;
            all.Add(acting.Still(all, moves.Rows[clip], moves.Rows.GetValueOrDefault(Clip.Stand, moves.Rows[clip])));
        }
        moves.Palms = [.. all.SelectMany(pose => new[] { acting.Palm(pose, 0), acting.Palm(pose, 1) })];
        moves.Skulls = [.. all.Select(pose => pose[rig.Crown])];
        moves.Turns = [.. all.SelectMany(pose => pose.Select(b => b.Basis.GetRotationQuaternion()))];
        moves.Roots = [.. all.Select(pose => pose[0].Origin)];
        moves.Stands = acting.Stands(all, moves);
        var data = new Half[all.Count * rig.Count * 12];
        acting.Write(all, data);
        moves.Bones = Image.CreateFromData(rig.Count * 3, all.Count, false, Image.Format.Rgbah, System.Runtime.InteropServices.MemoryMarshal.AsBytes(data.AsSpan()).ToArray());
        return moves;
    }

    private readonly record struct CutMesh(ImporterMesh Mesh, Vector3[] At, Vector3[] Normal, int[] Portrait, int[] Hats);

    private static ArrayMesh[] Levels(CutMesh cut)
    {
        var mesh = cut.Mesh;
        var made = new ArrayMesh[4];
        using var arrays = mesh.GetSurfaceArrays(0);
        // Clothes are thinned out with distance, faces only where they are a few pixels high. The last one casts the shadows.
        int[][] budget = [[int.MaxValue, int.MaxValue, int.MaxValue], [3400, int.MaxValue, int.MaxValue], [850, 900, 240], [2200, 900, 300]];
        for (int level = 0; level < made.Length; level++)
        {
            int[] Thin(int surface)
            {
                using var own = mesh.GetSurfaceArrays(surface);
                int[] index = own[(int)Mesh.ArrayType.Index].AsInt32Array();
                for (int l = 0; l < mesh.GetSurfaceLodCount(surface) && index.Length / 3 > budget[level][surface]; l++) index = mesh.GetSurfaceLodIndices(surface, l);
                return index;
            }
            // Close detail grows out of the very same edges used at street distance.
            // The lining and crown keep their exact fit through both levels.
            int[] head = level == 0 ? cut.Portrait : Thin(1);
            int[] hat = level < 2 || cut.Hats.Length == 0 ? cut.Hats : Thin(2);
            made[level] = Pack(arrays, cut.At, cut.Normal, [.. Thin(0), .. head, .. hat]);
        }
        mesh.Dispose();
        return made;
    }

    private static ArrayMesh Pack(Godot.Collections.Array from, Vector3[] at, Vector3[] normal, int[] index)
    {
        // Keep only the vertices this level uses.
        var map = new int[at.Length];
        Array.Fill(map, -1);
        var order = new List<int>();
        for (int i = 0; i < index.Length; i++)
        {
            if (map[index[i]] < 0) { map[index[i]] = order.Count; order.Add(index[i]); }
            index[i] = map[index[i]];
        }
        T[] Take<T>(T[] all, int stride = 1)
        {
            var some = new T[order.Count * stride];
            for (int i = 0; i < order.Count; i++) Array.Copy(all, order[i] * stride, some, i * stride, stride);
            return some;
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = Take(at);
        arrays[(int)Mesh.ArrayType.Normal] = Take(normal);
        arrays[(int)Mesh.ArrayType.TexUV] = Take(from[(int)Mesh.ArrayType.TexUV].AsVector2Array());
        arrays[(int)Mesh.ArrayType.TexUV2] = Take(from[(int)Mesh.ArrayType.TexUV2].AsVector2Array());
        foreach (var custom in new[] { Mesh.ArrayType.Custom0, Mesh.ArrayType.Custom1, Mesh.ArrayType.Custom2, Mesh.ArrayType.Custom3 })
            arrays[(int)custom] = Take(from[(int)custom].AsByteArray(), 4);
        arrays[(int)Mesh.ArrayType.Index] = index;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    // Rear extent of the shipped collision profiles, in metres at scale 1. Measured
    // on a0348138 (Windows run 52346853172). Below the 5 cm pack threshold the
    // standing capsule alone applies. A hood, fold or strap must never add a pack.
    private static float Clearance(string outfit) => outfit switch
    {
        "f001t" => 0.39916807f,
        "f002k" => 0.21657236f,
        "f004t" => 0.45410514f,
        "f006x" => 0.406354f,
        "f007c" => 0.21788946f,
        "f009g" => 0.37055293f,
        "f011k" => 0.23031628f,
        "f012g" => 0.41871685f,
        "f012s" => 0.19297716f,
        "f012u" => 0.19912595f,
        "f014k" => 0.18783726f,
        "f015t" => 0.4003425f,
        "f016e" => 0.18996896f,
        "f016k" => 0.1899479f,
        "f019x" => 0.40952533f,
        "f020k" => 0.19051437f,
        "m001x" => 0.38388607f,
        "m002t" => 0.37526464f,
        "m003q" => 0.5307108f,
        "m007t" => 0.38840604f,
        "m009t" => 0.38057446f,
        "m011b" => 0.35116673f,
        "m012t" => 0.36146381f,
        "m013p" => 0.59361887f,
        "m014t" => 0.37723267f,
        "m017q" => 0.52924424f,
        "m018m" => 0.2096233f,
        "m019x" => 0.39251631f,
        "m020m" => 0.19550541f,
        "m024p" => 0.5978577f,
        "m025b" => 0.35302463f,
        _ => 0
    };

    private static CutMesh Tailor(Look look, char cut, int seed, bool beads)
    {
        var rig = look.Rig;
        var w = new Wardrobe(rig);
        w.Sculpt(seed, look.Role);
        w.Lower(cut, seed);
        float hip = rig.Bind[rig.Legs[0].Upper].Origin.Y, knee = rig.Bind[rig.Legs[0].Lower].Origin.Y;
        float waist = rig.Bind[rig.Spine].Origin.Y + .04f, neck = rig.Bind[rig.Neck].Origin.Y;
        // Figures modelled in long sleeves keep them under any cloth.
        bool bare = rig.Id is "f001" or "f003" or "f006" or "f008" or "f010" or "f013" or "f019" or "m001" or "m002" or "m017" or "m019" or "m021";
        Color cream = new("d8cfb8");
        var wool = new[] { new Color("7d6a5a"), new("8c3b3b"), new("57606e"), new("6b3f56"), new("4f5b45") }[seed % 5];
        // How far down a shirt or a jersey comes: over the tail of the jacket that some were modelled in.
        float tail = rig.Id is "m004" or "m005" or "m008" or "m020" or "f003" or "f014" ? .785f : rig.Id == "m016" ? .795f : rig.Id is "m010" or "m013" ? .815f : .84f;
        var print = (seed % 6) switch { 0 => Weave.Buti, 4 => Weave.Stripe, _ => Weave.Cotton };
        // Preserve table order and the one dye draw per wearer, including
        // those previously wearing the original body texture.
        if (look.Dyes.Length == 1 && look.Dyes[0] == Colors.White)
            look.Dyes = (seed % 5) switch
            {
                0 => [new("274657"), new("626652"), new("923d35")],
                1 => [new("804937"), new("47434e"), new("b98236")],
                2 => [new("565e61"), new("303b56"), new("32645e")],
                3 => [new("34463c"), new("704055"), new("8c8472")],
                _ => [new("4e5769"), new("8a5336"), new("293335")]
            };

        void Shirt(bool shortSleeve, Weave cloth, bool buttons)
        {
            w.Use(1, cloth);
            w.Cover(waist - .14f, neck - (buttons ? .004f : .014f), shortSleeve && bare ? .7f : 2.02f, .007f, under: !bare);
            w.Band(waist - .07f, tail);
            if (buttons) w.Fronts(tail, neck, 0, true, true, shirt: true);
        }
        void Jacket(bool open, bool hood, bool pockets = true)
        {
            float gap = open ? .038f : 0;
            float hem = hood ? tail + .025f : tail - .012f;
            var lining = seed % 4 == 1 ? Weave.Stripe : Weave.Cotton;
            Color shirt = seed % 2 == 0 ? cream : new("9baab0");
            if (open)
            {
                w.Use(0, lining, shirt);
                w.Cover(waist - .133f, neck - .008f, 1.88f, .005f, under: !bare, finish: false);
            }
            w.Use(1, hood ? Weave.Wool : seed % 3 == 0 ? Weave.Twill : Weave.Shell);
            w.Cover(waist - .125f, neck + .006f, 2.02f, hood ? .019f : .016f, 5, !bare && !open, opening: gap);
            if (open) w.JacketHem(hem, gap, lining, shirt);
            else
            {
                w.Band(waist - .073f, hem + .025f, .009f);
                w.Use(1, hood ? Weave.Rib : Weave.Binding, new("dedbd6"));
                w.Band(hem + .047f, hem - .006f);
            }
            w.Use(1, hood ? Weave.Wool : Weave.Shell);
            w.Fronts(hem, neck, gap, !hood, pockets);
            if (hood) w.Hood();
        }
        void Jersey()
        {
            w.Use(1, Weave.Wool);
            w.Cover(waist - .13f, neck, 2.02f, .016f, 5, !bare);
            w.Band(waist - .05f, tail + .025f);
            w.Use(1, Weave.Rib, new("e4e0db"));
            w.Band(tail + .052f, tail - .008f, .003f);
        }
        void Waistcoat(float top)
        {
            w.Cover(top - .07f, neck - .04f, -.035f, .017f, vee: .13f);
            w.Band(top, waist - .13f, .006f);
            w.Fronts(waist - .13f, neck - .125f, 0, false, false, shirt: true);
        }
        void Topi()
        {
            // Every third is the plain black one of Bhaktapur.
            if (seed % 3 == 1) w.Use(0, Weave.Felt, new("323233"));
            else w.Use(0, Weave.Dhaka, cream);
            w.Topi();
        }
        void Down()
        {
            w.Use(1, Weave.Quilt);
            w.Cover(waist - .06f, neck + .012f, 2.06f, .02f, 6, !bare);
            w.Band(waist - .02f, tail, .012f);
            w.Fronts(tail, neck, 0, false, true);
        }
        void Knitted(int which)
        {
            w.Use(0, Weave.Wool, new[] { wool, new("2a2c33"), new("b9ad95"), new("a8462c") }[(seed + which) % 4]);
            if (which == 0) w.Beanie();
            else w.Muffler(seed % 4 < 2);
        }
        var pose = rig.Stand;
        switch (cut)
        {
            case 'k':
                w.Use(1, print);
                w.Cover(hip - .06f, neck - .005f, !bare ? 2.06f : seed % 2 == 0 ? .75f : 1.5f, .006f, under: !bare);
                // Over a figure that was modelled in a skirt it is a long one.
                w.Fall(waist + .02f, knee + (rig.Id is "f002" or "f011" or "f016" ? -.07f : seed % 2 == 0 ? .02f : .13f), .012f, .05f, true);
                // A thin scarf thrown back over both shoulders, or a woollen shawl against the cold.
                if (seed % 3 == 1) { w.Use(0, Weave.Felt, wool); w.Shawl(); break; }
                w.Use(2, seed % 3 == 0 ? Weave.Plain : Weave.Buti);
                w.Dupatta(waist - .2f);
                break;
            case 's':
                w.Use(2, Weave.Plain);
                w.Cover(waist - .14f, neck - .02f, !bare ? 2.06f : .6f, .005f, under: !bare);
                w.Use(1, Weave.Zari);
                w.Fall(waist + .05f, .055f, .014f, .07f, false, .007f);
                w.Pallu(hip + .02f);
                break;
            case 'e':
                w.Use(2, Weave.Plain);
                w.Cover(waist - .05f, neck + .008f, 2.06f, .005f, under: !bare);
                w.Use(0, Weave.Wool, wool);
                w.Cover(waist - .02f, neck - .03f, 1.95f, .014f, 5, vee: .16f, slope: .3f);
                w.Use(1, Weave.Zari);
                w.Fall(waist + .05f, .055f, .014f, .07f, false, .007f);
                if (seed % 2 != 0) w.Pallu(waist);
                // A long cloth is wound round the waist over the sari, and holds it.
                w.Use(0, Weave.Plain, new[] { new Color("c6b48a"), new("7a2a35"), new("d9d3c4") }[seed % 3]);
                w.Band(waist + .075f, waist - .05f, .009f);
                w.Use(0, Weave.Felt, new[] { new Color("6b5a4c"), new("7c3434"), new("4c5563"), new("8a7a62") }[seed % 4]);
                if (seed % 2 == 0) w.Shawl();
                else w.Muffler(true);
                break;
            case 'h':
                w.Use(2, Weave.Plain);
                w.Cover(waist - .08f, neck + .008f, 2.06f, .006f, under: !bare);
                w.Use(1, Weave.Felt);
                w.Cover(waist - .02f, neck - .03f, -.03f, .015f, 4, vee: .17f, slope: .46f);
                var skirt = w.Fall(waist + .03f, .075f, .014f, .045f, false, .006f);
                w.Use(0, Weave.Plain, new[] { new Color("8e2f3e"), new("3f6f64"), new("b8862f") }[seed % 3]);
                w.Band(waist + .055f, waist - .015f, .008f);
                w.Pangden(skirt, knee - .13f);
                if (seed % 3 == 0) Knitted(1);
                else w.Necklace();
                break;
            case 'm':
                // A vest or a fleece in saffron or maroon, the lower robe, and the long shawl from the right hip over the left shoulder.
                if (rig.Id is "m008" or "m016") w.Use(0, Weave.Twill, new[] { new Color("b9721c"), new("a8541c") }[seed / 2 % 2]);
                else w.Use(1, Weave.Twill);
                w.Cover(waist - .03f, neck + .012f, 2.06f, .01f, 5, !bare);
                // Keep the aslant shoulder wrap and pleated lower robe together.
                w.Use(1, seed % 3 == 0 ? Weave.Felt : Weave.Cotton);
                w.Cover(waist + .015f, neck - .006f, seed % 2 == 0 ? .72f : .9f, .023f, 5, aslant: true);
                w.Fall(waist + .04f, seed % 2 == 0 ? .12f : .092f, .014f, seed % 3 == 0 ? .078f : .052f, false, .009f);
                w.Use(seed % 3 == 0 ? 0 : 1, Weave.Rib, seed % 3 == 0 ? new("916228") : null);
                w.Band(waist + .06f, waist, .007f);
                w.Use(0, Weave.Cotton, new[] { new Color("802534"), new("721f26"), new("752034") }[seed % 3]);
                w.Pallu(waist - (seed % 2 == 0 ? .092f : .162f), seed % 3 == 0 ? .095f : .13f);
                // Those who weren't modelled bald wear a cap over it.
                if (rig.Id is "m015" or "m018") break;
                w.Shaven();
                w.Use(1, Weave.Felt);
                w.Beanie();
                break;
            case 'd':
                w.Use(1, Weave.Cotton);
                w.Cover(hip - .06f, neck, bare ? 1.9f : 2.06f, .007f, under: !bare);
                w.Fall(waist + .02f, knee + .17f, .016f, .07f, true);
                w.Use(0, Weave.Twill, new[] { new Color("37383c"), new("4a3b32"), new("2e3a4a") }[seed % 3]);
                Waistcoat(waist + .035f);
                Topi();
                break;
            case 'w':
                w.Use(1, seed % 2 == 0 ? Weave.Cotton : Weave.Check);
                w.Cover(waist - .16f, neck, !bare ? 2.06f : 1.1f, .006f, under: !bare);
                w.Band(waist - .08f, tail);
                w.Use(0, Weave.Wool, new[] { new Color("4a3b30"), new("3b4450"), new("5a2f2f") }[seed % 3]);
                Waistcoat(waist - .02f);
                // His hair is tied up behind: no topi goes over that.
                if (rig.Id != "m017") Topi();
                break;
            case 'c':
                if (rig.Id is "m008" or "m016" or "m020") Jacket(true, false);
                else if (rig.Id is "f017" or "m027") Jacket(false, true);
                else if (rig.Id is "m009" or "f018" or "m112") Shirt(true, seed % 2 == 0 ? Weave.Cotton : Weave.Check, true);
                else if (seed % 2 == 1) Jacket(true, true);
                else Jersey();
                break;
            case 'v':
                Jersey();
                Topi();
                break;
            case 'o':
                if (seed % 3 == 1) Jersey();
                else Jacket(true, false);
                Topi();
                if (seed % 2 == 0) Knitted(1);
                break;
            case 'f':
                Jacket(seed % 2 == 1, false);
                w.Use(0, Weave.Felt, new[] { new Color("4a3d30"), new("2c2b2d"), new("6b6250") }[seed % 3]);
                w.Brim(.058f, .1f, .01f);
                w.Use(0, Weave.Plain, new("1d1a18"));
                w.Hatband();
                if (seed % 2 == 0) Knitted(1);
                break;
            case 'u':
                if (seed % 3 == 1) Jacket(false, true);
                else if (seed % 3 == 2) Jacket(true, false);
                else Down();
                if (seed % 3 == 0) Knitted(0);
                break;
            case 'j':
                w.Use(1, (seed % 3) switch { 0 => Weave.Wool, 1 => Weave.Plain, _ => Weave.Check });
                w.Cover(waist - .12f, neck, 2.06f, .011f, 5, !bare);
                w.Band(waist - .03f, tail);
                // Every other one has a sleeveless down jacket over it, as half the city does in winter.
                if (seed % 2 == 0) break;
                w.Use(0, Weave.Quilt, new[] { new Color("2b2f38"), new("4a1f22"), new("24394f") }[seed % 3]);
                w.Cover(waist - .06f, neck - .01f, -.02f, .027f, 6);
                w.Band(waist - .02f, tail + .05f, .012f);
                break;
            case 'p':
            case 'q':
                w.Use(1, cut == 'p' ? Weave.Check : Weave.Twill);
                w.Cover(waist - .12f, neck, bare ? 1.05f : 2.06f, .008f, under: !bare);
                w.Band(waist - .03f, tail);
                pose = new Acting(rig).Stage(Clip.WalkLoad).Frames[0];
                if (cut == 'p') w.Doko(rig.Id == "m013", pose);
                else w.Load(seed % 2 == 0 ? new Color("b39869") : new Color("d6d6ce"), pose);
                break;
            case 'a':
                w.Use(1, seed % 2 == 0 ? Weave.Cotton : Weave.Check);
                w.Cover(waist - .12f, neck, bare ? 1.05f : 2.06f, .006f, under: !bare);
                w.Band(waist - .03f, tail);
                w.Use(0, Weave.Plain, new[] { new Color("6d2a25"), new Color("2f4a63") }[seed % 2]);
                w.Apron(neck - .16f, knee + .08f);
                w.ApronPocket();
                break;
            case 'b':
            case 'g':
                look.Size = cut == 'b' ? .76f : .8f;
                w.Use(1, Weave.Plain);
                w.Cover(waist - .12f, neck, bare ? 1.05f : 2.06f, .01f, under: !bare);
                w.Band(waist - .03f, tail);
                w.Fronts(tail, neck, 0, true, false, shirt: true);
                w.Use(0, Weave.Plain, new("26304a"));
                if (cut == 'g') w.Fall(waist, knee - .02f, .012f, .1f, false, .012f);
                w.Use(0, Weave.Plain, seed % 2 == 0 ? new("b3342f") : new("2b5fa3"));
                w.Satchel(1, seed);
                w.Child(1.17f);
                break;
            case 'i':
                look.Size = .64f + .05f * (seed % 3);
                if (seed % 2 == 0) Jacket(false, true);
                else Jersey();
                if (seed % 2 == 0) Knitted(0);
                w.Child(1.22f);
                break;
            case 't':
            case 'x':
                if (cut == 'x') Down();
                else if (seed % 3 == 0 && bare) Shirt(true, Weave.Cotton, false);
                else if (seed % 3 == 1) Jacket(true, false, false);
                else if (seed % 3 == 2) Jersey();
                else Shirt(false, Weave.Cotton, true);
                w.Use(0, Weave.Plain, new[] { new Color("c0572a"), new("3f6f62"), new("2d4468"), new("3a3b3f") }[seed % 4]);
                w.Satchel(1.15f, seed);
                // Against the sun of the hills, or against their cold.
                if (seed % 4 == 0) { w.Use(0, Weave.Plain, new("b8a888")); w.Brim(.07f, .085f, .022f); }
                else if (seed % 4 == 1) Knitted(0);
                else if (seed % 4 == 2 && !rig.Woman) { w.Use(0, Weave.Plain, new[] { new Color("2b3a55"), new("5a5f52"), new("8a2a26") }[seed % 3]); w.Cap(); }
                break;
        }
        if (cut is 'k' or 's' or 'e')
        {
            w.Use(0, Weave.Plain, new("a3101c"));
            w.Tika();
        }
        if ((look.Role & Role.Rider) != 0) w.Helmet(seed % 3 == 0 ? 2 : 0, seed % 3 == 0 ? Colors.White : new[] { new Color("151618"), new("d9dad8"), new("6f1a1c"), new("23364f") }[seed % 4]);
        if ((look.Role & Role.Elder) != 0) w.Blush(cut == 'e' ? .55f : .8f);
        if ((look.Role & (Role.Elder | Role.Shopper)) != 0) w.Glass(new Acting(rig).Stage(Clip.Rest).Frames[60]);
        if (beads) w.Beads(new Acting(rig).Stage(Clip.WalkBeads).Frames[0]);
        // What little hair he was modelled with lies on his scalp in patches.
        if (rig.Id == "m004") w.Cropped();
        look.Bulk = w.Girth();
        (look.Behind, look.Ahead) = w.Length(pose);
        look.PassageBack = Clearance(rig.Id + cut);
        var mesh = w.Mesh(out var at, out var normal, out var portrait, out var hats);
        return new(mesh, at, normal, portrait, hats);
    }
}
