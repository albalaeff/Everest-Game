using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using static Everest.Kathmandu.Streets;
using Info = Godot.RenderingServer.RenderingInfo;

namespace Everest.Kathmandu;

public partial class City
{
    // Triggered only from CheckCity's isolated debug path. Keep fixed game-metre
    // viewpoints independent of the building generator so the same route can
    // be used on either side of an architecture change.
    private async Task CheckArchitecture()
    {
        var day = _valley.Day;
        day.SkipHours(4); // 11:30, clear after the first morning shower.
        _hud.Visible = false;
        var lens = new Camera3D { Near = _camera.Near, Far = _camera.Far, Fov = _camera.Fov };
        AddChild(lens);
        lens.MakeCurrent();
        GD.Print($"KTM ARCH adapter={RenderingServer.GetVideoAdapterName()} scale={GetViewport().Scaling3DScale}");

        async Task Draw() => await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

        async Task Shot(string name, Vector3 p, float yaw, float pitch, float height = 1.65f)
        {
            // Keep the player nearby for the normal shop, street and weather updates.
            // A fixed lens avoids foot bob and preserves the exact night/outage match.
            _feet.Velocity = Vector3.Zero;
            var ground = p + Vector3.Up * _valley.Grade.Height(p);
            _feet.Position = ground + Vector3.Up * .08f;
            _feet.ResetPhysicsInterpolation();
            lens.Position = ground + Vector3.Up * height;
            lens.Rotation = new(pitch, yaw, 0);
            lens.ResetPhysicsInterpolation();
            await Draw();
            await Draw();
            // Report real elapsed draw intervals separately from the fixed simulation
            // step. Exclude image readback, PNG encoding and the first cut frames.
            ulong start = Time.GetTicksUsec();
            await Draw();
            ulong middle = Time.GetTicksUsec();
            await Draw();
            ulong end = Time.GetTicksUsec();
            long calls = (long)RenderingServer.GetRenderingInfo(Info.TotalDrawCallsInFrame);
            long primitives = (long)RenderingServer.GetRenderingInfo(Info.TotalPrimitivesInFrame);
            using var image = GetViewport().GetTexture().GetImage();
            var error = image.SavePng(Path.Combine(_probe, name + ".png"));
            if (error != Error.Ok) throw new IOException($"Could not save {name}: {error}");
            GD.Print($"KTM ARCH view={name} eye={lens.Position} minute={day.Minute} outage={day.Outage} " +
                $"draws={calls} primitives={primitives} wall_ms={(middle - start) / 1000d:F2},{(end - middle) / 1000d:F2}");
        }

        static float Towards(Vector3 from, Vector3 to) => Mathf.Atan2(from.X - to.X, from.Z - to.Z);
        Task StreetView(string name, Vector3 from, Vector3 to, float metres, float turn) =>
            Shot(name, from + from.DirectionTo(to) * metres, Towards(from, to) + turn, .24f);
        Task ThamelView(string name) => StreetView(name, Thamel, North, 26, .12f);

        await ThamelView("thamel");
        await Shot("basantapur", Durbar + P(0, 14), .14f, .22f);
        await StreetView("asan", Ason, Ratna, 12, -.28f);
        await StreetView("indra", Ason, Durbar, 43, .36f);
        await Shot("boudha", Stupa + P(0, 40), 0, .35f);
        await Shot("boudha-outward", Stupa + P(0, -30), .21f, .22f);
        await Shot("swayambhu", P(-666, -154), Mathf.Pi / 2, .35f);
        await Shot("pashupati", P(493, -113), Mathf.Pi / 2, .18f);
        await Shot("patan", P(-40, 390), Towards(P(-40, 390), P(-55, 412)), .28f);
        await StreetView("bhaktapur", Koteshwor, Baneshwor, 26, -.37f);
        // The villas face their streets. Look back at them from the public side.
        await Shot("lazimpat", P(-292, -316), Towards(P(-292, -316), P(-265, -315)), .19f);
        await Shot("baluwatar", P(-35, -338), Towards(P(-35, -338), P(-49, -318)), .19f);
        await StreetView("baneshwor", Baneshwor, Maitighar, 32, .36f);
        await StreetView("new-road", NewRoad, Durbar, 53, -.33f);
        await StreetView("residential", Maitidevi, Dillibazar, 25, .31f);
        await Shot("singha", P(-90, 80), Towards(P(-90, 80), P(-45, 112)), .15f);
        await Shot("dharahara", P(-332, 147), Towards(P(-332, 147), P(-370, 130)), .5f);
        await Shot("aerial", P(-432, 192), .05f, -.51f, 93);

        day.Advance((float)((19.1 - day.LocalHour) * 300));
        await ThamelView("thamel-night");
        if (day.Outage || day.Daylight > 0) throw new InvalidOperationException("Expected a powered night");
        day.Advance(14 * 5); // 19:20, inside the day-zero outage.
        await ThamelView("thamel-outage");
        if (!day.Outage) throw new InvalidOperationException("Expected the scheduled outage");
        _camera.MakeCurrent();
        lens.QueueFree();
        _hud.Visible = true;
        GD.Print("KTM ARCH COMPLETE");
        GetTree().Quit();
    }
}
