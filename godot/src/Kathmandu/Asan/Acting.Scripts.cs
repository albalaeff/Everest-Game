using System;
using System.Linq;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Acting
{
    // Of a bow, this share comes from the hips; and how far they go back for each radian of it.
    private const float Hinge = .55f, Back = .2f;
    private static readonly Vector3 Over = V(.12f, -.3f, 1);

    // Arms hang by the sides, the left one ready for a bag's straps.
    private (Vector3 P, Quaternion Turn) Hang(int side)
    {
        var (upper, lower, end) = _r.Arms[side];
        Vector3 shoulder = _r.Stand[upper].Origin, elbow = _r.Stand[lower].Origin;
        int s = side == 0 ? 1 : -1;
        // As far down as this figure's own arm goes: any lower and the back would have to stoop for it.
        float arm = (shoulder.DistanceTo(elbow) + elbow.DistanceTo(_r.Stand[end].Origin)) * .935f;
        var grip = Script.Grip(V(0, -1, .12f), In(side));
        return (shoulder + V(s * .065f, -arm, .04f) + grip * Within, grip.GetRotationQuaternion());
    }

    private void Hang(Script a, int side, float at) => a.Hands[side].Add(new(at, Hang(side).P, Hang(side).Turn, side == 0 ? .95f : .35f, 0));

    // Hands of somebody seated lie on their knees.
    private Vector3 Knee(int side)
    {
        Array.Copy(_r.Stand, _g, _g.Length);
        Seat();
        return _g[_r.Legs[side].Lower].Origin + V(0, .055f, -.03f);
    }

    private void Rest(Script a, int side, float at, bool low)
    {
        int s = side == 0 ? 1 : -1;
        if (low) a.Hand(side, at, Knee(side), V(-s * .25f, -.45f, 1), Down, .3f);
        else a.Hand(side, at, V(s * .24f, Station.Edge - .006f, Station.Lip - .02f), V(-s * .15f, -.12f, 1), Down, .45f);
    }

    private void Seat(float lean = 0) => Sit(Station.Stool, .26f, .17f, .62f, lean * Hinge);

    /// <summary>The ladle's grip as it goes round the pan.</summary>
    internal static Vector3 Stir(float a) => Station.Pan2 + V(.06f * Sin(a), Station.Oil + .125f, .06f * Cos(a) - .27f);
    /// <summary>Where the garland's thread is held.</summary>
    internal static readonly Vector3 String = V(.05f, .68f, .4f);

    // A bowl held bottom up and out, and the rag's round on it.
    private static readonly Vector3 Out = V(-.5f, .62f, .35f).Normalized();
    internal static readonly Transform3D Bowl = new(new Basis(new Quaternion(Down, Out)), V(.05f, .62f, .38f));
    internal static Vector3 Rub(float a)
    {
        var x = Out.Cross(Up).Normalized();
        return Bowl.Origin + Out * .047f + (x * Cos(a) + Out.Cross(x) * Sin(a)) * .028f;
    }

    private Script? Plan(Clip clip)
    {
        bool low = clip is Clip.ChooseLow or Clip.LookLow or Clip.TendLow or Clip.WeighLow;
        switch (clip)
        {
            case Clip.Stand:
                {
                    var a = new Script(9);
                    foreach (int s in new[] { 0, 1 }) Hang(a, s, 0);
                    return a.Look(-1, V(.1f, 1.4f, 3)).Look(1.8f, V(-1.6f, 1.35f, 3)).Look(4.4f, V(-.2f, 1, 1.2f)).Look(6.2f, V(1.5f, 1.4f, 3)).Look(8.2f, V(.1f, 1.4f, 3));
                }
            case Clip.Choose or Clip.ChooseLow:
                {
                    // Bag forward; take one, look it over, into the bag; take another, into the bag.
                    float t = low ? 1 : 0, end = low ? 11.4f : 9.6f;
                    var a = new Script(end);
                    Vector3 one = Station.Buy(low, 0), two = Station.Buy(low, 1);
                    var bag = low ? V(.07f, .5f, .36f) : V(.2f, 1.07f, .2f);
                    var mouth = bag + V(-.085f, -.125f, low ? .01f : .03f);
                    var eye = low ? V(-.06f, .62f, .44f) : V(-.07f, 1.24f, .33f);
                    if (low) a.Down(0, 0).Down(1.35f, 1).Down(end - 1.5f, 1).Down(end - .1f, 0);
                    Hang(a, 0, 0);
                    Hang(a, 0, .1f);
                    a.Hand(0, 1.2f + t * .3f, bag, V(-.35f, .1f, 1), V(.1f, 1, 0), .95f).Keep(0, end - 1.6f);
                    Hang(a, 0, end - (low ? .3f : .2f));
                    Hang(a, 0, end);
                    Hang(a, 1, 0);
                    Hang(a, 1, .3f + t * .4f);
                    Take(a, one, 1.5f + t, 0);
                    a.Hand(1, 2.75f + t, eye, V(.45f, .25f, .85f), V(.45f, .85f, -.25f), .5f, .03f);
                    a.Hand(1, 3.4f + t, eye + V(.01f, .012f, 0), V(.55f, .1f, .8f), V(.75f, .55f, -.1f), .5f);
                    a.Hand(1, 3.95f + t, eye, V(.4f, .3f, .85f), V(.3f, .9f, -.25f), .5f);
                    Into(a, mouth, 4.8f + t, 0, two + V(-.02f, .1f, 0));
                    Take(a, two, 5.85f + t, 1);
                    Into(a, mouth, 6.85f + t, 1, mouth + V(-.16f, .04f, .02f));
                    Hang(a, 1, end - .5f);
                    Hang(a, 1, end);
                    var seller = V(.1f, low ? .9f : 1.4f, 1.7f);
                    return a.Look(-1, V(.1f, 1.4f, 3)).Look(.25f, one).Look(2 + t, eye).Look(4.1f + t, mouth).Look(5 + t, two).Look(6.2f + t, mouth).Look(7.2f + t, seller).Look(end - .7f, V(.1f, 1.4f, 3));
                }
            case Clip.Look or Clip.LookLow:
                {
                    // Take one up, weigh it in the hand, turn it round, and put it back as it lay.
                    float t = low ? 1 : 0, end = low ? 9.6f : 7.6f;
                    var a = new Script(end);
                    var one = Station.Buy(low, 0);
                    var eye = low ? V(-.03f, .6f, .44f) : V(-.05f, 1.22f, .34f);
                    if (low) a.Down(0, 0).Down(1.35f, 1).Down(end - 1.5f, 1).Down(end - .1f, 0);
                    Hang(a, 0, 0);
                    if (low)
                    {
                        Hang(a, 0, .1f);
                        a.Hand(0, 1.5f, V(.24f, .56f, .36f), V(-.35f, -.3f, 1), Down, .4f).Keep(0, end - 1.5f);
                        Hang(a, 0, end - .2f);
                    }
                    Hang(a, 0, end);
                    Hang(a, 1, 0);
                    Hang(a, 1, .3f + t * .4f);
                    Take(a, one, 1.5f + t, 0);
                    a.Hand(1, 2.8f + t, eye, V(.45f, .25f, .85f), V(.4f, .9f, -.2f), .5f, .03f);
                    a.Hand(1, 3.35f + t, eye + Down * .02f, V(.45f, .2f, .85f), V(.4f, .9f, -.2f), .5f).Keep(1, 3.6f + t, by: Up * .025f);
                    a.Hand(1, 4.3f + t, eye, V(.65f, .1f, .7f), V(.8f, .45f, .1f), .5f);
                    a.Hand(1, 5.5f + t, one, Over, Down, .5f, .05f).Do(5.55f + t, Act.Put, 1, 0, 0).Keep(1, 5.7f + t, .15f).Keep(1, 6 + t, .2f, Up * .09f);
                    Hang(a, 1, end - .5f);
                    Hang(a, 1, end);
                    return a.Look(-1, V(.1f, 1.4f, 3)).Look(.25f, one).Look(2 + t, eye).Look(4.6f + t, one).Look(6.1f + t, V(.2f, low ? .9f : 1.4f, 1.7f)).Look(end - .7f, V(.1f, 1.4f, 3));
                }
            case Clip.Feel:
                {
                    // A shawl over a rail: the palm goes along it and back.
                    var a = new Script(8.4f);
                    var rail = Station.Rail;
                    Hang(a, 0, 0);
                    Hang(a, 1, 0);
                    Hang(a, 1, .5f);
                    var f = V(.2f, -.12f, 1);
                    a.Hand(1, 1.5f, rail + V(-.24f, .06f, -.01f), f, Down, .15f).Hand(1, 1.8f, rail + V(-.23f, 0, 0), f, Down, .22f).Hand(1, 3.1f, rail + V(-.02f, 0, 0), f, Down, .28f).Keep(1, 3.5f, .32f)
                        .Hand(1, 4.8f, rail + V(-.22f, 0, 0), f, Down, .24f).Keep(1, 5.3f).Hand(1, 5.6f, rail + V(-.22f, .06f, -.03f), f, Down, .2f);
                    Hang(a, 1, 6.8f);
                    return a.Look(-1, V(.1f, 1.4f, 3)).Look(.4f, rail + V(-.1f, 0, 0)).Look(3.2f, rail + V(.25f, -.3f, 0)).Look(5.2f, V(-.5f, 1.5f, 1)).Look(7.2f, V(.1f, 1.4f, 3));
                }
            case Clip.Sip:
                {
                    // The glass from the counter to the lips, twice, and back to its ring on the wood.
                    var a = new Script(12);
                    var (glass, f, p) = (Station.Glass, V(.75f, -.05f, .65f), V(.6f, .05f, -.75f));
                    var chest = V(-.1f, 1.18f * _size, .3f);
                    var lips = V(-.025f, 1.475f * _size, .185f);
                    Vector3 fs = V(.8f, .4f, .25f), ps = V(.35f, -.2f, -.9f);
                    Hang(a, 0, 0);
                    Hang(a, 1, 0);
                    Hang(a, 1, .4f);
                    var side = V(-.07f, .03f, -.03f);
                    a.Hand(1, 1.4f, glass + side, f, p, .1f).Hand(1, 1.75f, glass, f, p, .25f).Keep(1, 1.95f, .75f).Do(1.95f, Act.Grab, 1);
                    a.Hand(1, 2.9f, chest, f, p, .75f, .03f).Keep(1, 3.5f).Hand(1, 4.2f, lips, fs, ps, .75f).Keep(1, 4.9f).Hand(1, 5.7f, chest, f, p, .75f).Keep(1, 7)
                        .Hand(1, 7.7f, lips, fs, ps, .75f).Keep(1, 8.4f).Hand(1, 9.2f, chest, f, p, .75f).Hand(1, 10, glass, f, p, .75f, .02f)
                        .Do(10.1f, Act.Put, 1).Keep(1, 10.3f, .25f).Hand(1, 10.6f, glass + side, f, p, .1f);
                    Hang(a, 1, 11.5f);
                    return a.Look(-1, V(.1f, 1.4f, 3)).Look(.4f, glass).Look(2.4f, V(.3f, 1.3f, 2)).Look(3.4f, chest + V(0, .1f, .2f)).Look(5, V(1.6f, 1.4f, 2.4f)).Look(7, V(0, 1.2f, 1)).Look(8.6f, V(-1.2f, 1.4f, 2.4f)).Look(9.4f, glass).Look(10.7f, V(.1f, 1.4f, 3));
                }
            case Clip.Offer:
                {
                    // Two marigolds from the left palm are laid among the lamps, then the fingers go to the brow.
                    var a = new Script(10);
                    var (palm, f, p) = (V(.09f, 1.04f * _size, .27f), V(-.55f, .1f, .8f), V(-.1f, 1, 0));
                    Hang(a, 0, 0);
                    a.Hand(0, 1.1f, palm, f, p, .5f).Keep(0, 7.6f);
                    Hang(a, 0, 9.2f);
                    Hang(a, 1, 0);
                    Hang(a, 1, .3f);
                    for (int i = 0; i < 2; i++)
                    {
                        float t = 1.6f + i * 2.4f;
                        var place = Station.Lamps + V(i * .11f, .03f, -i * .03f);
                        a.Hand(1, t - .25f, palm + V(-.03f, .055f, .01f), V(.4f, -.45f, .8f), Down, .2f).Hand(1, t, palm + V(0, .03f, .01f), V(.4f, -.45f, .8f), Down, .6f).Do(t, Act.Take, 1, i)
                            .Hand(1, t + 1.1f, place, Over, Down, .6f, .05f).Do(t + 1.15f, Act.Put, 1, i, i).Keep(1, t + 1.35f, .15f).Keep(1, t + 1.6f, .2f, Up * .08f);
                    }
                    a.Hand(1, 6.7f, V(-.015f, 1.6f * _size, .165f), V(.35f, .85f, .1f), V(.3f, 0, -1), .3f).Keep(1, 7.5f);
                    Hang(a, 1, 8.8f);
                    var lamps = Station.Lamps;
                    return a.Look(-1, V(0, 1.3f, 2)).Look(.5f, palm).Look(1.7f, lamps).Look(3.3f, palm).Look(4.2f, lamps).Look(6, V(0, 1.05f, 1)).Look(8, V(0, 1.4f, 2.5f)).Look(9.3f, V(0, 1.3f, 2));
                }
            case Clip.Photo:
                {
                    // The telephone out of the pocket, held up to the temple in both hands, and away.
                    var a = new Script(10);
                    var pocket = V(-.2f, .9f * _size, .09f);
                    var up = V(-.06f, 1.46f * _size, .36f);
                    Hang(a, 0, 0);
                    Hang(a, 0, 1.6f);
                    a.Hand(0, 2.7f, up with { X = .07f }, V(-.35f, .75f, .35f), V(-.8f, .1f, .3f), .45f).Keep(0, 6.9f);
                    Hang(a, 0, 8.3f);
                    Hang(a, 1, 0);
                    a.Hand(1, .8f, pocket, V(.1f, -1, .15f), V(1, 0, -.1f), .3f).Keep(1, 1, .6f).Do(1, Act.Take, 1);
                    a.Hand(1, 2.5f, up, V(.35f, .75f, .35f), V(.8f, .1f, .3f), .5f).Keep(1, 7);
                    a.Hand(1, 8.5f, pocket, V(.1f, -1, .15f), V(1, 0, -.1f), .6f).Do(8.6f, Act.Stow, 1).Keep(1, 8.8f, .3f);
                    Hang(a, 1, 9.6f);
                    return a.Look(-1, V(.1f, 1.6f, 3)).Look(.3f, pocket + V(.1f, 0, .2f)).Look(1.5f, V(0, 1.49f * _size, .5f)).Look(7.2f, V(.4f, 2, 3)).Look(8.8f, V(.1f, 1.6f, 3));
                }
            case Clip.Light:
                {
                    // A taper from the edge of the tray, its fire from one lamp to the next two, and then the palms together.
                    var a = new Script(15);
                    var tray = V(-.36f, .9f, .5f);
                    Vector3 f = V(.3f, -.42f, .86f), p = V(.55f, -.72f, -.4f);
                    Hang(a, 0, 0);
                    Hang(a, 0, 10.4f);
                    Hang(a, 1, 0);
                    Hang(a, 1, .3f);
                    a.Hand(1, 1.5f, tray, f, p, .35f, .04f).Keep(1, 1.75f, .8f).Do(1.75f, Act.Take, 1);
                    for (int i = 0; i < 3; i++)
                    {
                        float t = 3 + i * 2.1f;
                        var at = Station.Wick(i) - Station.Taper;
                        a.Hand(1, t, at, f, p, .8f, i == 0 ? .05f : .035f).Keep(1, t + 1.15f, by: V(0, .003f, 0));
                    }
                    a.Hand(1, 9.6f, tray, f, p, .8f, .05f).Do(9.65f, Act.Stow, 1).Keep(1, 9.85f, .3f);
                    var heart = V(.012f, 1.2f * _size, .24f);
                    foreach (int s in new[] { 0, 1 })
                    {
                        a.Hand(s, 11.4f + .1f * s, s == 0 ? heart : heart with { X = -heart.X }, V(0, 1, .22f), In(s), .02f).Keep(s, 13.4f, by: V(0, .05f, .01f));
                        Hang(a, s, 14.6f + .1f * s);
                    }
                    return a.Look(-1, V(0, 1.3f, 2)).Look(.4f, tray).Look(1.9f, Station.Wick(0)).Look(4.4f, Station.Wick(1)).Look(6.5f, Station.Wick(2)).Look(9, tray).Look(10.4f, V(0, .95f, .7f)).Look(13.6f, V(0, 1.4f, 2.5f)).Look(14.8f, V(0, 1.3f, 2));
                }
            case Clip.Tend or Clip.TendLow:
                {
                    // The left hand brings two more from the basket to the gaps in the heap; the right sets them straight.
                    var a = new Script(10, low);
                    var basket = Station.Basket(low) + V(-.02f, Station.BasketFill + .005f, 0);
                    Rest(a, 0, 0, low);
                    Rest(a, 0, .3f, low);
                    Vector3 fb = V(.45f, -.45f, .75f), fs = V(-.3f, -.35f, 1);
                    for (int i = 0; i < 2; i++)
                    {
                        float t = 1.4f + i * 2.3f;
                        var gap = Station.Sell(low, i);
                        a.Hand(0, t - .35f, basket + V(-.01f, .13f, 0), fb, Down, .12f, i * .04f).Hand(0, t, basket, fb, Down, .3f).Keep(0, t + .15f, .55f).Do(t + .1f, Act.Take, 0, i)
                            .Hand(0, t + .5f, basket + V(-.03f, .16f, 0), fb, Down, .55f).Hand(0, t + 1.2f, gap, fs, Down, .55f, .03f).Do(t + 1.25f, Act.Put, 0, i, i).Keep(0, t + 1.42f, .15f).Keep(0, t + 1.65f, .15f, Up * .08f);
                    }
                    Rest(a, 0, 7, low);
                    Rest(a, 0, 10, low);
                    Rest(a, 1, 0, low);
                    Rest(a, 1, 5.7f, low);
                    // Setting straight is a touch on each, with the thing still under the palm.
                    var one = Station.Sell(low, 0);
                    a.Hand(1, 6.6f, one + V(-.01f, .055f, -.01f), Over, Down, .2f).Hand(1, 6.85f, one + Up * .008f, Over, Down, .3f).Hand(1, 7.4f, one + Up * .008f, V(.35f, -.3f, 1), Down, .34f)
                        .Hand(1, 7.75f, one + V(.05f, .06f, -.01f), Over, Down, .2f).Hand(1, 8.05f, Station.Sell(low, 1) + Up * .008f, Over, Down, .3f).Hand(1, 8.5f, Station.Sell(low, 1) + Up * .008f, V(-.1f, -.3f, 1), Down, .34f);
                    Rest(a, 1, 9.5f, low);
                    var lane = V(.4f, low ? 1.2f : 1.4f, 3);
                    return a.Look(-1, lane).Look(.4f, basket).Look(1.8f, Station.Sell(low, 0)).Look(3, basket).Look(4.1f, Station.Sell(low, 1)).Look(6, one).Look(8.7f, V(-1, low ? 1.25f : 1.45f, 3)).Look(9.4f, lane);
                }
            case Clip.Weigh or Clip.WeighLow:
                {
                    // Two from the heap to the pan, a look at the beam, then from the pan into a paper bag.
                    var a = new Script(13, low);
                    var rim = Station.Paper(low);
                    var held = V(-.13f, Station.Table(low) + .36f, Station.SellerReach(low) - .27f);
                    Rest(a, 1, 0, low);
                    Rest(a, 1, .2f, low);
                    var fp = V(-.45f, -.35f, .9f);
                    for (int i = 0; i < 2; i++)
                    {
                        float t = 1.3f + i * 2;
                        Vector3 heap = Station.Sell(low, i), pan = Station.Weighed(low, i);
                        a.Hand(1, t - .3f, heap + Up * .09f, Over, Down, .12f, .03f).Hand(1, t, heap, Over, Down, .22f).Keep(1, t + .18f, .55f).Do(t + .18f, Act.Grab, 1, i)
                            .Hand(1, t + 1, pan, fp, Down, .55f, .09f).Do(t + 1.05f, Act.Put, 1, i, i + 2).Keep(1, t + 1.2f, .15f).Keep(1, t + 1.42f, .15f, Up * .09f);
                    }
                    a.Hand(1, 5.3f, Station.Scale(low) + V(.16f, .24f, -.1f), fp, Down, .3f).Keep(1, 6.6f);
                    for (int i = 0; i < 2; i++)
                    {
                        float t = 7.1f + i * 1.65f;
                        var pan = Station.Weighed(low, i);
                        a.Hand(1, t - .22f, pan + Up * .08f, fp, Down, .12f).Hand(1, t, pan, fp, Down, .22f).Keep(1, t + .15f, .55f).Do(t + .15f, Act.Grab, 1, i)
                            .Hand(1, t + .85f, held + V(-.055f, .075f, .01f), V(.3f, -.5f, .8f), Down, .5f, .05f).Do(t + .9f, Act.Drop, 1, i).Keep(1, t + 1.05f, .1f);
                    }
                    a.Keep(1, 10.05f, .15f, V(-.05f, .06f, -.02f));
                    Rest(a, 1, 11.1f, low);
                    Rest(a, 0, 0, low);
                    Rest(a, 0, 4.9f, low);
                    // The bag is held by its rim, from the left.
                    var by = V(.055f, -.035f, -.005f);
                    Vector3 fh = V(-.35f, -.35f, .9f), ph = V(-.9f, 0, -.35f);
                    a.Hand(0, 5.7f, rim + by + V(.06f, .03f, -.02f), fh, ph, .1f).Hand(0, 5.95f, rim + by, fh, ph, .3f).Keep(0, 6.1f, .75f).Do(6.1f, Act.Grab, 0, 2)
                        .Hand(0, 6.9f, held + by, fh, ph, .75f, .04f).Keep(0, 10).Hand(0, 11, rim + by, fh, ph, .75f, .04f).Do(11.05f, Act.Put, 0, 2, 4).Keep(0, 11.25f, .2f).Hand(0, 11.45f, rim + by + V(.06f, .03f, -.02f), fh, ph, .1f);
                    Rest(a, 0, 12.3f, low);
                    var lane = V(.4f, low ? 1.2f : 1.4f, 3);
                    var scale = Station.Scale(low) + V(-.1f, Station.Pan, 0);
                    return a.Look(-1, lane).Look(.3f, Station.Sell(low, 0)).Look(1.7f, Station.Weighed(low, 0)).Look(2.6f, Station.Sell(low, 1)).Look(3.7f, scale).Look(5.3f, rim).Look(6.3f, Station.Weighed(low, 0)).Look(7.5f, held)
                        .Look(8.2f, Station.Weighed(low, 1)).Look(9.2f, held).Look(10.2f, rim).Look(11.4f, lane);
                }
            case Clip.Pack:
                {
                    // What isn't sold by weight goes straight from the table into a paper bag.
                    var a = new Script(10);
                    var rim = Station.Paper(false);
                    var held = V(.06f, Station.High + .33f, Station.SellerReach(false) - .25f);
                    var by = V(.055f, -.035f, -.005f);
                    Vector3 fh = V(-.35f, -.35f, .9f), ph = V(-.9f, 0, -.35f), fp = V(-.1f, -.45f, .9f);
                    Rest(a, 0, 0, false);
                    Rest(a, 0, .2f, false);
                    a.Hand(0, 1, rim + by + V(.06f, .03f, -.02f), fh, ph, .1f).Hand(0, 1.25f, rim + by, fh, ph, .3f).Keep(0, 1.4f, .75f).Do(1.4f, Act.Grab, 0, 2)
                        .Hand(0, 2.2f, held + by, fh, ph, .75f, .03f).Keep(0, 6.9f).Hand(0, 7.8f, rim + by, fh, ph, .75f, .03f).Do(7.85f, Act.Put, 0, 2, 4).Keep(0, 8.05f, .2f).Hand(0, 8.25f, rim + by + V(.06f, .03f, -.02f), fh, ph, .1f);
                    Rest(a, 0, 9.2f, false);
                    Rest(a, 1, 0, false);
                    Rest(a, 1, 1.4f, false);
                    for (int i = 0; i < 2; i++)
                    {
                        float t = 2.7f + i * 2.1f;
                        var from = Station.Sell(false, i);
                        a.Hand(1, t - .3f, from + Up * .08f, Over, Down, .12f, .03f).Hand(1, t, from, Over, Down, .22f).Keep(1, t + .18f, .55f).Do(t + .18f, Act.Grab, 1, i)
                            .Hand(1, t + 1.1f, held + V(-.05f, .09f, .01f), fp, Down, .5f, .05f).Do(t + 1.15f, Act.Drop, 1, i).Keep(1, t + 1.3f, .1f);
                    }
                    a.Keep(1, 6.4f, .15f, V(-.05f, .06f, -.02f));
                    Rest(a, 1, 7.5f, false);
                    var lane = V(.4f, 1.4f, 3);
                    return a.Look(-1, lane).Look(.3f, rim).Look(1.6f, Station.Sell(false, 0)).Look(3.1f, held).Look(4.1f, Station.Sell(false, 1)).Look(5.2f, held).Look(7, rim).Look(8.2f, lane);
                }
            case Clip.Wait:
                {
                    // Hands on the counter's edge, watching the lane.
                    var a = new Script(10);
                    foreach (int s in new[] { 0, 1 }) Rest(a, s, 0, false);
                    return a.Look(-1, V(.2f, 1.4f, 3)).Look(1.5f, V(-2, 1.4f, 3)).Look(4, V(-.2f, .95f, .7f)).Look(5.6f, V(2.2f, 1.4f, 3)).Look(8.6f, V(.2f, 1.4f, 3));
                }
            case Clip.Watch:
                {
                    var a = new Script(11, true);
                    foreach (int s in new[] { 0, 1 }) Rest(a, s, 0, true);
                    return a.Look(-1, V(.2f, 1.2f, 3)).Look(1.5f, V(-2, 1.25f, 3)).Look(4, V(-.2f, .5f, .9f)).Look(6, V(2.2f, 1.25f, 3)).Look(9.4f, V(.2f, 1.2f, 3));
                }
            case Clip.Call:
                {
                    var a = new Script(5);
                    foreach (int s in new[] { 0, 1 }) Hang(a, s, 0);
                    Hang(a, 1, .2f);
                    a.Hand(1, .9f, V(-.085f, 1.475f * _size, .17f), V(.05f, .75f, .6f), V(.95f, 0, -.2f), .3f).Keep(1, 3.2f);
                    Hang(a, 1, 4.4f);
                    return a.Look(-1, V(.1f, 1.4f, 3)).Look(.2f, V(-1, 1.7f, 3)).Look(1.9f, V(1.2f, 1.7f, 3)).Look(3.9f, V(.1f, 1.4f, 3));
                }
            case Clip.Sort:
                {
                    // A folded shawl from one pile to the other, smoothed flat, and back again.
                    var a = new Script(15);
                    const float half = .062f;
                    for (int s = 0; s < 2; s++)
                    {
                        int k = s == 0 ? 1 : -1;
                        Vector3 f = V(-k * .12f, -.25f, 1), p = V(-k, 0, -.05f);
                        Rest(a, s, 0, false);
                        for (int i = 0; i < 2; i++)
                        {
                            float t = .4f + i * 7.2f;
                            Vector3 from = Station.Piles[i] + V(0, Station.PileHigh + .024f, 0), to = Station.Piles[1 - i] + V(0, Station.PileHigh + .024f, 0);
                            var side = V(k * half, 0, -.02f);
                            if (i == 1) Rest(a, s, t - .1f, false);
                            a.Hand(s, t + .8f, from + side * 1.7f + V(0, .03f, 0), f, p, .1f).Hand(s, t + 1.1f, from + side, f, p, .3f).Keep(s, t + 1.25f, .4f);
                            if (s == 1) a.Do(t + 1.25f, Act.Grab, 1).Do(t + 2.35f, Act.Put, 1, 0, 1 - i);
                            a.Hand(s, t + 2.3f, to + side, f, p, .4f, .08f).Keep(s, t + 2.5f, .1f).Hand(s, t + 2.75f, to + side * 1.9f + V(0, .05f, 0), f, p, .1f);
                            // Both palms from the middle out, twice.
                            Vector3 flat = V(-k * .1f, -.04f, 1), top = to + V(0, .01f, 0);
                            for (int r = 0; r < 2; r++)
                            {
                                float u = t + 3.35f + r * 1.15f;
                                a.Hand(s, u, top + V(k * .045f, .03f, .02f), flat, Down, .06f).Hand(s, u + .15f, top + V(k * .045f, 0, .02f), flat, Down, .06f).Hand(s, u + .85f, top + V(k * .08f, 0, -.05f), flat, Down, .06f);
                            }
                        }
                        Rest(a, s, 14.2f, false);
                    }
                    return a.Look(-1, V(.2f, 1.4f, 3)).Look(.4f, Station.Piles[0]).Look(1.7f, Station.Piles[1]).Look(5.6f, V(-1, 1.45f, 3)).Look(7.4f, Station.Piles[1]).Look(8.9f, Station.Piles[0]).Look(12.9f, V(.2f, 1.4f, 3));
                }
            case Clip.Polish:
                {
                    var a = new Script(8, true);
                    a.Hand(0, 0, Bowl.Origin + V(.07f, -.025f, .01f), V(-.55f, .25f, .8f), V(-.75f, .35f, -.6f), .5f);
                    a.Hand(1, 0, Bowl.Origin + Out * .036f, V(.55f, .45f, .7f), -Out, .3f);
                    a.Work[1] = t => Rub(Tau * t * .75f) - Bowl.Origin - Out * .047f;
                    return a.Do(0, Act.Grab, 0).Do(0, Act.Grab, 1, 1).Look(-1, Bowl.Origin).Look(3.4f, V(-1, 1.2f, 3)).Look(5.4f, Bowl.Origin);
                }
            case Clip.Thread:
                {
                    // A flower from the basket, down over the needle, and on to the next.
                    var a = new Script(9, true);
                    a.Hand(0, 0, String + V(0, .03f, 0), V(-.6f, .15f, .75f), V(-.1f, -.3f, -.9f), .6f);
                    a.Do(0, Act.Grab, 0);
                    var basket = Station.Blooms + V(.02f, .11f, -.02f);
                    var top = String + V(0, -.01f, 0);
                    for (int i = 0; i < 3; i++)
                    {
                        float t = i * 3;
                        a.Hand(1, t + (i == 0 ? 0 : .3f), String + V(-.07f, .05f, -.02f), V(.5f, .1f, .8f), V(.3f, -.9f, 0), .35f);
                        a.Hand(1, t + .95f, basket + Up * .06f, Over, Down, .15f, .04f).Hand(1, t + 1.15f, basket, Over, Down, .3f).Keep(1, t + 1.3f, .6f).Do(t + 1.28f, Act.Take, 1, 1)
                            .Hand(1, t + 2.15f, String + V(-.02f, .07f, 0), V(.65f, .05f, .7f), V(.2f, -1, 0), .6f, .04f).Hand(1, t + 2.6f, top + V(-.01f, .01f, 0), V(.65f, .05f, .7f), V(.2f, -1, 0), .6f)
                            .Do(t + 2.66f, Act.Stow, 1, 1).Keep(1, t + 2.8f, .3f);
                    }
                    a.Hand(1, 9, String + V(-.07f, .05f, -.02f), V(.5f, .1f, .8f), V(.3f, -.9f, 0), .35f);
                    return a.Look(-1, String).Look(.2f, basket).Look(1.5f, String).Look(3.2f, basket).Look(4.5f, String).Look(6, V(1, 1.25f, 3)).Look(7.4f, String);
                }
            case Clip.Steam:
                {
                    // The lid up and aside in a cloud, two dumplings laid in, the lid back on.
                    var a = new Script(12);
                    var knob = Station.Steamer + Up * (Station.Tier + Station.Lid);
                    Vector3 fl = V(-.2f, -.25f, 1), aside = knob + V(.25f, .07f, -.13f);
                    Rest(a, 0, 0, false);
                    Rest(a, 0, .2f, false);
                    a.Hand(0, 1, knob + V(.01f, .07f, -.02f), fl, Down, .15f).Hand(0, 1.3f, knob, fl, Down, .3f).Keep(0, 1.45f, .7f).Do(1.45f, Act.Grab, 0).Hand(0, 2.5f, aside, fl, Down, .7f, .09f).Keep(0, 7.6f)
                        .Hand(0, 8.7f, knob, fl, Down, .7f, .09f).Do(8.75f, Act.Put, 0).Do(8.9f, Act.Stow, 1, 1).Do(8.9f, Act.Stow, 1, 2).Keep(0, 8.95f, .2f).Keep(0, 9.2f, .15f, Up * .07f);
                    Rest(a, 0, 10.3f, false);
                    Rest(a, 1, 0, false);
                    Rest(a, 1, 1.9f, false);
                    var raw = Station.Raw + Up * .07f;
                    for (int i = 0; i < 2; i++)
                    {
                        float t = 2.9f + i * 2.2f;
                        var into = Station.Dumpling(i) + Up * .015f;
                        a.Hand(1, t - .2f, raw + V(i * .04f, .08f, 0), V(-.2f, -.4f, 1), Down, .2f, .05f * i).Hand(1, t, raw + V(i * .04f, 0, 0), V(-.2f, -.4f, 1), Down, .4f).Keep(1, t + .15f, .7f).Do(t + .12f, Act.Take, 1, i + 1)
                            .Hand(1, t + 1.1f, into, V(.3f, -.45f, .9f), Down, .7f, .16f).Do(t + 1.15f, Act.Put, 1, i + 1, i + 1).Keep(1, t + 1.3f, .25f).Keep(1, t + 1.55f, .25f, Up * .1f);
                    }
                    Rest(a, 1, 8, false);
                    return a.Look(-1, V(.3f, 1.4f, 3)).Look(.3f, knob).Look(2.2f, raw).Look(3.2f, Station.Dumpling(0)).Look(4.6f, raw).Look(5.5f, Station.Dumpling(1)).Look(7.5f, knob).Look(9.4f, V(-1, 1.4f, 3)).Look(11, V(.3f, 1.4f, 3));
                }
            case Clip.Pour:
                {
                    // The kettle off the fire, tea drawn long into a glass on the tray, and back.
                    var a = new Script(10.5f);
                    var home = Station.KettleStove + Up * (Station.Hob + Station.Bail);
                    var glass = Station.TeaTray + Up * .1f;
                    Vector3 f = V(0, -.25f, 1);
                    const float tilt = .72f;
                    var tip = V(.205f, -.1f, 0).Rotated(Vector3.Back, -tilt);
                    var over = glass - tip;
                    Vector3 ft = f.Rotated(Vector3.Back, -tilt), pt = Down.Rotated(Vector3.Back, -tilt);
                    Rest(a, 1, 0, false);
                    Rest(a, 1, .2f, false);
                    a.Hand(1, 1, home + V(0, .06f, -.02f), f, Down, .2f).Hand(1, 1.3f, home, f, Down, .4f).Keep(1, 1.5f, .95f).Do(1.5f, Act.Grab, 1).Hand(1, 2.5f, over + V(-.03f, .17f, 0), f, Down, .95f, .05f)
                        .Hand(1, 3.2f, over + Up * .07f, ft, pt, .95f).Do(3.1f, Act.Run, 1).Hand(1, 4.4f, over + Up * .24f, ft, pt, .95f).Hand(1, 5.6f, over + Up * .06f, ft, pt, .95f).Do(5.75f, Act.Stop, 1)
                        .Hand(1, 6.3f, over + V(-.03f, .17f, 0), f, Down, .95f).Hand(1, 7.4f, home, f, Down, .95f, .05f).Do(7.45f, Act.Put, 1).Keep(1, 7.65f, .3f).Keep(1, 7.9f, .2f, Up * .06f);
                    Rest(a, 1, 9, false);
                    Rest(a, 0, 0, false);
                    return a.Look(-1, V(.3f, 1.4f, 3)).Look(.4f, home).Look(1.9f, glass).Look(6, home).Look(8, V(-1, 1.4f, 3)).Look(9.4f, V(.3f, 1.4f, 3));
                }
            case Clip.Fry:
                {
                    var a = new Script(8);
                    a.Hand(1, 0, Stir(0) with { X = Station.Pan2.X }, V(.05f, -.3f, 1), Down, .95f);
                    // Round the pan twice, then a turn of the bread.
                    a.Work[1] = t => Stir(Tau * t / 4) - (Stir(0) with { X = Station.Pan2.X }) + Up * (.03f * Pow(Max(0, Sin(Tau * t / 4 + 1)), 6));
                    Rest(a, 0, 0, false);
                    var pan = Station.Pan2 + Up * Station.Oil;
                    return a.Do(0, Act.Grab, 1).Look(-1, pan).Look(4.4f, V(.8f, 1.4f, 3)).Look(6, pan);
                }
            case Clip.Halt:
                {
                    // Held up between the shafts: the weight comes off the arms, and he looks for a way through.
                    var a = new Script(7);
                    foreach (int s in new[] { 0, 1 }) a.Hands[s].Add(new(0, Shaft(s, Station.Drawn), Shafted(s).GetRotationQuaternion(), 1.05f, 0));
                    return a.Look(-1, V(.1f, 1.3f, 4)).Look(1.2f, V(1.8f, 1.35f, 3)).Look(3.4f, V(-1.7f, 1.35f, 3)).Look(5.6f, V(.1f, 1.3f, 4));
                }
            case Clip.Park or Clip.TakeUp:
                {
                    // Knees bend, the shafts go down on their props, fingers open, and he straightens up.
                    var a = new Script(2.3f);
                    a.Down(0, 0).Down(.15f, 0).Down(1.05f, .2f).Down(1.3f, .2f).Down(2.1f, 0);
                    foreach (int s in new[] { 0, 1 })
                    {
                        int k = s == 0 ? 1 : -1;
                        var turn = Shafted(s).GetRotationQuaternion();
                        a.Hands[s].Add(new(0, Shaft(s, Station.Drawn), turn, 1.05f, 0));
                        a.Hands[s].Add(new(.15f, Shaft(s, Station.Drawn), turn, 1.05f, 0));
                        a.Hands[s].Add(new(1.1f, Shaft(s, Station.Shaft), turn, 1.05f, 0));
                        a.Do(1.12f, Act.Put, s).Keep(s, 1.35f, .2f).Keep(s, 1.6f, .15f, V(k * .055f, .02f, 0));
                        Hang(a, s, 2.2f);
                        Hang(a, s, 2.3f);
                    }
                    if (clip == Clip.TakeUp) a = a.Reversed();
                    return clip == Clip.Park ? a.Look(-1, V(.1f, 1.3f, 4)).Look(.1f, V(.5f, .6f, .5f)).Look(1.5f, V(.1f, 1.4f, 3))
                        : a.Look(-1, V(.1f, 1.4f, 3)).Look(.1f, V(.5f, .6f, .4f)).Look(1.3f, V(.1f, 1.3f, 4));
                }
            case Clip.Bear:
                {
                    var a = new Script(6);
                    foreach (int s in new[] { 0, 1 }) a.Hand(s, 0, End(s, Carried), Along, In(s), .45f);
                    return a.Look(-1, V(.1f, 1.3f, 3)).Look(1.4f, V(1.4f, 1.3f, 3)).Look(3.4f, V(-1.2f, 1.3f, 3)).Look(5.2f, V(.1f, 1.3f, 3));
                }
            case Clip.Lift or Clip.LiftTop: return Hoist(Station.Bed + (clip == Clip.LiftTop ? Station.Stacked : 0), 2.4f, clip == Clip.Lift ? .16f : 0, false);
            case Clip.Stow or Clip.StowTop: return Hoist(Station.Bed + (clip == Clip.StowTop ? Station.Stacked : 0), 2.4f, clip == Clip.Stow ? .16f : 0, true);
            case Clip.PickUp: return Hoist(0, 3, .82f, false);
            case Clip.SetLow: return Hoist(0, 3, .82f, true);
            case Clip.SetMid: return Hoist(Station.Stacked, 2.7f, .5f, true);
            case Clip.SetTop: return Hoist(Station.Stacked * 2, 2.4f, .22f, true);
            case Clip.Brow:
                {
                    // The back of a wrist across the brow, both hands to the small of the back, and a look at the work done.
                    var a = new Script(5.2f);
                    float brow = 1.57f * _size;
                    Hang(a, 1, 0);
                    Hang(a, 1, .25f);
                    a.Hand(1, 1.05f, V(-.1f, brow, .15f), V(.95f, .22f, .05f), V(.1f, .1f, 1), .5f).Hand(1, 1.75f, V(.07f, brow + .005f, .15f), V(.95f, .22f, .02f), V(.1f, .1f, 1), .5f).Keep(1, 1.9f);
                    Hang(a, 0, 0);
                    Hang(a, 0, 2.1f);
                    foreach (int s in new[] { 0, 1 })
                    {
                        int k = s == 0 ? 1 : -1;
                        a.Hand(s, 2.95f, V(k * .205f, 1.02f * _size, -.02f), V(-k * .15f, -.25f, -1), V(-k, .1f, 0), .3f).Keep(s, 4.2f);
                        Hang(a, s, 5);
                        Hang(a, s, 5.2f);
                    }
                    var stack = V(0, .5f, .6f);
                    return a.Look(-1, stack).Look(.3f, V(0, 1.35f, 2)).Look(2.2f, stack).Look(3.1f, V(.9f, 1.4f, 2.2f)).Look(4.5f, V(.1f, 1.4f, 3));
                }
            default:
                return null;
        }

        // A crate from where it stands to the chest, or the other way. Arms take it by its ends, and what the back
        // doesn't bend the knees do.
        Script Hoist(float high, float length, float squat, bool down)
        {
            var a = new Script(length);
            Vector3 stood = V(0, high, Station.Before), up = stood + V(0, .06f, -.02f);
            float slow = length - 2.4f;
            if (squat > 0) a.Down(0, 0).Down(.95f + slow * .6f, squat).Down(1.25f + slow * .6f, squat).Down(length - .25f, 0);
            foreach (int s in new[] { 0, 1 })
            {
                float t = .95f + slow * .6f;
                Hang(a, s, 0);
                Hang(a, s, .08f);
                a.Hand(s, t - .22f, End(s, stood, .055f) + V(0, .05f, -.015f), Along, In(s), .15f).Hand(s, t, End(s, stood), Along, In(s), .45f).Keep(s, t + .15f).Do(t + .12f, Act.Grab, s)
                    .Hand(s, t + .55f, End(s, up), Along, In(s), .45f).Hand(s, length - .08f, End(s, Carried), Along, In(s), .45f).Keep(s, length);
            }
            var there = stood + V(0, .2f, 0);
            if (!down) return a.Look(-1, V(0, 1.2f, 1.5f)).Look(.02f, there).Look(length - .75f, V(.1f, 1.3f, 3));
            return a.Reversed().Look(-1, V(.1f, 1.3f, 3)).Look(.05f, there).Look(length - .7f, V(.1f, 1.35f, 2));
        }

        // Over it, down on it, fingers round it.
        static void Take(Script a, Vector3 at, float t, int ware) =>
            a.Hand(1, t - .35f, at + V(0, .08f, -.02f), Over, Down, .12f, .03f).Hand(1, t, at, Over, Down, .22f).Keep(1, t + .2f, .55f).Do(t + .2f, Act.Grab, 1, ware);

        static void Into(Script a, Vector3 mouth, float t, int ware, Vector3 away) =>
            a.Hand(1, t, mouth, V(.75f, -.35f, .55f), Down, .5f, .05f).Do(t + .05f, Act.Drop, 1, ware).Keep(1, t + .2f, .08f).Hand(1, t + .5f, mouth.Lerp(away, .35f) + Up * .05f, V(.55f, -.2f, .8f), Down, .15f);
    }

    /// <summary>Stage a script: first how far the back must lean and turn for the hands to reach, evened out over
    /// time, then every joint.</summary>
    private Staged Play(Script a, bool once)
    {
        int n = (int)Round(a.Length * Rate);
        var bends = new Bend[n];
        var raw = new Vector3[n];
        for (int f = 0; f < n; f++)
        {
            bends[f] = new(this, a, (float)f / Rate, f / (float)n);
            raw[f] = bends[f].Solve(f == 0 ? Vector3.Zero : raw[f - 1] * .9f, bends[f].Ease);
        }
        // Even the back's movement out over time, and wherever that leaves a hand short, bend more round that moment.
        var back = Soften(raw, .2f, once);
        for (int round = 0; round < 14; round++)
        {
            bool done = true;
            for (int f = 0; f < n; f++)
            {
                if (bends[f].Short(back[f]) < .002f) continue;
                raw[f] += 1.6f * (bends[f].Solve(back[f], back[f]) - back[f]);
                done = false;
            }
            if (done) break;
            back = Soften(raw, .2f, once);
        }
        var frames = new Transform3D[n + 1][];
        for (int f = 0; f < n; f++)
        {
            float t = (float)f / Rate;
            var (lean, twist, tilt) = (Max(0, back[f].X), back[f].Y, back[f].Z);
            Base(a, t, f / (float)n, lean);
            Torso(lean * (1 - Hinge), twist, tilt);
            var eyes = _g[_r.Crown].Origin + V(0, .06f, .05f);
            var d = a.Gaze(t) - eyes;
            float yaw = Math.Clamp(Mathf.Wrap(Atan2(d.X, d.Z) - twist, -PI, PI), -1, 1);
            float nod = Math.Clamp(Atan2(-d.Y, Sqrt(d.X * d.X + d.Z * d.Z)) - lean, -.55f, .72f);
            Turn(_r.Neck, nod * .4f, yaw * .4f, 0);
            Turn(_r.Crown, nod * .6f, yaw * .6f, 0);
            for (int s = 0; s < 2; s++)
            {
                var (p, turn, curl) = a.At(s, t);
                Reach(s, p, new Basis(turn), curl);
            }
            frames[f] = (Transform3D[])_g.Clone();
        }
        // What the last frame moves on to.
        frames[n] = frames[once ? n - 1 : 0];
        return new(frames, [.. a.Cues.Select(c => new Cue(Math.Clamp((int)Round(c.At * Rate), 0, n - 1), c.Act, c.Hand, c.Ware, c.Place)).OrderBy(c => c.Frame)]);
    }

    /// <summary>For the checks: how far a palm is from where its script has it, at the worst of its cues, in metres and seconds.</summary>
    internal (float By, float When) Miss(Clip clip, Moves moves)
    {
        if (Plan(clip) is not { Cues.Count: > 0 } script) return (0, 0);
        return script.Cues.Select(cue =>
        {
            int f = Math.Clamp((int)Round(cue.At * Rate), 0, moves.Rows[clip].Count - 1);
            return (moves.Palms[(moves.Rows[clip].From + f) * 2 + cue.Hand].Origin.DistanceTo(script.At(cue.Hand, (float)f / Rate).P), cue.At);
        }).Max();
    }

    private static Vector3[] Soften(Vector3[] x, float seconds, bool once)
    {
        int n = x.Length, r = (int)(seconds * Rate * 2.5f);
        var y = new Vector3[n];
        for (int f = 0; f < n; f++)
        {
            float all = 0;
            for (int k = -r; k <= r; k++)
            {
                float w = Exp(-k * k / (2 * seconds * seconds * Rate * Rate));
                (y[f], all) = (y[f] + w * x[once ? Math.Clamp(f + k, 0, n - 1) : ((f + k) % n + n) % n], all + w);
            }
            y[f] /= all;
        }
        return y;
    }

    // Hips and legs, before the back moves.
    private void Base(Script a, float t, float share, float lean)
    {
        Array.Copy(_r.Stand, _g, _g.Length);
        float down = a.Squat(t);
        if (a.Sits) Seat(lean);
        else if (down <= 0) Stand(share, a.Hands[1].Count > 1 ? .6f : 1, lean);
        else
        {
            // Down on the heels: soles stay where they stood, heels come up, knees open.
            float hip = _r.Stand[_r.Legs[0].Upper].Origin.Y;
            Shift(V(0, (.3f - hip) * down - .006f - .03f * lean * (1 - down), -.17f * down - Back * lean * (1 - down)));
            Turn(_r.Pelvis, .16f * down + Hinge * lean, 0, 0);
            for (int s = 0; s < 2; s++)
            {
                var foot = _r.Stand[_r.Legs[s].End].Origin;
                Leg(s, V(foot.X, 0, foot.Z + (s == 0 ? .03f : -.04f)), .12f + .2f * down, .1f + .55f * down, .42f * down);
            }
        }
    }

    /// <summary>How the back must bend at one frame for both hands to reach: x forward, y turning, z sideways.</summary>
    private readonly struct Bend
    {
        private readonly Vector3 _hips, _low, _mid, _left, _right, _toLeft, _toRight;
        private readonly float _back, _sink, _armLeft, _armRight, _least;

        /// <summary>The back at its easiest.</summary>
        internal Vector3 Ease => V(_least, 0, 0);

        internal Bend(Acting by, Script a, float t, float share)
        {
            by.Base(a, t, share, 0);
            _hips = by._g[by._r.Pelvis].Origin;
            (_low, _mid) = (by._g[by._r.Spine1].Origin, by._g[by._r.Spine2].Origin);
            _back = a.Sits ? 0 : Back * (1 - a.Squat(t));
            _sink = a.Sits ? 0 : .03f * (1 - a.Squat(t));
            _least = a.Sits ? .1f : .03f + .3f * a.Squat(t);
            (_left, _toLeft, _armLeft) = Arm(0);
            (_right, _toRight, _armRight) = Arm(1);

            (Vector3, Vector3, float) Arm(int s)
            {
                var (upper, lower, end) = by._r.Arms[s];
                Vector3 shoulder = by._g[upper].Origin, elbow = by._g[lower].Origin;
                var (p, turn, _) = a.At(s, t);
                return (shoulder, p - new Basis(turn) * Within, (shoulder.DistanceTo(elbow) + elbow.DistanceTo(by._g[end].Origin)) * .97f);
            }
        }

        /// <summary>How far short of their places the hands would fall, together.</summary>
        internal float Short(Vector3 b)
        {
            const float rest = 1 - Hinge;
            var hips = new Basis(Vector3.Right, b.X * Hinge);
            var one = Basis.FromEuler(new(b.X * rest * .55f, b.Y * .5f, b.Z * .5f));
            var two = Basis.FromEuler(new(b.X * rest * .45f, b.Y * .5f, b.Z * .5f));
            var spine = _hips + V(0, -_sink, -_back) * b.X + hips * (_low - _hips) + one * hips * (_mid - _low);
            var turn = two * one * hips;
            return Max(0, (spine + turn * (_left - _mid)).DistanceTo(_toLeft) - _armLeft) + Max(0, (spine + turn * (_right - _mid)).DistanceTo(_toRight) - _armRight);
        }

        /// <summary>The least change from a posture that lets both hands reach.</summary>
        internal Vector3 Solve(Vector3 from, Vector3 near)
        {
            from.X = Max(from.X, 0);
            float cost = Cost(this, from);
            for (float step = .16f; step > .004f; step *= .5f)
                for (int i = 0; i < 12; i++)
                {
                    var better = from;
                    for (int k = 0; k < 6; k++)
                    {
                        var next = from;
                        next[k / 2] += k % 2 == 0 ? step : -step;
                        if (Cost(this, next) is var c && c < cost) (cost, better) = (c, next);
                    }
                    if (better == from) break;
                    from = better;
                }
            return from;

            float Cost(in Bend by, Vector3 b)
            {
                if (b.X < 0 || b.X > 1.3f || Abs(b.Y) > .8f || Abs(b.Z) > .4f) return 1e9f;
                var d = b - near;
                return by.Short(b) * 80 + d.X * d.X + .5f * d.Y * d.Y + 1.4f * d.Z * d.Z;
            }
        }
    }
}
