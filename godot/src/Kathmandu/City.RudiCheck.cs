using System;
using System.Threading.Tasks;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // At arrivals we have space for the entire turn. A spinning root with
    // the paws on the spot must fail even if it ends up facing the right way.
    private async Task CheckRudiTurn(Func<int, Task> frames, Action<bool, string> verify)
    {
        var origin = _rudiAt;
        float yaw = _rudiYaw, travel = 0, peak = 0;
        for (int i = 0; i < 210 && _rudiSpin == 0; i++) await frames(1);
        for (int i = 0; i < 200 && _rudiSpin != 0; i++)
        {
            await frames(1);
            travel = Mathf.Max(travel, origin.DistanceTo(_rudiAt));
            peak = Mathf.Max(peak, _rudiSpeed);
        }
        GD.Print($"KTM RUDI turn travel={travel:F3} speed={peak:F2} angle={_rudiYaw - yaw:F2}");
        verify(_rudiSpin == 0 && travel > .46f && peak > .75f && origin.DistanceTo(_rudiAt) < .05f &&
            Mathf.Abs(Mathf.Abs(_rudiYaw - yaw) - Mathf.Tau) < .01f, "Rudi runs a full loop and brakes at the start");

        // Invite him up during the next bow, with his forelegs still extended.
        _rudiNextPlay = 0;
        for (int i = 0; i < 90 && _rudiBow < .9f; i++) await frames(1);
        verify(_rudiBow >= .9f, "Rudi stretches his front legs before turning");
    }

    // Skip only the long wait before the nap. Observe every physics tick of
    // the descent in cushion coordinates so suspension motion cancels out.
    private async Task CheckRudiNap(Func<int, Task> frames, Action<bool, string> verify)
    {
        Vector3 Local(Vector3 point) => _rudi.Root.ToLocal(point);
        var last = Local(_rudi.Head);
        float highestStep = 0;
        _ride.Step(18, true);
        for (int i = 0; i < 300; i++)
        {
            await frames(1);
            var head = Local(_rudi.Head);
            highestStep = Mathf.Max(highestStep, last.DistanceTo(head));
            last = head;
        }
        var wrists = Local((_rudi.Foot(0) + _rudi.Foot(1)) * .5f);
        var gap = last - wrists;
        GD.Print($"KTM RUDI sleep head={last} forepaws={wrists} largestStep={highestStep:F4}");
        verify(_ride.Asleep == 1 && highestStep < .026f &&
            gap.Y is > .025f and < .13f && (gap with { Y = 0 }).Length() < .09f,
            "Rudi settles smoothly with his head resting over his paws");
    }

    // Run from the headless door check at normal speed, and from the desktop
    // traveller review frame by frame with the suitcase still beside the player.
    private async Task CheckRudi(Func<int, Task> frames, Action<bool, string> verify, Action<string, Image>? save = null,
        int firstPersonFrames = 7)
    {
        int index = 0;
        async Task Sample(bool whole = false)
        {
            if (save == null) { await frames(1); return; }
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            save($"rudi-{index:D3}", image);
            // Keep the eyes at native resolution beside the measurements when
            // the full Windows sequence expires. Only the debug scene calls Sample.
            if (_rudiRear > 0)
            {
                var centre = _camera.UnprojectPosition(_rudi.Head) / GetViewport().GetVisibleRect().Size;
                centre *= new Vector2(image.GetWidth(), image.GetHeight());
                var bounds = new Rect2I(0, 0, image.GetWidth(), image.GetHeight());
                var area = whole ? bounds : bounds.Intersection(new Rect2I((int)centre.X - 64, (int)centre.Y - 64, 128, 128));
                if (area.HasArea())
                {
                    using var face = image.GetRegion(area);
                    var jpg = Convert.ToBase64String(face.SaveJpgToBuffer(.93f));
                    for (int i = 0; i < jpg.Length; i += 6000)
                        GD.Print($"RUDI FRAME {index} {i} {jpg.Substring(i, Math.Min(6000, jpg.Length - i))}");
                }
            }
            index++;
        }
        if (save == null) await CheckRudiTurn(frames, verify);
        var start = Player;
        var originalPitch = _pitch;
        using var reach = new InputEventKey { Keycode = Key.G, Pressed = true };
        _outsideView = true;
        Handle(reach);
        verify(GreetingRudi, "both hands offered at arrivals");
        if (save == null)
        {
            var from = _rudiAt;
            float heading = _rudiYaw;
            for (int i = 0; i < 20 && _rudiBow > 0; i++) await frames(1);
            verify(_rudiBow == 0 && _rudiSpin == 0 && _rudiAt.DistanceTo(from) < .001f &&
                Mathf.Abs(heading - _rudiYaw) < .001f, "Rudi withdraws his paws before turning to the player");
        }
        for (int i = 0; i < 360 && GreetingRudi && _rudiRear < 1; i++) await Sample();
        GD.Print($"KTM RUDI at={_rudiAt} player={Player} up={_rudiRear} hands={_rudiInvite} notice={Notice}");
        verify(_rudiRear == 1 && _cue.Left.Weight == 1 && _cue.Right.Weight == 1, "Rudi stands for both hands");
        var left = _rudi.Foot(2);
        var right = _rudi.Foot(3);
        float miss = 0, slide = 0, gaze = 0;
        for (int i = 0; i < 7 + firstPersonFrames; i++)
        {
            if (i == 6 && save != null)
            {
                var size = GetViewport().GetVisibleRect().Size;
                float bottom = 0;
                for (int j = 0; j < 4; j++)
                {
                    var paw = _rudi.Foot(j);
                    var point = _camera.UnprojectPosition(paw) / size;
                    if (_camera.IsPositionBehind(paw) || point.X is < 0 or > 1 || point.Y < 0) bottom = 1;
                    bottom = Mathf.Max(bottom, point.Y);
                }
                GD.Print($"KTM RUDI lowest paw y={bottom:F3}");
                verify(bottom < .88f, "Rudi's four paws fit above the controls in the greeting view");
            }
            if (i == 7) _outsideView = false;
            await Sample(whole: i is 6 or 14);
            if (!_outsideView) gaze = Mathf.Max(gaze, _rudi.GazeError(OwnEye().Origin));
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
        GD.Print($"KTM RUDI worst gaze error={Mathf.RadToDeg(gaze):F1} degrees");
        verify(gaze < Mathf.DegToRad(20), "both eyes look up towards the player during the greeting");
        Handle(reach);
        for (int i = 0; i < 90 && GreetingRudi; i++) await Sample();
        await frames(6);
        verify(!GreetingRudi && _rudiRear == 0 && _grasp == 1 && Player.DistanceTo(start) < .025f &&
            Mathf.Abs(_pitch - originalPitch) < .02f, "four paws down and suitcase back in hand");
    }
}
