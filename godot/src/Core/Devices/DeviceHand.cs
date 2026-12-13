using System.Collections.Generic;
using Everest.Core.Climbers;

namespace Everest.Core.Devices;

/// <summary>
/// The climber's right hand in its liner glove, the mitt off and hanging on its leash, holding a
/// device up to read it (#486, today's <c>GloveHand</c>, #326, #342): the scanned hand
/// (<see cref="HandScan"/>), its palm on the device's back, its fingers closed round its left side
/// as a hand closes on a thing, each bone stopping where it touches the case (<see cref="HandGrip"/>);
/// the thumb up its right side, at rest or on each cap it presses; the wrist bent towards the elbow,
/// the down suit's sleeve from it. All in the device's own frame (its <see cref="Grip"/>), so it goes
/// where the device goes. Each of the thumb's poses is skinned once here; the picture blends from
/// one to the next as the thumb moves.
/// </summary>
public sealed class DeviceHand
{
    public DeviceHand(HandScan scan, DeviceModel model)
    {
        var grip = model.Grip ?? throw new System.ArgumentException($"{model.Kind} is worn, not held", nameof(model));
        var rig = new HandRig(scan.Geometry, scan.Bones);
        var hold = new HandGrip(rig, grip);
        Place = hold.Place;
        // The thumb at rest beside the screen, then on each cap it presses, each found from there.
        var rest = hold.ThumbPose(grip.ThumbRest);
        Thumb(rig, rest);
        Rest = Skinned(rig, scan);
        var pressing = new Dictionary<string, Geometry>();
        foreach (var name in model.Thumbed)
        {
            if (model.Touch(name, DeviceModel.CapFace) is not { } face)
            {
                continue;
            }
            Thumb(rig, hold.ThumbPose(face));
            pressing[name] = Skinned(rig, scan);
            Thumb(rig, rest);
        }
        Pressing = pressing;
        Sleeve = GloveHand.Sleeve(rig).Apply(Place * rig.Matrices[rig.Bone("arm")]);
    }

    /// <summary>Where the hand's frame is in the device's: the glove's skin is in the hand's.</summary>
    public Affine Place { get; }

    /// <summary>The glove, its thumb at rest beside the screen.</summary>
    public Geometry Rest { get; }

    /// <summary>The glove, its thumb's pad on each cap it presses, by the cap's name.</summary>
    public IReadOnlyDictionary<string, Geometry> Pressing { get; }

    /// <summary>The suit's cuff and sleeve on the wrist, in the device's frame.</summary>
    public Geometry Sleeve { get; }

    /// <summary>
    /// The left forearm the watch is worn on (#486, today's <c>GloveHand.wrist</c>), raised across in
    /// front to read it, in the watch's frame: the forearm along its x, from the elbow off the
    /// picture's left to the hand on its right, past its 3 o'clock; the base layer's sleeve under the
    /// watch and the suit's cuff pushed back up the arm; and, given the scan, the hand in its liner
    /// glove, the scanned hand mirrored, its back up, loosely closed, its thumb towards the body.
    /// <paramref name="depth"/> is the watch's, in metres.
    /// </summary>
    public static Forearm Wrist(HandScan? scan, double depth)
    {
        var arm = -depth / 2 - 0.021;
        var sleeve = new Solid()
            // The wrist and the forearm in the base layer's sleeve, wider and deeper towards the elbow.
            .Tube(0x5d6774, new Placing(new V3(-0.04, 0, arm), new V3(0.056, 0.11, 0.042), new V3(0, 0, System.Math.PI / 2)), 1.2, 16)
            // The suit's cuff, pushed back up the arm, and its sleeve on to the elbow.
            .Tube(0x16171b, new Placing(new V3(-0.108, 0, arm - 0.002), new V3(0.078, 0.022, 0.066), new V3(0, 0, System.Math.PI / 2)), 1, 16)
            .Limb(ClimberBody.Player.Suit, 0.34, 0.044, 0.056, 3, new Placing(new V3(-0.118, 0, arm - 0.002), null, new V3(0, 0, -System.Math.PI / 2)))
            .Build();
        if (scan is null)
        {
            return new Forearm(sleeve, null, Affine.Identity);
        }
        // The right hand curled, then mirrored across its own x into a left one, as the player's own
        // open hands are made (OwnHands).
        var rig = new HandRig(scan.Geometry, scan.Bones);
        var middle = rig.Splay("middle");
        foreach (var finger in HandRig.Fingers)
        {
            var spread = -(rig.Splay(finger) - middle) * 0.5;
            rig.Bend($"{finger}1", 0.55 - rig.RestBend($"{finger}1"), spread);
            rig.Bend($"{finger}2", 0.85 - rig.RestBend($"{finger}2"));
            rig.Bend($"{finger}3", 0.45 - rig.RestBend($"{finger}3"));
        }
        rig.Bend("thumb2", 0.25);
        rig.Bend("thumb3", 0.2);
        rig.Update();
        var curled = scan.Geometry.Clone();
        rig.Skin(curled);
        var geometry = GloveHand.Mirrored(curled);
        // The hand's frame in the watch's: its fingers (y) along x, its palm's face (z) down into the
        // watch (−z), so its thumb, towards −x of a left hand, goes towards −y.
        var place = Affine.Basis(new V3(0, 1, 0), new V3(1, 0, 0), new V3(0, 0, -1)) with { Origin = new V3(0.036, 0, arm) };
        return new Forearm(sleeve, geometry, place);
    }

    private static void Thumb(HandRig rig, Quat[] pose)
    {
        for (var joint = 0; joint < HandGrip.Thumb.Length; joint++)
        {
            rig.Turns[rig.Bone(HandGrip.Thumb[joint])] = pose[joint];
        }
        rig.Update();
    }

    private static Geometry Skinned(HandRig rig, HandScan scan)
    {
        var glove = scan.Geometry.Clone();
        rig.Skin(glove);
        return glove;
    }
}

/// <summary>The forearm a watch is worn on: its sleeves in the solids' colours, and the left glove,
/// if there is a scan to make it from, with where its frame is in the watch's.</summary>
public sealed record Forearm(Geometry Sleeve, Geometry? Glove, Affine GlovePlace);
