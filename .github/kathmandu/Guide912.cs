using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Everest.Core.Kathmandu;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

public partial class City
{
    // Disposable check on a public, pinned feature revision. The shipping game
    // receives no test files and its own canvas handles all of the input.
    private async Task CheckGuide(Action<string, Image> save, Action<bool, string> verify, Action<Vector3, float> stand)
    {
        async Task Draw(int count = 1)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        void Shot(string name)
        {
            using var image = GetViewport().GetTexture().GetImage();
            save(name, image);
            GD.Print($"GUIDE FRAME {name} size={image.GetSize()} tick={Engine.GetProcessFrames()} selected={Selection} target={Target} yaw={Heading:F3}");
        }
        void Tap(Key code)
        {
            using var key = new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = true };
            GetViewport().PushInput(key, true);
            GD.Print($"GUIDE KEY {code} page={Panel} paused={GetTree().Paused} selected={Selection} active={Target} pointer={GetViewport().GetMousePosition()}");
        }
        void PreviewGate()
        {
            var size = GetViewport().GetVisibleRect().Size;
            var scale = Math.Min(size.X / 1100, size.Y / 720);
            var point = new CityGuide(size.X / scale).Picture(18).GetCenter() * scale;
            using var hover = new InputEventMouseMotion { Position = point, GlobalPosition = point, Relative = new(6,4) };
            GetViewport().PushInput(hover, true);
        }

        // All map captures are opaque. Start with the 3D world hidden under
        // the HUD. Restore it for the full final-lane gameplay capture.
        GetViewport().Disable3D = true;
        await Draw(1);
        DisplayServer.WindowSetSize(new(1280,720));
        await Draw(3);
        verify(GetViewport().GetVisibleRect().Size == new Vector2(1280,720), "wide guide at 1280x720");
        verify(PrepareStairWalk(), "isolated post-arrivals visitor");
        verify(Engine.PhysicsTicksPerSecond == 60 && Engine.TimeScale == 1, "60 Hz simulation at 1x");
        GD.Print($"GUIDE RENDERER {RenderingServer.GetVideoAdapterName()}");
        Collected = true;
        var gate = Shechen.Site.Point(0, ShechenPlan.StreetGate);
        verify(Places.Length == 19 && Places[18].Point == gate, "street gate is the nineteenth destination");
        stand(Stupa + P(0,55), 0);
        Tap(Key.M);
        await Draw(3);
        PreviewGate();
        await Draw(11);
        Shot("boudha-to-shechen");
        verify(Selection == 18 && Target == 0 && Panel == Page.Map, "Boudha to Shechen preview");
        Tap(Key.Escape);
        stand(P(-469,-272),0);
        Tap(Key.M);
        Tap(Key.Up);
        await Draw(11);
        Shot("thamel-to-shechen");
        bool retained = Selection == 18 && Target == 0 && Panel == Page.Map;
        PreviewGate();
        await Draw(11);
        Shot("thamel-to-shechen-hover");
        Tap(Key.Enter);
        verify(Panel == Page.Play && Target == 18 && Route.Last() == gate && RouteAccent == 1,
            "Shechen confirmation immediately updates the route and accent");
        var corner = Shechen.Site.World(ShechenPlan.Approach[^4]);
        var along = corner.DirectionTo(gate);
        stand(corner, Mathf.Atan2(-along.X,-along.Z));
        _nav = 0;
        Tap(Key.M);
        await Draw(3);
        PreviewGate();
        await Draw(11);
        Shot("final-lane");
        Tap(Key.M);
        verify(Panel == Page.Play && Target == 18, "M closes without changing destination");
        GetViewport().Disable3D = false;
        await Draw(4);
        Shot("mini-final-lane");
        verify(Route.First().DistanceTo(corner) < 1 && Route.Last() == gate, "last lane terminates at the gate");
        verify(retained, "keyboard wraps from Thamel to Shechen and retains the preview");
        GD.Print("GUIDE COMPLETE");
    }
}
