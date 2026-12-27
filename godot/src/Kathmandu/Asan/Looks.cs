using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu.Asan;

[Flags]
internal enum Role { Shopper = 1, Keeper = 2, Porter = 4, Pupil = 8, Visitor = 16, Elder = 32, Rider = 64, Cook = 128, Devotee = 256, Courier = 512 }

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
    /// <summary>First row and frame count of each clip in the figure's bone texture.</summary>
    internal Dictionary<Clip, (int From, int Count)> Rows => Moves.Rows;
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
    // rig, cut, role, dyes. Cuts: k kurta suruwal, s sari, e elder's sari and shawl, d daura and topi,
    // w waistcoat and topi, v a wool jersey and topi, p porter with a doko, q porter with a sack,
    // c as he dressed this morning, j a jacket or jersey for the road, a apron, b schoolboy, g schoolgirl, t visitor.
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
        ("m106", 'w', Role.Keeper, "d8d2c2 a5b4bd c9b487"), ("m003", 'd', Role.Shopper, "aeb4b2 cbbd98 8c8f86"),
        ("f001", 't', Role.Visitor, "ffffff"), ("m002", 't', Role.Visitor, "ffffff"), ("f004", 't', Role.Visitor, "ffffff"), ("m018", 't', Role.Visitor, "ffffff"),
        // Hari, who brings Mira her oranges.
        ("m112", 'c', Role.Courier, "ffffff"),
        // The motorbikes' and the taxis' own.
        ("m003", 'j', Role.Rider, "2b3a55 6b2a2a 3f4a3a"), ("m005", 'j', Role.Rider, "4a4f57 7a5a3a 274a48"), ("m009", 'j', Role.Rider, "a8452f 2f5d86 b9a06a"),
        ("m013", 'j', Role.Rider, "30343a 50603a 5a3226"), ("m017", 'j', Role.Rider, "8f8a7c 33506e 6a3a3a"), ("m024", 'j', Role.Rider, "23404a 8a6a3c 3a3c44"),
        ("m025", 'j', Role.Rider, "b23a2e 2d2f35 4b7291"), ("m106", 'j', Role.Rider, "5b6b4a 7d7468 2e3f63"),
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
        var meshes = new (ImporterMesh Mesh, Vector3[] At, Vector3[] Normal)[table.Length];
        Parallel.For(0, table.Length, i =>
        {
            var (id, cut, role, dyes) = table[i];
            int at = Array.IndexOf(list, rigs[id]);
            looks[i] = new Look
            {
                Rig = rigs[id], Role = role, Cut = cut, Moves = moves[build[at]], Dyes = dyes.Split(' ').Select(d => new Color(d)).ToArray(),
                Load = cut == 'p' ? Prop.Doko : cut == 'q' ? Prop.Sack : Prop.Always
            };
            meshes[i] = Tailor(looks[i], cut, i, clips.Contains(Clip.WalkBeads));
        });
        ulong sewn = Time.GetTicksMsec();
        var shader = GD.Load<Shader>("res://shaders/crowd.gdshader");
        var bones = moves.Select(m => ImageTexture.CreateFromImage(m.Bones)).ToArray();
        foreach (var m in moves) m.Bones.Dispose();
        var materials = list.Select((rig, i) =>
        {
            var m = new ShaderMaterial { Shader = shader };
            m.SetShaderParameter("bones", bones[build[i]]);
            m.SetShaderParameter("body_map", rig.BodyMap);
            m.SetShaderParameter("head_map", rig.HeadMap);
            m.SetShaderParameter("head_bumps", rig.HeadBumps);
            if (rig.HairMap is not null) m.SetShaderParameter("hair_map", rig.HairMap);
            m.SetShaderParameter("grain", grain);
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

    private static ArrayMesh[] Levels((ImporterMesh Mesh, Vector3[] At, Vector3[] Normal) cut)
    {
        var mesh = cut.Mesh;
        var made = new ArrayMesh[4];
        using var arrays = mesh.GetSurfaceArrays(0);
        // Clothes are thinned out with distance, faces only where they are a few pixels high. The last one casts the shadows.
        int[][] budget = [[int.MaxValue, int.MaxValue], [2200, int.MaxValue], [600, 900], [2200, 900]];
        for (int level = 0; level < made.Length; level++)
        {
            int[] Thin(int surface)
            {
                using var own = mesh.GetSurfaceArrays(surface);
                int[] index = own[(int)Mesh.ArrayType.Index].AsInt32Array();
                for (int l = 0; l < mesh.GetSurfaceLodCount(surface) && index.Length / 3 > budget[level][surface]; l++) index = mesh.GetSurfaceLodIndices(surface, l);
                return index;
            }
            made[level] = Pack(arrays, cut.At, cut.Normal, [.. Thin(0), .. Thin(1)]);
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
        foreach (var custom in new[] { Mesh.ArrayType.Custom0, Mesh.ArrayType.Custom1, Mesh.ArrayType.Custom2 })
            arrays[(int)custom] = Take(from[(int)custom].AsByteArray(), 4);
        arrays[(int)Mesh.ArrayType.Index] = index;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static (ImporterMesh, Vector3[], Vector3[]) Tailor(Look look, char cut, int seed, bool beads)
    {
        var rig = look.Rig;
        var w = new Wardrobe(rig);
        float hip = rig.Bind[rig.Legs[0].Upper].Origin.Y, knee = rig.Bind[rig.Legs[0].Lower].Origin.Y;
        float waist = rig.Bind[rig.Spine].Origin.Y + .04f, neck = rig.Bind[rig.Neck].Origin.Y;
        // Figures modelled in long sleeves keep them under any cloth.
        bool bare = rig.Id is "f016" or "f001" or "f005" or "f022" or "m002" or "m003" or "m017" or "m024";
        Color cream = new("d8cfb8"), khaki = new("8a7a58"), slate = new("4c535c"), dark = new("33323a");
        var trouser = new[] { khaki, slate, dark, new Color("5b4a3c") }[seed % 4];
        var print = new[] { Weave.Buti, Weave.Plain, Weave.Buti, Weave.Stripe }[seed % 4];
        switch (cut)
        {
            case 'k':
                w.Use(2, Weave.Plain);
                w.Recolour(hip + .1f);
                w.Use(1, print);
                w.Cover(hip - .06f, neck - .005f, !bare ? 2.06f : seed % 2 == 0 ? .75f : 1.5f, .006f, under: !bare);
                w.Fall(waist + .02f, knee + (seed % 2 == 0 ? .02f : .13f), .012f, .05f, true);
                w.Use(2, seed % 3 == 0 ? Weave.Plain : Weave.Buti);
                w.Dupatta(waist - .2f);
                break;
            case 's':
            case 'e':
                w.Use(2, Weave.Plain);
                w.Cover(waist - .14f, neck - .02f, !bare ? 2.06f : cut == 'e' ? 1.2f : .6f, .005f, under: !bare);
                w.Use(1, Weave.Zari);
                w.Fall(waist + .05f, .055f, .014f, .07f, false, .007f);
                w.Pallu(waist + .02f);
                if (cut == 'e')
                {
                    w.Use(0, Weave.Wool, new[] { new Color("7d6a5a"), new Color("8c3b3b"), new Color("57606e") }[seed % 3]);
                    w.Veil();
                }
                break;
            case 'd':
                w.Use(1, Weave.Plain);
                w.Recolour(hip + .1f);
                w.Cover(hip - .06f, neck, 1.9f, .007f, under: !bare);
                w.Fall(waist + .02f, knee + .17f, .016f, .07f, true);
                w.Use(0, Weave.Plain, new Color("37383c"));
                w.Cover(waist - .12f, neck - .03f, .12f, .02f);
                w.Use(0, Weave.Dhaka, cream);
                w.Topi();
                break;
            case 'w':
                w.Use(0, Weave.Plain, trouser);
                w.Recolour(hip + .06f);
                w.Use(1, seed % 2 == 0 ? Weave.Plain : Weave.Check);
                w.Cover(hip - .04f, neck, !bare ? 2.06f : 1.1f, .006f, under: !bare);
                w.Use(0, Weave.Wool, new[] { new Color("4a3b30"), new Color("3b4450"), new Color("5a2f2f") }[seed % 3]);
                w.Cover(waist - .1f, neck - .04f, .1f, .019f);
                w.Use(0, Weave.Dhaka, cream);
                w.Topi();
                break;
            case 'v':
                w.Use(0, Weave.Plain, trouser);
                w.Recolour(hip + .06f);
                w.Use(1, Weave.Wool);
                w.Cover(hip - .05f, neck, 2.06f, .013f, 5, !bare);
                w.Use(0, Weave.Dhaka, cream);
                w.Topi();
                break;
            case 'j':
                w.Use(0, Weave.Plain, seed % 2 == 0 ? new("2a3142") : trouser);
                w.Recolour(hip + .06f);
                w.Use(1, (seed % 3) switch { 0 => Weave.Wool, 1 => Weave.Plain, _ => Weave.Check });
                w.Cover(hip - .05f, neck, 2.06f, .011f, 5, !bare);
                // Every other one has a sleeveless down jacket over it, as half the city does in winter.
                if (seed % 2 == 0) break;
                w.Use(0, Weave.Plain, new[] { new Color("1d2026"), new Color("4a1f22"), new Color("24394f") }[seed % 3]);
                w.Cover(hip + .02f, neck - .01f, .16f, .027f, 6);
                break;
            case 'p':
            case 'q':
                w.Use(0, Weave.Plain, trouser);
                w.Recolour(hip + .06f);
                w.Use(1, cut == 'p' ? Weave.Check : Weave.Plain);
                w.Cover(hip - .05f, neck, bare ? 1.05f : 2.06f, .008f, under: !bare);
                if (cut == 'p') w.Doko(seed % 2 == 0 ? new Color("5d8a34") : new Color("cfd4b0"));
                else w.Load(seed % 2 == 0 ? new Color("b39869") : new Color("d6d6ce"));
                break;
            case 'a':
                w.Use(0, Weave.Plain, trouser);
                w.Recolour(hip + .06f);
                w.Use(1, Weave.Check);
                w.Cover(hip - .05f, neck, bare ? 1.05f : 2.06f, .006f, under: !bare);
                w.Use(0, Weave.Plain, new[] { new Color("6d2a25"), new Color("2f4a63") }[seed % 2]);
                w.Apron(neck - .16f, knee + .08f);
                break;
            case 'b':
            case 'g':
                look.Size = cut == 'b' ? .76f : .8f;
                w.Use(1, Weave.Plain);
                w.Cover(hip - .02f, neck, bare ? 1.05f : 2.06f, .01f, under: !bare);
                w.Use(0, Weave.Plain, new("26304a"));
                if (cut == 'b') w.Recolour(hip + .06f);
                else w.Fall(waist, knee - .02f, .012f, .1f, false, .012f);
                w.Use(0, Weave.Plain, seed % 2 == 0 ? new("b3342f") : new("2b5fa3"));
                w.Satchel(1);
                w.Child(1.17f);
                break;
            case 't':
                w.Use(0, Weave.Plain, seed % 2 == 0 ? new("c0572a") : new("3f6f62"));
                w.Satchel(1.15f);
                break;
        }
        if (rig.Woman && cut is 'k' or 's' or 'e')
        {
            w.Use(0, Weave.Plain, new("a3101c"));
            w.Tika();
        }
        if ((look.Role & Role.Rider) != 0) w.Helmet(seed % 3 == 0 ? 2 : 0, seed % 3 == 0 ? Colors.White : new[] { new Color("151618"), new("d9dad8"), new("6f1a1c"), new("23364f") }[seed % 4]);
        if ((look.Role & Role.Elder) != 0) w.Blush(cut == 'e' ? .55f : .8f);
        if ((look.Role & (Role.Elder | Role.Shopper)) != 0) w.Glass(new Acting(rig).Stage(Clip.Rest).Frames[60]);
        if (beads) w.Beads(new Acting(rig).Stage(Clip.WalkBeads).Frames[0]);
        look.Bulk = w.Girth();
        var mesh = w.Mesh(out var at, out var normal);
        return (mesh, at, normal);
    }
}
