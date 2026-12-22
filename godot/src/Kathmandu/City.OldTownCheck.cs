using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

public partial class City
{
    // Called only inside the architecture review with an isolated save folder.
    // Aim the stock on-foot controller at each corner and hold physical W.
    private async Task CheckOldTown()
    {
        Delivery = Drawings = 0;
        _valley.Parcel.Visible = true;
        Open(Page.Pause);
        Selection = 3;
        Select();
        _hud.Visible = true;
        _camera.MakeCurrent();
        int ticks = 0;
        float metres = 0;
        Vector3 Plan() => Player with { Y = 0 };
        async Task Tick() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        void Forward(bool down)
        {
            using var e = new InputEventKey { Keycode = Key.W, PhysicalKeycode = Key.W, Pressed = down };
            Input.ParseInputEvent(e);
            Input.FlushBufferedEvents();
        }
        void Look(Vector3 to)
        {
            var d = to - Plan();
            _yaw = Mathf.Atan2(-d.X,-d.Z);
        }
        async Task Walk(Vector3 to)
        {
            int budget = (int)(Plan().DistanceTo(to)*29)+75;
            Forward(true);
            while (Plan().DistanceTo(to) > .16f && --budget > 0)
            {
                Look(to);
                Vector3 before = Plan();
                await Tick();
                metres += before.DistanceTo(Plan());
                ticks++;
            }
            Forward(false);
            for (int i = 0; i < 10; ++i) await Tick();
            if (Plan().DistanceTo(to) > .32f || !_feet.IsOnFloor())
                throw new InvalidOperationException($"Old town blocked from {Player} to {to} floor={_feet.IsOnFloor()}");
            GD.Print($"KTM ARCH walked={Player} metres={metres:F1} ticks={ticks}");
        }
        async Task Frame(string name)
        {
            GetViewport().Disable3D = false;
            for (int i = 0; i < 3; i++)
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var frame = GetViewport().GetTexture().GetImage();
            if (frame.SavePng(Path.Combine(_probe, name+".png")) != Error.Ok) throw new IOException(name);
            GetViewport().Disable3D = true;
        }
        async Task Use(Vector3 point, int note = -1)
        {
            Look(point);
            for (int i = 0; i < 8; ++i) await Tick();
            GD.Print($"KTM ARCH interaction={Prompt} at={Player}");
            Handle(new InputEventKey { Keycode = Key.E, Pressed = true });
            if (note < 0) return;
            if (Panel != Page.Journal || Selection != note || !Recorded(note))
                throw new InvalidOperationException($"Missing study {note} at {Player}: {Prompt}");
            if (note == 3 || note == 4) await Frame("journal"+note);
            Open(Page.Play);
        }
        try
        {
            // Suppress intermediate 3D draws on the software renderer. Keep
            // collision, movement, camera, pedestrians and sound processing live.
            await Frame("start-walk");
            await Walk(Durbar + P(-21,1));
            await Walk(Durbar + P(-21,7));
            await Use(Notes[1].Point,1);
            await Walk(Durbar + P(-8,6));
            await Walk(Durbar + P(-8,17.8f));
            await Use(Notes[2].Point,2);
            await Walk(Durbar + P(-8,1));
            await Walk(Durbar + P(22,1));
            await Walk(Durbar + P(22,7));
            await Use(Notes[3].Point,3);
            await Walk(Durbar + P(22,17));
            await Walk(Durbar + P(22,1));
            await Walk(Durbar);
            await Walk(Durbar + P(0,-17));
            await Walk(Durbar + P(4,-17));
            await Use(Notes[0].Point,0);
            await Walk(Durbar + P(17,-17));
            await Walk(Durbar + P(0,-17));
            await Walk(Valley.Dispatch + P(0,1.8f));
            await Use(Valley.Dispatch);
            if (Delivery != 1 || _valley.Parcel.Visible) throw new InvalidOperationException("No parcel");
            await Walk(Durbar + P(0,-32));
            await Walk(Makhan);
            await Walk(Indra);
            await Walk(Valley.Market(42,0));
            await Frame("walking-cloth");
            await Walk(Valley.Market(28.7f,0));
            await Walk(Valley.Market(28.7f,-3.95f));
            await Use(Valley.Market(28.7f,-6));
            if (Delivery != 2) throw new InvalidOperationException("Parcel not delivered");
            await Walk(Valley.Market(21.34f,1));
            await Walk(Valley.Market(21.34f,13.4f));
            await Walk(Valley.Market(22.36f,16.9f));
            await Walk(Valley.Market(25,17.8f));
            await Walk(Valley.Market(30.2f,18));
            await Use(StreetLife.CourtResident,4);
            await Walk(Valley.Market(25,17.8f));
            await Walk(Valley.Market(22.36f,16.9f));
            await Walk(Valley.Market(21.34f,13.4f));
            await Walk(Valley.Market(21.34f,0));
            await Walk(Valley.Market(7,0));
            await Frame("walk-asan");
            if (Drawings != 31 || File.ReadAllText(Notebook) != "95") throw new InvalidOperationException("Journal save");
            GD.Print($"KTM ARCH old-town complete metres={metres:F1} ticks={ticks} notes=5 parcel=delivered");
        }
        finally
        {
            Forward(false);
            GetViewport().Disable3D = false;
            _hud.Visible = false;
        }
    }

    private async Task ClaySquare(Func<string,Vector3,float,float,float,Task> shot)
    {
        var clay = new StandardMaterial3D { AlbedoColor = new("a69177"), Roughness = 1 };
        // The lens moves from the market to the square. Crowd and weather
        // batches can be freed during the cut. Only recolour permanent buildings.
        var surfaces = FindChildren("*","MultiMeshInstance3D",true,false).OfType<MultiMeshInstance3D>()
            .Where(m => m.MaterialOverride is ShaderMaterial s &&
                s.Shader?.ResourcePath is "res://shaders/kathmandu.gdshader" or "res://shaders/durbar_shrine.gdshader")
            .Select(m => (Part:m, Saved:m.MaterialOverride)).ToArray();
        try
        {
            foreach (var s in surfaces) s.Part.MaterialOverride = clay;
            await shot("massing",Durbar + P(-4,53),-.065f,-.64f,37);
        }
        finally
        {
            foreach (var s in surfaces)
                if (GodotObject.IsInstanceValid(s.Part)) s.Part.MaterialOverride = s.Saved;
        }
    }
}
