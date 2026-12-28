using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Everest.Core;
using Everest.Core.Kathmandu;
using Everest.Core.Swayambhu.Monkeys;
using Everest.Kathmandu;
using Everest.Swayambhu;
using Godot;
using N3 = System.Numerics.Vector3;

// Only in a CheckBazaar build: Swayambhu without a visitor, for pictures from anywhere. See docs/swayambhu.md.
//   EVEREST_LAB=folder EVEREST_LAB_DO="hour:16.6 shot:name:x,y,z:tx,ty,tz:fov" godot res://tools/swayambhu-lab.tscn
public partial class SwayambhuLab : Node3D
{
    private readonly Camera3D _view = new() { Near = .045f, Far = 34000 };
    private readonly string _folder = OS.GetEnvironment("EVEREST_LAB");
    private readonly CityDay _day = new(1);
    private Grounds? _place;
    private Panorama? _valley;
    private ValleySky _sky = null!;

    private static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static Vector3 V(string s) => s.Split(',').Select(N).ToArray() is [var x, var y, var z] ? new(x, y, z) : default;

    public override async void _Ready()
    {
        try
        {
            var options = Options.Parse(OS.GetCmdlineUserArgs(), new Graphics()).Graphics;
            // A processor draws these pictures: smooth edges and fine shadows only when asked for.
            bool fine = OS.GetEnvironment("EVEREST_LAB_FINE") != "";
            GetViewport().Msaa3D = fine ? Viewport.Msaa.Msaa4X : Viewport.Msaa.Disabled;
            RenderingServer.DirectionalShadowAtlasSetSize(fine ? options.ShadowSize : 2048, true);
            _sky = new ValleySky(this, options, _day);
            _sky.Overlook(-100);
            // A bare floor is enough to look at the animals themselves, and quick.
            if (OS.GetEnvironment("EVEREST_LAB_BARE") != "") Floor();
            else
            {
                _place = new Grounds(this, StreetMesh.Noise());
                GD.Print($"LAB grounds {Time.GetTicksMsec()} ms");
                _valley = new Panorama(this);
            }
            AddChild(_view);
            _view.MakeCurrent();
            GD.Print($"LAB ready {Time.GetTicksMsec()} ms");
            foreach (var step in OS.GetEnvironment("EVEREST_LAB_DO").Split(' ', StringSplitOptions.RemoveEmptyEntries)) await Do(step.Split(':'));
        }
        catch (Exception e) { GD.PrintErr("LAB failed " + e); }
        GD.Print("LAB done");
        GetTree().Quit();
    }

    private void Step(float dt)
    {
        _place?.Step(dt, _day.Rain, _day.Daylight, 0);
        _valley?.Step(1 - _day.Daylight);
        _sky.Step(.2f);
    }

