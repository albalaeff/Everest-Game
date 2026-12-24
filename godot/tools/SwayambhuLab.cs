using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Everest.Core;
using Everest.Core.Kathmandu;
using Everest.Kathmandu;
using Everest.Swayambhu;
using Godot;

// Only in a CheckBazaar build: Swayambhu without a visitor, for pictures from anywhere. See docs/swayambhu.md.
//   EVEREST_LAB=folder EVEREST_LAB_DO="hour:16.6 shot:name:x,y,z:tx,ty,tz:fov" godot res://tools/swayambhu-lab.tscn
public partial class SwayambhuLab : Node3D
{
    private readonly Camera3D _view = new() { Near = .045f, Far = 34000 };
    private readonly string _folder = OS.GetEnvironment("EVEREST_LAB");
    private readonly CityDay _day = new(1);
    private Grounds _place = null!;
    private Panorama _valley = null!;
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
            _place = new Grounds(this, StreetMesh.Noise());
            GD.Print($"LAB grounds {Time.GetTicksMsec()} ms");
            _valley = new Panorama(this);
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
        _place.Step(dt, _day.Rain, _day.Daylight, 0);
        _valley.Step(1 - _day.Daylight);
        _sky.Step(.2f);
    }

    private async System.Threading.Tasks.Task Do(string[] a)
    {
        switch (a[0])
        {
            case "hour": _day.Advance((float)(((N(a[1]) - _day.LocalHour + 24) % 24) * 300)); break;
            case "step": for (float t = 0; t < N(a[1]); t += .05f) Step(.05f); break;
            case "shot":
                _view.Position = V(a[2]);
                _view.LookAt(V(a[3]));
                _view.Fov = N(a[4]);
                Step(.05f);
                for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using (var image = GetViewport().GetTexture().GetImage()) image.SaveJpg(Path.Combine(_folder, a[1] + ".jpg"), .92f);
                GD.Print($"LAB {a[1]} {Time.GetTicksMsec()} ms draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} tris={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)}");
                break;
        }
    }
}
