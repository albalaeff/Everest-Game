using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Everest.Core;
using Everest.Core.Kathmandu;
using Everest.Kathmandu;
using Everest.Kathmandu.Houses;
using Everest.Kathmandu.Shrine;
using Godot;

// Only in a CheckBazaar build: the stupa alone on bare paving under the city's own sky, for a close look.
// It loads in seconds where the whole city takes minutes on a processor. See docs/kathmandu-boudhanath.md.
//   EVEREST_LAB=folder EVEREST_LAB_DO="hour:16.6 shot:name:x,y,z:tx,ty,tz:fov push:side,wheel,speed step:seconds
//     cast:figure:x,y,z:turn,high:coat:wear,dust ring[:first,last] trade:x,z,metres" godot res://tools/boudha-lab.tscn
public partial class BoudhaLab : Node3D
{
    private readonly Camera3D _view = new() { Near = .045f, Far = 4000 };
    private readonly string _folder = OS.GetEnvironment("EVEREST_LAB");
    private readonly CityDay _day = new(1);
    private Precinct _place = null!;
    private ValleySky _sky = null!;
    private Figures? _figures;
    private readonly List<HouseKit> _ring = [];

    private static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static Vector3 V(string s) => s.Split(',').Select(N).ToArray() is [var x, var y, var z] ? new(x, y, z) : default;

    public override async void _Ready()
    {
        try
        {
            var options = Options.Parse(OS.GetCmdlineUserArgs(), new Graphics()).Graphics;
            var vp = GetViewport();
            vp.Msaa3D = Viewport.Msaa.Msaa4X;
            RenderingServer.DirectionalShadowAtlasSetSize(options.ShadowSize, true);
            _sky = new ValleySky(this, options, _day) { Square = true };
            _place = new Precinct(this, Vector3.Zero, StreetMesh.Noise());
            foreach (var (r, y, colour) in new[] { (400f, -.02f, "8a7f70"), (67f, -.01f, "8d6a58"), (50.8f, 0f, "8f8b85") })
                AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = .02f, RadialSegments = 96 }, Position = Vector3.Up * (y - .01f), MaterialOverride = new StandardMaterial3D { AlbedoColor = new(colour), Roughness = .9f } });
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
        _place.Step(dt, _view.Position, _day);
        _sky.Step(.2f);
    }

    // Some of the houses round the square, on their plots, with the alleys between them and the houses along the lanes if wanted.
    private void Ring(int first, int last, bool lanes)
    {
        const int range = 165;
        var mesh = new StreetMesh(this, range);
        var parts = new HouseParts(this, range, mesh.Grain);
        parts.Surface.SetShaderParameter("square_middle", Vector2.Zero);
        for (int i = first; i <= last; i++) _ring.Add(HouseKit.OnSquare(parts, mesh, i, Vector3.Zero, 0));
        for (int i = 0; lanes && i < BoudhaHouses.Waysides.Length; i++) _ring.Add(HouseKit.OnLane(parts, mesh, i, Vector3.Zero, 0));
        foreach (var kit in _ring) kit.Build(false);
        if (lanes) Alleyway.Build(parts, mesh, Vector3.Zero, _ => 0);
        GD.Print($"LAB ring {last - first + 1} houses, {parts.Pieces} parts, {mesh.Pieces} pieces");
        parts.Flush();
        mesh.Flush();
    }

    // Their shops within so many metres of a place, with all they sell.
    private void Trade(float x, float z, float near)
    {
        var script = GD.Load<GDScript>("res://src/Kathmandu/ShopFront.gd");
        foreach (var front in _ring.SelectMany(k => k.Fronts).Where(f => new Vector2(f.At.X - x, f.At.Z - z).Length() < near))
        {
            var shop = script.New().As<Node3D>();
            shop.Position = front.At;
            shop.Rotation = Vector3.Up * front.Yaw;
            shop.Call("build", front.Trade, front.Width, front.Glazed, front.Look, Math.Abs((int)(front.At.X * 7 + front.At.Z * 13)), front.Outside, front.Awning);
            AddChild(shop);
            shop.Call("tell", front.Yaw, 1f, 1f);
        }
    }

    private async System.Threading.Tasks.Task Do(string[] a)
    {
        switch (a[0])
        {
            case "hour": _day.Advance((float)(((N(a[1]) - _day.LocalHour + 24) % 24) * 300)); break;
            case "rain":
                _day.Monsoon = true;
                for (int i = 0; i < 900; i++) _day.Advance(1 / 60f);
                break;
            case "step": for (float t = 0; t < N(a[1]); t += .05f) Step(.05f); break;
            // cast:shakya:x,y,z:turn,high:Bronze:wear,dust
            case "cast":
                var (size, age) = (a[3].Split(','), a[5].Split(','));
                (_figures ??= new(StreetMesh.Noise())).Put(this, a[1], new Figure(V(a[2]), Mathf.DegToRad(N(size[0])), N(size[1]), Enum.Parse<Coat>(a[4]), N(age[0]), N(age[1])));
                break;
            case "ring":
                var some = a.Length > 1 ? a[1].Split(',').Select(int.Parse).ToArray() : [0, BoudhaHouses.All.Length - 1];
                Ring(some[0], some[^1], a.Length < 2);
                break;
            case "trade":
                var about = a[1].Split(',').Select(N).ToArray();
                Trade(about[0], about[1], about[2]);
                break;
            case "push":
                var w = a[1].Split(',').Select(N).ToArray();
                for (int i = 0; i < (int)w[1]; i++) _place.Row((int)w[0]).Push(i, w[2]);
                break;
            case "shot":
                _view.Position = V(a[2]);
                _view.LookAt(V(a[3]));
                _view.Fov = N(a[4]);
                Step(.05f);
                for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using (var image = GetViewport().GetTexture().GetImage()) image.SaveJpg(Path.Combine(_folder, a[1] + ".jpg"), .92f);
                GD.Print($"LAB {a[1]} {Time.GetTicksMsec()} ms draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} tris={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)}");
                break;
        }
    }
}
