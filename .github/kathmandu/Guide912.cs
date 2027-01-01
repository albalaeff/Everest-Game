using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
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
            // The opaque atlas completely covers the city. Skip only invisible 3D
            // work for its held frames on the software adapter. All play frames
            // still use the original 3D renderer, and all HUD draws stay intact.
            GetViewport().Disable3D = Panel == Page.Map;
        }
        void Point(int i, bool click = false, Vector2? sidebar = null)
        {
            var size = GetViewport().GetVisibleRect().Size;
            var scale = Math.Min(size.X / 1100, size.Y / 720);
            var offset = new Vector2(0, (size.Y - 720 * scale) / 2);
            var p = (sidebar ?? new CityGuide(size.X / scale).Picture(i).GetCenter()) * scale + offset;
            using InputEventMouse pointer = click
                ? new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left }
                : new InputEventMouseMotion { Relative = new Vector2(3, 1) };
            pointer.Position = pointer.GlobalPosition = p;
            GetViewport().PushInput(pointer, true);
            if (click) GetViewport().Disable3D = Panel == Page.Map;
            GD.Print($"GUIDE POINTER {i} click={click} at={p} page={Panel} preview={Selection} active={Target}");
        }
        async Task Size(int w, int h)
        {
            DisplayServer.WindowSetSize(new(w,h));
            await Draw(2);
            verify(GetViewport().GetVisibleRect().Size == new Vector2(w,h), $"viewport {w}x{h} actual {GetViewport().GetVisibleRect().Size}");
        }
        async Task Stage(Vector3 point, float angle)
        {
            stand(point, angle);
            _nav = 0;
            await Draw(3);
            verify(!Driving && Panel == Page.Play && (Player with { Y = 0 }).DistanceTo(point) < 1.5f, $"stage at {point}");
        }

        await Draw(2);
        verify(Engine.PhysicsTicksPerSecond == 60 && Engine.TimeScale == 1, "60 Hz simulation at 1x");
        GD.Print($"GUIDE RENDERER {RenderingServer.GetVideoAdapterName()}");
        Tap(Key.M);
        verify(Panel == Page.Play && !Trip.Cleared, "M does not bypass passport control");
        verify(PrepareStairWalk(), "isolated post-arrivals visitor");
        await Size(1280,720);
        await Stage(P(651,149), Mathf.Pi/2);
        Shot("mini-pickup");
        Tap(Key.M);
        verify(GetTree().Paused && Panel == Page.Map && Selection == Target && Target == 0, "M opens active destination");
        await Draw(3);
        Shot("airport-open");
        bool held = Selection == 0 && Target == 0 && Panel == Page.Map && GetTree().Paused;
        GD.Print($"GUIDE OPEN after 3 frames selection={Selection} active={Target} pointer={GetViewport().GetMousePosition()}");
        Point(0);
        await Draw(11);
        Shot("airport-to-thamel");
        Point(4);
        await Draw(11);
        Shot("airport-to-boudha");
        Point(0);
        Tap(Key.Up);
        verify(Selection == Places.Length - 1 && Target == 0, "up wraps without confirming");
        Tap(Key.Down);
        verify(Selection == 0 && Target == 0, "down wraps to the first destination");
        Tap(Key.Down);
        verify(Selection == 1 && Target == 0, "preview keeps active destination");
        Tap(Key.Escape);
        verify(!GetTree().Paused && Panel == Page.Play && Target == 0, "Esc cancels preview");
        Collected = true;
        await Stage(P(-469,-272), 0);
        Shot("mini-thamel");
        Tap(Key.M);
        await Draw(3);
        Point(0);
        await Draw(11);
        Shot("thamel");
        var start = Player;
        for (int i = 0; i < 4; i++) Tap(Key.Down);
        verify(Selection == 4 && Target == 0, "preview Boudha without committing");
        var first = Engine.GetProcessFrames();
        for (int i = 1; i <= 12; i++)
        {
            await Draw();
            Shot($"accent-{i:00}");
        }
        verify(Engine.GetProcessFrames() - first == 12 && Player == start && Selection == 4 && Target == 0, "12 consecutive paused frames with stable player and target");
        Tap(Key.Enter);
        await Draw(3);
        verify(!GetTree().Paused && Panel == Page.Play && Target == 4 && Route.Last() == Places[4].Point, "Enter resumes with the actual Boudha route");
        Shot("mini-across-city");
        await Stage(Stupa + P(0, 76), .05f);
        Shot("mini-south-lane");
        await Stage(Stupa + P(0, 55), 0);
        Shot("mini-kora");
        Tap(Key.M);
        await Draw(3);
        Point(4);
        await Draw(11);
        Shot("boudha");
        Point(3);
        await Draw(11);
        Shot("boudha-to-durbar");
        if (Places.Length > 18)
        {
            Point(18);
            await Draw(11);
            Shot("shechen");
        }
        Tap(Key.M);
        verify(Panel == Page.Play && Target == 4, "M closes without changing destination");
        await Size(1100,720);
        await Stage(Ason + P(10,0), .7f);
        Shot("mini-asan");
        Tap(Key.M);
        await Draw(3);
        Point(3);
        verify(Selection == 3 && Target == 4 && Panel == Page.Map, "hover Durbar without committing");
        await Draw(11);
        Shot("old-city-narrow");
        Point(3, true);
        await Draw(3);
        verify(Panel == Page.Play && Target == 3 && Route.Last() == Places[3].Point, "picture click commits exact Durbar route");
        Shot("mini-to-durbar");
        await Size(960,540);
        await Stage(Indra, 1.46f);
        Shot("mini-indra");
        Tap(Key.M);
        await Draw(3);
        Point(3);
        await Draw(11);
        Shot("old-city-540");
        for (int i = 0; i < Places.Length; i++)
        {
            Point(i);
            verify(Selection == i && Target == 3 && Panel == Page.Map, $"preview at 960x540 {i+1} {Places[i].Name}");
        }
        Tap(Key.Escape);
        verify(Panel == Page.Play && Target == 3 && !GetTree().Paused, "all previews cancel cleanly");
        Tap(Key.M);
        await Draw(3);
        var nearest = Enumerable.Range(0, Places.Length).OrderBy(n =>
            Places[n].Point.DistanceSquaredTo(Player with { Y = 0 })).Take(3).ToArray();
        for (int row = 0; row < nearest.Length; row++)
        {
            Point(nearest[row], false, new(135, 454 + 54 * row));
            verify(Selection == nearest[row] && Target == 3 && Panel == Page.Map, $"nearby row {row + 1} previews {Places[Selection].Name}");
        }
        Point(nearest[0], false, new(135,454));
        await Draw(11);
        Shot("nearby-540");
        Point(nearest[0], true, new(150,634));
        await Draw(2);
        verify(Panel == Page.Play && Target == nearest[0] && Route.Last() == Places[nearest[0]].Point, "Set route button commits the nearby preview");
        verify(held, "Thamel stays selected three frames after opening the map");
        GD.Print("GUIDE COMPLETE");
    }
}
