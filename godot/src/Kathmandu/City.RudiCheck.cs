using System;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // Run from the headless door check at normal speed, and from the desktop
    // traveller review frame by frame with the suitcase still beside the player.
    private async Task CheckRudi(Func<int, Task> frames, Action<bool, string> verify, Action<string, Image>? save = null)
    {
        int index = 0;
        async Task Sample()
        {
            if (save == null) { await frames(1); return; }
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            save($"rudi-{index++:D3}", image);
        }
        var start = Player;
        var originalPitch = _pitch;
        using var reach = new InputEventKey { Keycode = Key.G, Pressed = true };
        _outsideView = true;
        Handle(reach);
        verify(GreetingRudi, "both hands offered at arrivals");
        for (int i = 0; i < 360 && GreetingRudi && _rudiRear < 1; i++) await Sample();
        GD.Print($"KTM RUDI at={_rudiAt} player={Player} up={_rudiRear} hands={_rudiInvite} notice={Notice}");
        verify(_rudiRear == 1 && _cue.Left.Weight == 1 && _cue.Right.Weight == 1, "Rudi stands for both hands");
        var left = _rudi.Foot(2);
        var right = _rudi.Foot(3);
        float miss = 0, slide = 0;
        for (int i = 0; i < 14; i++)
        {
            if (i == 7) _outsideView = false;
            await Sample();
            var forward = Vector3.Forward.Rotated(Vector3.Up, _towYaw);
            for (int j = 0; j < 2; j++)
            {
                var paw = _rudi.Foot(j);
                var knee = _traveller.TrouserFront(j == 0 ? 1 : -1);
                miss = Mathf.Max(miss, (paw - forward * .022f).DistanceTo(knee));
                slide = Mathf.Max(slide, _rudi.Foot(j + 2).DistanceTo(j == 0 ? left : right));
            }
        }
        GD.Print($"KTM RUDI knee={miss * 1000:F2}mm hind={slide * 1000:F2}mm hand={_traveller.GripError * 1000:F2}mm");
        verify(miss < .012f && slide < .003f && left.DistanceTo(right) > .08f &&
            Mathf.Abs(left.Y - SurfaceY(left) - .022f) < .004f, "both forepaws on trousers and hind feet planted");
        Handle(reach);
        for (int i = 0; i < 90 && GreetingRudi; i++) await Sample();
        await frames(6);
        verify(!GreetingRudi && _rudiRear == 0 && _grasp == 1 && Player.DistanceTo(start) < .025f &&
            Mathf.Abs(_pitch - originalPitch) < .02f, "four paws down and suitcase back in hand");
    }
}
