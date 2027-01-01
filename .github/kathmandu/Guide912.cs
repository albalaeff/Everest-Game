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
        Vector3 KnownBuilding(int i) => i switch
        {
            0 or 1 or 2 => Shops[i].Door - Vector3.Back.Rotated(Vector3.Up, Shops[i].Yaw) * 4,
            3 => P(-631,41), 4 => Stupa, 5 => Park, 6 => P(677,150),
            9 => Civic.Dharahara, 10 => Civic.Singha, 11 => Civic.Lazimpat, 12 => Civic.Baluwatar,
            13 => P(-703,-154), 14 => P(453,-113), 15 => P(-55,412),
            18 => Shechen.Site.Point(0,-11), _ => Places[i].Point
        };
        void Shot(string name)
        {
            using var image = GetViewport().GetTexture().GetImage();
            save(name, image);
            if (Panel == Page.Map)
            {
                var nearby = Enumerable.Range(0, Places.Length).OrderBy(n =>
                    KnownBuilding(n).DistanceSquaredTo(Player with { Y = 0 })).Take(3).ToArray();
                verify(Valley.GuideSites.Nearby(Player).SequenceEqual(nearby),
                    $"nearest building order {name} {string.Join(",",nearby)}");
            }
            if (Panel == Page.Play)
            {
                for (int i=0;i<Places.Length;i++)
                {
                    var delta = KnownBuilding(i) - Player;
                    var at = new Vector2(135,564) + new Vector2(delta.X,delta.Z)*1.55f;
                    if (new Rect2(31,460,208,208).HasPoint(at))
                        GD.Print($"MINI CENTRE {name} site={i} at={at} world={KnownBuilding(i)}");
                }
            }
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
            _hud.QueueRedraw();
            await Draw(3);
            _hud.QueueRedraw();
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

        async Task InspectOldTown(int width, int height)
        {
            await Size(width,height);
            var scale = Math.Min(width / 1100f, height / 720f);
            var map = new CityGuide(width / scale);
            for (int i=0;i<Places.Length;i++)
            {
                var centre = KnownBuilding(i);
                verify(Valley.GuideSites.Centre(i).DistanceTo(centre) < .001f &&
                    map.Picture(i).GetCenter().DistanceTo(map.At(centre)) < .001f,
                    $"site {i} on building at {centre} ({width}x{height})");
                Point(i);
                verify(Selection == i && Target == 18 && Panel == Page.Map, $"picture {i} {width}x{height}");
            }
            for (int i=0;i<Places.Length;i++)
            {
                Point(i,false,map.Label(i).GetCenter());
                verify(Selection == i && Target == 18 && Panel == Page.Map, $"label {i} {width}x{height}");
            }
            Point(7,false,map.Label(7).GetCenter());
            await Draw(11);
            Shot($"asan-indra-{width}");
            Point(3,false,map.Label(3).GetCenter());
            await Draw(11);
            Shot($"asan-durbar-{width}");
            Point(18,false,map.Label(18).GetCenter());
            await Draw(11);
            Shot($"asan-shechen-{width}");
        }
        GetViewport().Disable3D=true;
        await Draw(2);
        verify(Engine.PhysicsTicksPerSecond == 60 && Engine.TimeScale == 1, "60 Hz simulation at 1x");
        GD.Print($"GUIDE RENDERER {RenderingServer.GetVideoAdapterName()}");
        Tap(Key.M);
        verify(Panel == Page.Play && !Trip.Cleared, "M does not bypass passport control");
        verify(PrepareStairWalk(), "isolated post-arrivals visitor");
        GetViewport().Disable3D=true;
        await Size(1280,720);
        GetViewport().Disable3D=false;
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
        var gate = Shechen.Site.Point(0, ShechenPlan.StreetGate);
        verify(Places.Length == 19 && Places[18].Point == gate, "street gate is the nineteenth destination");
        Tap(Key.Up);
        await Draw(11);
        verify(Selection == 18 && Target == 0, "keyboard wraps from Thamel to Shechen preview");
        Shot("thamel-to-shechen");
        Tap(Key.Down);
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
        Point(18);
        await Draw(11);
        verify(Selection == 18 && Target == 4, "Boudha to Shechen preview");
        Shot("boudha-to-shechen");
        Tap(Key.Enter);
        verify(Panel == Page.Play && Target == 18 && Route.Last() == gate && RouteAccent == 1,
            "Shechen confirmation immediately updates the route and accent");
        var corner = Shechen.Site.World(ShechenPlan.Approach[^4]);
        var along = corner.DirectionTo(gate);
        await Stage(corner, Mathf.Atan2(-along.X, -along.Z));
        verify(Route.First().DistanceTo(corner) < 1 && Route.Last() == gate, "last lane terminates at the gate");
        Shot("mini-final-lane");
        Tap(Key.M);
        await Draw(3);
        Point(18);
        await Draw(11);
        Shot("final-lane");
        Tap(Key.M);
        verify(Panel == Page.Play && Target == 18, "M closes without changing destination");
        await Stage(gate, Shechen.Site.Yaw);
        _pitch = .12f;
        await Draw(2);
        Shot("mini-garden-gate");
        Tap(Key.M);
        await Draw(3);
        Point(18);
        await Draw(11);
        Shot("at-garden-gate");
        Tap(Key.M);
        await Stage(Shechen.Site.Point(0,ShechenPlan.LowerFoot+2), Shechen.Site.Yaw);
        _pitch = .13f;
        await Draw(2);
        Shot("mini-garden-steps");
        var hall = Shechen.Site.Point(0,25);
        stand(hall, Shechen.Site.Yaw);
        _feet.Position = _feet.Position + Vector3.Up*Shechen.Site.Raised(hall);
        _nav = 0;
        await Draw(3);
        Shot("mini-hall");
        verify((Player with { Y = 0 }).DistanceTo(hall) < 1.5f, "close to the real Shechen hall");
        await Stage(Durbar + P(5,0), .8f);
        Shot("mini-palace");
        Tap(Key.M);
        await Draw(3);
        Point(3);
        await Draw(11);
        Shot("durbar");
        Tap(Key.M);
        await Stage(Ason + P(10,0), .7f);
        Shot("mini-asan");
        Tap(Key.M);
        await Draw(3);
        await InspectOldTown(1280,720);
        await InspectOldTown(1500,680);
        await InspectOldTown(960,540);
        await InspectOldTown(1100,720);
        Point(3);
        verify(Selection == 3 && Target == 18 && Panel == Page.Map, "hover Durbar without committing");
        await Draw(11);
        Shot("old-city-narrow");
        Point(3, true);
        await Draw(3);
        verify(Panel == Page.Play && Target == 3 && Route.Last() == Places[3].Point, "picture click commits exact Durbar route");
        Shot("mini-to-durbar");
        GetViewport().Disable3D = true;
        await Size(960,540);
        GetViewport().Disable3D = false;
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
            KnownBuilding(n).DistanceSquaredTo(Player with { Y = 0 })).Take(3).ToArray();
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