    private void Floor()
    {
        const float half = 14;
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(400, 400) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new("7d766b"), Roughness = .9f } });
        System.Numerics.Vector3[] corners = [new(-half, 0, -half), new(half, 0, -half), new(half, 0, half), new(-half, 0, half)];
        _ground = new Ground();
        _ground.Add(corners, [[0, 1, 2], [0, 2, 3]]);
        _ground.Settle();
        _solids = new Solids([corners[0], corners[1], corners[2], corners[0], corners[2], corners[3]]);
    }

    private Troop? _troop;
    private Pelts? _pelts;
    private readonly System.Collections.Generic.HashSet<int> _done = [];
    private Ground? _ground;
    private bool _drawn;
    private Solids? _solids;

    private void Write(string path)
    {
        using var w = new BinaryWriter(File.Create(path));
        void Put(System.Numerics.Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
        w.Write(_place!.Hard.Count);
        foreach (var v in _place!.Hard) Put(v);
        w.Write(_ground!.Patches.Count);
        foreach (var p in _ground.Patches)
        {
            w.Write(p.Corners.Length);
            foreach (var c in p.Corners) Put(c);
            foreach (int b in p.Beyond) w.Write(b);
        }
        w.Write(_ground.Patches.Sum(p => p.Links.Count));
        foreach (var l in _ground.Patches.SelectMany(p => p.Links))
        {
            w.Write(l.From); w.Write(l.To); w.Write(l.Cost); w.Write(l.Knots.Length);
            foreach (var k in l.Knots) { Put(k.At); Put(k.Up); w.Write((int)k.By); }
        }
        w.Write(_place!.Lines.Count);
        foreach (var l in _place!.Lines) { w.Write((int)l.Kind); w.Write(l.Radius); w.Write(l.Points.Length); foreach (var v in l.Points) Put(new(v.X, v.Y, v.Z)); }
        w.Write(_place!.Perches.Count);
        foreach (var (at, yaw) in _place!.Perches) { Put(new(at.X, at.Y, at.Z)); w.Write(yaw); }
    }

    private async System.Threading.Tasks.Task Do(string[] a)
    {
        switch (a[0])
        {
            case "hour": _day.Advance((float)(((N(a[1]) - _day.LocalHour + 24) % 24) * 300)); break;
            case "dig":
                // The monkeys' paths, written out for a simulation without the engine.
                ulong began = Time.GetTicksMsec();
                (_ground, _solids) = await Warren.Dig(_place!);
                GD.Print($"LAB dug {Time.GetTicksMsec() - began} ms: {_solids.Count} triangles, {_ground.Patches.Count} patches, {_ground.Islands} islands, {_ground.Patches.Sum(p => p.Links.Count)} links");
                if (a.Length > 1) Write(Path.Combine(_folder, a[1]));
                break;
            case "monkeys":
                // monkeys:count:seconds lived before anyone looks
                if (_ground is null) (_ground, _solids) = await Warren.Dig(_place!);
                _troop = _place is null ? new Troop(Den.Kind, _ground, _solids!, new Tuning { Count = (int)N(a[1]) }, [new Haunt("the floor", default, 5)], []) : Den.Settle(_ground, _solids!, _place, new Tuning { Count = (int)N(a[1]) });
                for (float t = 0; t < N(a[2]); t += 1 / 60f) _troop.Step(1 / 60f);
                _pelts = new Pelts(this, _troop);
                // Without their fur they are drawn quickly, and every joint shows.
                if (OS.GetEnvironment("EVEREST_LAB_SHORN") != "") _pelts.Some = 0;
                GD.Print($"LAB monkeys {_troop.Monkeys.Count} {Time.GetTicksMsec()} ms");
                break;
            case "near" or "face" or "film":
            {
                // near (or face):name:act or role or number:bearing,height,metres:fov  a picture of the next one that is at it
                // film:name:act or role or number:bearing,height,metres:fov:pictures:seconds between them
                Everest.Core.Swayambhu.Monkeys.Monkey? who = null;
                for (int i = 0; i < 60 * 240 && who is null; i++)
                {
                    _troop!.Step(1 / 60f);
                    who = _troop.Monkeys.Find(m => m.Id.ToString() == a[2] || (m.Body.Act.ToString() == a[2] && m.Body.Since > .5f || m.Role.ToString() == a[2] || m.Aim.ToString() == a[2]) && !_done.Contains(m.Id));
                }
                if (who is null) { GD.Print($"LAB {a[1]} none"); break; }
                _done.Add(who.Id);
                var look = V(a[3]);
                var ahead = who.Body.Ahead;
                float yaw = MathF.Atan2(-ahead.X, -ahead.Z) + Mathf.DegToRad(look.X);
                var middle = new Vector3(who.At.X, who.At.Y + .24f * who.Body.Size, who.At.Z);
                if (a[0] == "face")
                {
                    N3 head = who.Body.Rig.At[(int)Joint.Head], nose = who.Body.Rig.Mouth;
                    middle = new((head.X + nose.X) / 2, (head.Y + nose.Y) / 2 + .02f, (head.Z + nose.Z) / 2);
                    yaw = MathF.Atan2(head.X - nose.X, head.Z - nose.Z) + Mathf.DegToRad(look.X);
                }
                var from = middle + new Vector3(-MathF.Sin(yaw), 0, -MathF.Cos(yaw)) * look.Z + Vector3.Up * look.Y;
                string F(Vector3 v) => FormattableString.Invariant($"{v.X},{v.Y},{v.Z}");
                GD.Print($"LAB {a[1]}: {who.Role} {who.Id} {who.Aim} {who.Body.Act}");
                if (a[0] != "film") { await Do(["shot", a[1], F(from), F(middle), a[4]]); break; }
                Directory.CreateDirectory(Path.Combine(_folder, a[1]));
                var start = who.At;
                for (int i = 0; i < N(a[5]); i++)
                {
                    var gone = who.At - start;
                    Vector3 by = new(gone.X, gone.Y, gone.Z);
                    await Do(["shot", $"{a[1]}/{i:D3}", F(from + by), F(middle + by), a[4]]);
                    for (float t = 0; t < N(a[6]) - .001f; t += 1 / 60f) _troop!.Step(1 / 60f);
                }
                break;
            }
            case "step": for (float t = 0; t < N(a[1]); t += .05f) Step(.05f); break;
            case "shot":
                _view.Position = V(a[2]);
                _view.LookAt(V(a[3]));
                _view.Fov = N(a[4]);
                Step(.05f);
                _pelts?.Show(_view.Position, _view.GetFrustum(), 71 / _view.Fov);
                for (int i = _drawn ? 1 : 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                _drawn = true;
                using (var image = GetViewport().GetTexture().GetImage()) image.SaveJpg(Path.Combine(_folder, a[1] + ".jpg"), .92f);
                GD.Print($"LAB {a[1]} {Time.GetTicksMsec()} ms draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} tris={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)}");
                break;
        }
    }
}
