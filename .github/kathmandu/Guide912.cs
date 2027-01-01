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
        Collected = true;
        await Stage(Stupa + P(0,55), 0);
        Tap(Key.F4);
        verify(!Everest.Interface.HudVisibility.Shown, "F4 hides the gameplay overlay");
        Tap(Key.M);
        await Draw(3);
        verify(Selection == 0 && Panel == Page.Map && Target == 0, "M opens the guide over a hidden HUD");
        Tap(Key.Up);
        var gate = Shechen.Site.Point(0, ShechenPlan.StreetGate);
        using (var restored = new InputEventMouseMotion { Position = new CityGuide(1280).Picture(7).GetCenter() })
            _hud._Input(restored);
        await Draw(10);
        verify(Selection == 18 && Target == 0 && !CityGuide.AtShechen(18, Player), "cursor restored over Indra without losing Shechen");
        verify(Guide(Player, gate)[^1] == gate && Valley.GuideSites.Centre(18) == Shechen.Site.Point(0,-11),
            "independent gate and hall");
        Shot("boudha-to-shechen");
        await Size(1140,720);
        var narrow = new CityGuide(1140);
        for (int i = 0; i < Places.Length; ++i)
        {
            Point(i);
            verify(Selection == i && Target == 0, $"centre at 1140 {i}");
            Point(i,false,narrow.Label(i).GetCenter());
            verify(Selection == i && Target == 0, $"name at 1140 {i}");
        }
        await Draw(11);
        Shot("shechen-1140");
        await Size(1280,720);
        Point(18);
        Tap(Key.Enter);
        verify(Target == 18 && Panel == Page.Play && Route.Last() == gate && RouteAccent == 1, "Shechen route retained with overlay hidden");
        Tap(Key.F4);
        verify(Everest.Interface.HudVisibility.Shown, "F4 restores the guide on foot");
        var corner = Shechen.Site.World(ShechenPlan.Approach[^4]);
        var along = corner.DirectionTo(gate);
        await Stage(corner, Mathf.Atan2(-along.X, -along.Z));
        verify(Route.First().DistanceTo(corner) < 1 && Route.Last() == gate && !CityGuide.AtShechen(Target, Player), "continue directing on the lane outside the gate");
        Shot("mini-final-lane");
        await Stage(gate, Shechen.Site.Yaw);
        verify(CityGuide.AtShechen(Target, Player) && Route.Last() == gate && !CityGuide.AtShechen(4,Player), "only Shechen shows arrived at the gate");
        _pitch = .12f;
        await Draw(2);
        Shot("mini-garden-gate");
        Tap(Key.M);
        await Draw(3);
        verify(Selection == 18 && Target == 18 && CityGuide.AtShechen(Selection, Player), "the arrived state survives reopening");
        Shot("at-garden-gate");
        Point(4);
        await Draw(10);
        verify(Selection == 4 && !CityGuide.AtShechen(Selection, Player), "other previews still draw the route out");
        Shot("back-to-boudha");
        Tap(Key.Escape);
        await Stage(Shechen.Site.Point(0,ShechenPlan.LowerFoot+2), Shechen.Site.Yaw);
        verify(CityGuide.AtShechen(Target, Player), "no return trace on garden steps");
        var court = Shechen.Site.Point(0,25);
        stand(court, Shechen.Site.Yaw);
        _feet.Position += Vector3.Up*Shechen.Site.Raised(court);
        _nav = 0;
        await Draw(3);
        verify(CityGuide.AtShechen(Target, Player) && Route.Last() == gate && !CityGuide.AtShechen(4, Player), "arrived in the court without changing the selected endpoint");
        Shot("mini-hall");
        await Stage(corner, Mathf.Atan2(-along.X, -along.Z));
        verify(Target == 18 && !CityGuide.AtShechen(Target, Player) && Route.Last() == gate, "guidance resumes when leaving the gate");
        Shot("return-lane");
        GD.Print("GUIDE COMPLETE");
    }
}
