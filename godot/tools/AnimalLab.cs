using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Everest.Core.Kathmandu.Animals;
using Everest.Kathmandu.Animals;
using Godot;

// Only in a CheckBazaar build: the dogs and cows on an empty street, for a close look at their coats and how they move.
// It loads in seconds. See docs/kathmandu-animals.md.
//   EVEREST_LAB=folder EVEREST_LAB_DO="dog:0 shot:name:x,y,z:tx,ty,tz:fov" godot res://tools/animal-lab.tscn
public partial class AnimalLab : Node3D
{
    // As it was modelled.
    private sealed class Stuffed(Anatomy kind, Vector3 at, float coat) : IFurred
    {
        public Vector3 Middle => at + Vector3.Up * .4f;
        public float Reach => 2;
        public Vector4 Own => new(coat, .37f, 0, .3f);
        public void Write(Span<float> rows)
        {
            for (int i = 0; i < Anatomy.Joints; i++)
            {
                var r = rows.Slice(i * 12, 12);
                r.Clear();
                r[0] = r[5] = r[10] = 1;
                (r[3], r[7], r[11]) = (at.X, at.Y, at.Z);
            }
            _ = kind;
        }
    }

    private readonly Camera3D _view = new() { Near = .03f, Far = 260 };
    private readonly string _folder = OS.GetEnvironment("EVEREST_LAB");
    private readonly List<IFurred> _all = [];
    private Coats? _coats;
    private DirectionalLight3D _sun = null!;

    private static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static Vector3 V(string s) => s.Split(',').Select(N).ToArray() is [var x, var y, var z] ? new(x, y, z) : default;

    public override async void _Ready()
    {
        try
        {
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(60, .2f, 60) }, Position = Vector3.Up * -.1f, MaterialOverride = new StandardMaterial3D { AlbedoColor = new("6a665f"), Roughness = .9f } });
            AddChild(_view);
            _view.MakeCurrent();
            AddChild(new WorldEnvironment
            {
                Environment = new Godot.Environment
                {
                    BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new("4f7fb5"), SkyHorizonColor = new("c3ccd2"), GroundHorizonColor = new("8d867a"), GroundBottomColor = new("5b564e") } },
                    AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = .8f, TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 4
                }
            });
            AddChild(_sun = new DirectionalLight3D { Rotation = new(-.85f, .65f, 0), LightColor = new("ffe7c4"), LightEnergy = 1.7f, ShadowEnabled = true, DirectionalShadowMaxDistance = 14, ShadowNormalBias = .6f });
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            GD.Print($"LAB ready {Time.GetTicksMsec()} ms");
            foreach (var step in OS.GetEnvironment("EVEREST_LAB_DO").Split(' ', StringSplitOptions.RemoveEmptyEntries)) await Do(step.Split(':'));
        }
        catch (Exception e) { GD.PrintErr("LAB failed " + e); }
        GD.Print("LAB done");
        GetTree().Quit();
    }

    private static Anatomy Kind(string name) => new(Godot.FileAccess.GetFileAsBytes($"res://animals/{name}.hide"));

    private async System.Threading.Tasks.Task Do(string[] a)
    {
        switch (a[0])
        {
            case "stuffed": // stuffed:dog:0,3,5  as they were modelled, in these coats, side by side
                {
                    var kind = Kind(a[1]);
                    _all.AddRange(a[2].Split(',').Select((c, i) => new Stuffed(kind, new(i * (a[1] == "cow" ? 1.6f : .7f), 0, 0), N(c))));
                    _coats = new Coats(this, a[1], kind, _all, 16);
                    return;
                }
            case "sun": _sun.Rotation = new(-Mathf.DegToRad(N(a[1])), Mathf.DegToRad(N(a[2])), 0); return;
            case "shot":
                {
                    _view.Position = V(a[2]);
                    _view.LookAt(V(a[3]));
                    _view.Fov = N(a[4]);
                    _coats!.Show(_view.Position, _view.GetFrustum(), 1);
                    for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var seen = GetViewport().GetTexture().GetImage();
                    seen.SaveJpg(Path.Combine(_folder, a[1] + ".jpg"), .92f);
                    GD.Print($"LAB {a[1]} {Time.GetTicksMsec()} ms, {_coats.Triangles} triangles");
                    return;
                }
            default: throw new ArgumentException(a[0]);
        }
    }
}
