using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static Everest.Kathmandu.Streets;
using Everest.Content;
using Everest.Core;
using Everest.Physics;
using Everest.Core.Devices;
using Everest.Devices;
using Everest.Simulation;
namespace Everest.Kathmandu;
public partial class City
{
    private async void CheckSigns()
    {
        async Task Wait(int n)
        {
            for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        void Stand(Vector3 point, float yaw, float pitch)
        {
            _feet.Velocity = Vector3.Zero;
            _feet.Position = point;
            _feet.ResetPhysicsInterpolation();
            _yaw = yaw;
            _pitch = pitch;
        }
        try
        {
            _outsideView = false;

            _hud.Visible = false;
            await Wait(10);
            Stand(P(677.55f,150.5f) + Vector3.Up*(_valley.Grade.Height(P(677.55f,150.5f))+.08f),1.06f,-.045f);
            await Wait(10);
            Interact();
            if (Panel != Page.Passport) throw new InvalidOperationException("Passport");
            Select();
            await Wait(8);
            if (!Trip.Cleared) throw new InvalidOperationException("Clearance");
            Trip.Stow();
            Toast = 0;
            var view = new Camera3D { Far = _camera.Far, Near = .04f };
            AddChild(view);
            async Task Photo(string name, Vector3 eyePoint, Vector3 target, float lens)
            {
                view.Fov = lens;
                view.LookAtFromPosition(eyePoint, target, Vector3.Up);
                view.MakeCurrent();
                await Wait(7);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var frame = GetViewport().GetTexture().GetImage();
                if (frame.SavePng(Path.Combine(_probe, name + ".png")) != Error.Ok) throw new IOException(name);
                GD.Print($"SIGN VIEW {name} eye={eyePoint} fov={lens} target={target} camera={view.Current}");
            }
            async Task Inspect(MeshInstance3D face, string name, float distance, float lens, float h = 1.62f)
            {
                var basis = face.GlobalBasis.Orthonormalized();
                var at = face.GlobalPosition;
                var eyePoint = at + basis.Z * distance;
                if (h > 0) eyePoint.Y = _valley.Grade.Height(eyePoint) + h;
                Stand(eyePoint with { Y = _valley.Grade.Height(eyePoint) + .08f }, basis.GetEuler().Y, 0);
                await Wait(10);
                if (!face.IsVisibleInTree()) throw new InvalidOperationException("Invisible "+name);
                await Photo(name,eyePoint,at,lens);
            }
            await Inspect(GetNode<MeshInstance3D>("Terminal_en"),"terminal",25,49);
            await Inspect(GetNode<MeshInstance3D>("ToCity"),"to-city",14,49);
            await Inspect(GetNode<MeshInstance3D>("ToAirport"),"inbound",17,43);
            var posts = FindChildren("ShechenSign*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToArray();
            if (posts.Length < 2) throw new InvalidOperationException("Missing monastery");
            foreach (var board in posts)
            {
                bool wall = board.Name.ToString().EndsWith("4");
                await Inspect(board,board.Name, wall ? 2.95f : 3.8f,wall ? 49 : 45);
            }
            foreach (var room in _valley.Stores)
            {
                string trade = room.Get("_trade").AsString();
                int layout = room.Get("_layout").AsInt32();
                string visit = trade+layout;
                if (visit is not ("pharmacy1" or "butcher0" or "butcher1" or "butcher2" or "produce0" or "trek0" or "oxygen1" or "cafe0" or "mobile0" or "tea1" or "textile2" or "mithai0" or "books2" or "books0" or "books1")) continue;
                Stand(room.ToGlobal(new Vector3(0,.06f,-1.62f)),room.GlobalRotation.Y,0);
                await Wait(12);
                var printed = room.FindChildren("Print*", "MeshInstance3D",true,false).Cast<MeshInstance3D>().ToArray();
                GD.Print($"INK {visit} {room.Name} {room.GlobalPosition} {string.Join(',',printed.Select(s=>s.Name.ToString()))}");
                var face = printed.FirstOrDefault(s => s.Name.ToString() == (trade switch {
                    "pharmacy"=>"Print5", "butcher"=>"Print"+(6+layout), "produce"=>"Print9",
                    "trek"=>"Print12", "textile"=>"Print21", "mobile"=>"Print23","cafe"=>"Print26","mithai"=>"Print19",_=>"Print19"
                }));
                if (face != null)
                {
                    var at = face.GlobalPosition;
                    var z = face.GlobalBasis.Z.Normalized();
                    var x = face.GlobalBasis.X.Normalized();
                    if (!face.IsVisibleInTree()) throw new InvalidOperationException("Invisible "+visit);
                    var eyePoint = (at+2.1f*z+.18f*x) with {Y=room.GlobalPosition.Y+1.62f};
                    await Photo(visit,eyePoint,at,53);
                    if (trade is "pharmacy" or "textile" || visit == "butcher1" || visit == "produce0")
                    {
                        view.Fov = 48;
                        for (int step = 0; step < 9; step++)
                        {
                            float t = step / 8f;
                            var centre = at+z*(trade=="produce"?1.82f:1.23f)+Vector3.Up*(room.GlobalPosition.Y+1.69f-at.Y);
                            var eye = centre + x*(t*1.12f-.56f);
                            view.LookAtFromPosition(eye,at,Vector3.Up);
                            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                            using var move = GetViewport().GetTexture().GetImage();
                            if (!view.Current || !face.IsVisibleInTree() || move.SavePng(Path.Combine(_probe,$"{visit}-walk-{step:00}.png")) != Error.Ok)
                                throw new InvalidOperationException("Lost print "+visit);
                        }
                    }
                    if (trade is "pharmacy" or "butcher" or "produce" or "trek")
                        await Photo(visit+"-near",at+z*(trade is "produce" or "trek" ? 1.85f : 1.21f)-x*.18f+Vector3.Down*.08f,at,35);
                }
                else
                {
                    if (trade is "pharmacy" or "butcher" or "produce") throw new InvalidOperationException("Missing print "+visit);
                    float side = room.Call("_work_side",1).AsBool()?1:-1;
                    await Photo(visit,room.ToGlobal(new(0,1.62f,-3.37f)),room.ToGlobal(new(side*2.5f,1.67f,-3.37f)),61);
                }
                if (visit is "trek0" or "pharmacy1" or "textile2")
                {
                    float side = room.Call("_work_side",1).AsBool()?-1:1;
                    await Photo(visit+"-stock",room.ToGlobal(new(0,1.62f,-3.37f)),room.ToGlobal(new(side*2.5f,1.9f,-3.37f)),58);
                }
            }
            var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
            var rules = mountain.Rules();
            var scenario = mountain.Scenario(1, training: false);
            Expedition.Start(scenario, rules.All);
            var read = new DeviceReadings(mountain, rules, Section.Player, scenario.Seed);
            var language = TextFile.Parse(ContentFiles.Text("devices.json"));
            foreach (var lang in new[] { Language.Russian, Language.English })
            {
                foreach (DeviceModel model in new DeviceModel[] { new RadioModel(), new MeterModel(), new MessengerModel(), new WatchModel() })
                {
                    var root = new Node3D();
                    AddChild(root);
                    DeviceFace face = model.Kind switch
                    {
                        HandDevice.Radio => new RadioFace(model, root, 8, _=>{}),
                        HandDevice.Gps => new WatchFace(model, root, 8),
                        HandDevice.Wind => new MeterFace(model, root, 8),
                        _ => new TrackerFace(model, root, 8, _=>{}),
                    };
                    var frame = new DeviceFrame(read,language.In(lang),.1,true);
                    face.TakenOut(frame);
                    face.Step(frame);
                    await Wait(7);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var screen = root.GetNode<SubViewport>("Screen").GetTexture().GetImage();
                    if (screen.SavePng(Path.Combine(_probe,$"{model.Kind}-{lang}.png"))!=Error.Ok) throw new IOException("Screen");
                    root.QueueFree();
                }
            }
            GD.Print("SIGN CHECK COMPLETE");
            GetTree().Quit();
        }
        catch(Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }
}
