using Godot;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Acting
{
    // The forearm comes up behind the edge before travelling over the display.
    // During recovery it comes back first. The other hand stays soft at the hip.
    private void Sell(Clip clip, float t, float breath)
    {
        int side = clip is Clip.SweepLeft or Clip.MarkLeft or Clip.DetailLeft or Clip.DrawLeft or Clip.SettleLeft ? 0 : 1;
        int sign = side == 0 ? 1 : -1;
        float lift = Hold(t, .08f, .31f, .52f, .82f);
        float reach = Hold(t, .21f, .39f, .47f, .65f);
        float beat = Hold(t, .31f, .41f, .43f, .56f);
        float glance = clip is Clip.SweepLeft or Clip.SweepRight or Clip.ShowWidth ? Hold(t, .04f, .18f, .31f, .53f) : 0;
        Stand(t, .42f);
        Torso(.012f + breath + .024f * reach, -sign * .058f * lift, sign * .015f * beat,
            .065f * glance + .03f * beat, sign * .1f * glance);
        Hang();
        if (lift <= .001f) return;

        // Thumb toward the face, fingers forward. Set a direction for the palm
        // independent of the finger axis, including on the mirrored takes.
        void Pose(int arm, float x, float y, float z, Vector3 fingers, Vector3 normal,
            float curl, float open, bool index = false)
        {
            int k = arm == 0 ? 1 : -1;
            var at = V(k * x, y, .145f + z * Hold(t, .18f, .32f, .53f, .68f));
            Hand(arm, at, fingers, normal, curl, lift, 1.32f);
            Unfurl(arm, open * lift, index);
        }

        switch (clip)
        {
            case Clip.SweepLeft or Clip.SweepRight:
                // Follow the row of goods outwards with the fingertips, then look back.
                float sweep = Hold(t, .26f, .52f, .58f, .8f);
                Pose(side, .128f + .156f * sweep, 1.12f - .04f * beat, .185f,
                    V(sign * (.35f * sweep - .27f), -.12f, 1), V(-sign * .32f, -1, -.1f), .08f, .88f);
                break;
            case Clip.MarkLeft or Clip.MarkRight:
                // A short edge-on beat ending on a stressed word.
                Pose(side, .18f, 1.21f - .105f * beat, .125f + .035f * beat,
                    V(-sign * .22f, .32f - .34f * beat, 1), V(-sign, -.23f, 0), .17f, .71f);
                break;
            case Clip.DetailLeft or Clip.DetailRight:
                // Indicate a detail below eye level. Keep the remaining fingers curled.
                Pose(side, .172f, 1.125f - .025f * beat, .17f + .044f * reach,
                    V(-sign * .16f, -.32f, 1), V(-sign * .6f, -1, 0), .31f, 1, true);
                break;
            case Clip.DrawLeft or Clip.DrawRight:
                // Draw the hand back towards the chest to finish a question.
                float back = Hold(t, .31f, .52f, .59f, .73f);
                Pose(side, .197f - .067f * back, 1.137f + .085f * back, .177f - .108f * back,
                    V(-sign * .52f, .39f + .53f * back, 1 - .82f * back),
                    V(-sign, -.14f, -.17f - .82f * back), .21f + .13f * back, .64f);
                break;
            case Clip.SettleLeft or Clip.SettleRight:
                // A measured downward settling motion, with a small rebound.
                float lower = Hold(t, .27f, .45f, .54f, .79f);
                Pose(side, .205f, 1.18f - .1f * lower + .021f * Hold(t, .45f, .51f, .54f, .61f), .132f,
                    V(-sign * .26f, -.03f, 1), V(-sign * .28f, -1, 0), .05f, .84f);
                break;
            case Clip.ShowWidth:
                // Bracket a width. The second hand opens a fraction later.
                for (int arm = 0; arm < 2; arm++)
                {
                    float part = Hold(t - arm * .045f, .25f, .4f, .47f, .62f);
                    Pose(arm, .113f + .122f * part, 1.125f + .012f * arm, .14f,
                        V(0, .08f, 1), In(arm) + Down * .15f, .12f, .78f);
                }
                break;
        }
    }
}
