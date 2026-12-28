using System;
using Godot;

namespace Everest.Kathmandu.Asan;

/// <summary>Where goods lie for one pair of hands, in the metres of the figure who stands or sits there:
/// feet at the origin, facing +z, its left at +x. The stalls are built round these points and the
/// gestures are staged to them, so a hand always meets what it reaches for.</summary>
internal static class Station
{
    /// <summary>Tops of a cart or counter, and of the low platform people squat at.</summary>
    internal const float High = .88f, Low = .22f, Stool = .3f;
    /// <summary>The lip along the seller's edge of a cart or counter, where hands rest.</summary>
    internal const float Edge = .935f, Lip = .38f;
    /// <summary>How far above its table the middle of a palm-sized fruit lies where hands reach for it.</summary>
    internal const float Rise = .15f;
    // The palm closes round a fruit this big. Others lie with their tops level with its top.
    internal const float Grip = .036f;

    internal static float Table(bool low) => low ? Low : High;

    /// <summary>The wicks of the nearest lamps on a rack at the stupa, for one who stands before it, the first of them on the
    /// right; and a taper's tip, from between the fingers that hold it.</summary>
    internal static Vector3 Wick(int i) => new((i - 1.5f) * .138f, .893f, .643f);
    internal static readonly Vector3 Taper = new Vector3(.149f, -.418f, .896f) * .235f;

    internal static Vector3 BuyerHeap(bool low) => low ? new(-.05f, Low, .74f) : new(-.1f, High, .62f);
    internal static Vector3 Buy(bool low, int i) => (low ? i == 0 ? new Vector3(-.13f, 0, .64f) : new(.05f, 0, .66f) : i == 0 ? new(-.2f, 0, .53f) : new(-.02f, 0, .55f))
        with { Y = Table(low) + Rise };

    internal static float SellerReach(bool low) => low ? .69f : .665f;
    internal static Vector3 SellerHeap(bool low) => new(0, Table(low), SellerReach(low));
    internal static Vector3 Sell(bool low, int i) => new(i == 0 ? -.08f : .085f, Table(low) + Rise, SellerReach(low) - (i == 0 ? .07f : .05f));
    /// <summary>A round basket of more, by the seller's left hand. The goods lie a hand below its rim.</summary>
    internal static Vector3 Basket(bool low) => new(.42f, Table(low), SellerReach(low) - .13f);
    internal const float BasketHigh = .17f, BasketFill = .1f;
    /// <summary>The nearer pan of the counter scale, by the right hand.</summary>
    internal static Vector3 Scale(bool low) => new(-.37f, Table(low), SellerReach(low) - .15f);
    internal const float Pan = .15f;
    internal static Vector3 Weighed(bool low, int i) => Scale(low) + new Vector3(i == 0 ? -.04f : .042f, Pan + Grip + .004f, i == 0 ? .012f : -.012f);
    /// <summary>The rim of the paper bag where it stands, .2 m tall.</summary>
    internal static Vector3 Paper(bool low) => new(.2f, Table(low) + .2f, SellerReach(low) - .225f);

    // Cooks' counters are carts, a little lower, and stand further off.
    internal const float Deck = .87f;
    internal static readonly Vector3 Steamer = new(.1f, Deck, .67f);
    internal const float Tier = .38f, Lid = .115f;
    internal static Vector3 Dumpling(int i) => Steamer + new Vector3(i == 0 ? -.12f : -.02f, Tier - .005f, i == 0 ? -.05f : -.13f);
    internal static readonly Vector3 Raw = new(-.33f, Deck, .55f);
    internal static readonly Vector3 KettleStove = new(-.32f, Deck, .64f);
    internal const float Hob = .17f, Bail = .29f;
    internal static readonly Vector3 TeaTray = new(.1f, Deck, .54f);
    internal static readonly Vector3 Pan2 = new(-.02f, Deck, .64f);
    internal const float Oil = .27f;
    /// <summary>A glass of tea on the customers' side of the counter, by its middle.</summary>
    internal static readonly Vector3 Glass = new(-.17f, Deck + .06f, .47f);

    internal static readonly Vector3[] Piles = [new(-.19f, High, .56f), new(.19f, High, .56f)];
    internal const float PileHigh = .13f;
    internal static readonly Vector3 Rail = new(0, 1.1f, .54f);
    internal static readonly Vector3 Lamps = new(-.1f, .772f, .5f);
    internal static readonly Vector3 Blooms = new(-.3f, Low, .68f);

    /// <summary>A market crate, and how high above its base two palms take it by its ends.</summary>
    internal static readonly Vector3 Crate = new(.54f, .29f, .36f);
    internal const float Grasp = .185f, Stacked = .28f;
    /// <summary>How far in front of the feet its middle is when it stands on a deck or on the ground, and when it is carried.</summary>
    internal const float Before = .505f;
    internal static readonly Vector3 Carried = new(0, .87f, .37f);
    /// <summary>The handcart's deck; its shafts where the hands take them, with the props down and on the move; and
    /// where he stands between them, ahead of the axle.</summary>
    internal const float Bed = .7f, Shaft = .69f, Drawn = .79f, Apart = .31f, Tow = 1.67f;
    /// <summary>How far behind his feet the hands hold on.</summary>
    internal const float Trail = .06f;
}
