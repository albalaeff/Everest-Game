using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static Everest.Kathmandu.Streets;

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
            _feet.Position = point with { Y = _valley.Grade.Height(point) + .08f };
            _feet.ResetPhysicsInterpolation();
            _yaw = yaw;
            _pitch = pitch;
        }
        async Task Shot(string name, Vector3 point, float yaw, float pitch)
        {
            Stand(point, yaw, pitch);
            await Wait(9);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var frame = GetViewport().GetTexture().GetImage();
            if (frame.SavePng(Path.Combine(_probe, name + ".png")) != Error.Ok) throw new IOException(name);
            GD.Print($"SIGN VIEW {name} eye={_camera.Position} player={Player}");
        }
        try
        {
            _outsideView = false;
            const float west = Mathf.Pi / 2;
            await Wait(10);
            await Shot("immigration", P(683,151),west,.21f);
            await Shot("lane",P(679.6f,150.25f),west,.37f);
            Stand(P(677.55f,150.5f),1.06f,-.045f);
            await Wait(10);
            Interact();
            if (Panel != Page.Passport) throw new InvalidOperationException("Passport");
            Select();
            await Wait(8);
            if (!Trip.Cleared) throw new InvalidOperationException("Clearance");
            Trip.Stow();
            Toast = 0;
            await Shot("exit",P(670.4f,150),west,.39f);
            await Shot("terminal",P(635,150),-west,.21f);
            await Shot("curb",P(643,147),-west-.22f,.37f);
            await Shot("arrivals",P(660,150),-west,.36f);
            await Shot("approach",P(621,148),west+.05f,.115f);
            await Shot("gantry",P(596,148),west+.15f,.29f);
            await Shot("inbound",P(568,152),-west+.13f,.265f);
            await Shot("parcel",Valley.Dispatch + P(0,1.7f),0,.12f);
            await Shot("reverse",Valley.Dispatch - P(0,2.15f),Mathf.Pi,.12f);
            foreach (int side in new[] {-1,1})
                await Shot(side == 1 ? "ne" : "en",_valley.Boudhanath.Centre+P(side*2.428f,-49.1f),Mathf.Pi,-.18f);
            foreach (int side in new[] {-1,1})
                await Shot(side == 1 ? "near-ne" : "near-en",_valley.Boudhanath.Centre+P(side*2.428f,-48.83f),Mathf.Pi,-.22f);
            foreach (string language in new[] { "ne", "en" })
            {
                var terminal = GetNode<MeshInstance3D>("Terminal_" + language);
                var bounds = terminal.Transform * terminal.GetAabb();
                GD.Print($"FASCIA {language} {bounds} basis {terminal.Basis.Z}");
                if (bounds.Size.Z <= 9 || bounds.Size.Y <= .58f || Math.Abs(bounds.End.X-656.70f) >= .002f)
                    throw new InvalidOperationException("Terminal lettering bounds");
            }
            var shop = Shops[0];
            var basis = new Basis(Vector3.Up, shop.Yaw);
            await Shot("fitting",shop.Door + basis * new Vector3(.99f,0,-3.37f),shop.Yaw-west,.04f);
            foreach (var label in FindChildren("*","Label3D",true,false).OfType<Label3D>().Where(l=>l.Visible && l.Text.Length > 0).Take(50))
                GD.Print($"SIGN LABEL {label.Text} {label.Font?.GetFontName()} {label.GetAabb()}");
            GD.Print("SIGN CHECK COMPLETE");
            GetTree().Quit();
        }
        catch(Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }
}
