/**
 * A ladder `length` metres long staged to break (#209), as both pictures draw it: broken, it
 * swings down into its crevasse from the end that holds over so many seconds, knocks against the
 * wall and settles; hanging there, it sways this far, in radians, so many times a second, more
 * while it's hauled back up, catching up with the haul over so many seconds (#228). The 3D picture
 * swings it the same way (#375).
 */
export class BrokenLadder {
  static readonly SWING = { fall: 0.55, knock: 0.35, back: 0.18, settle: 3 };
  static readonly HANGING = {
    sway: 0.02,
    hz: 0.3,
    hauled: 0.035,
    pulls: 0.9,
    catches: 0.3,
  };

  constructor(private readonly length: number) {}

  /** How it hangs, `since` seconds after it broke, `raised` of the way hauled back up as the
   * picture has caught up with the haul, `elapsed` seconds into the picture: how far round it has
   * swung, 0 laid and 1 hanging straight down; and how far it sways off that, in radians, the way
   * it swung. Hauled back up, it comes round again in pulls, swaying more for them; hanging, the
   * crevasse's air sways it a little. */
  hanging(
    since: number,
    raised: number,
    elapsed: number,
  ): { readonly round: number; readonly sway: number } {
    const { HANGING } = BrokenLadder;
    const pull =
      raised > 0
        ? HANGING.hauled * Math.max(Math.sin(2 * Math.PI * HANGING.pulls * elapsed), 0)
        : 0;
    const sway = HANGING.sway * Math.sin(2 * Math.PI * HANGING.hz * elapsed + this.length);
    return {
      round: BrokenLadder.swung(since) * (1 - raised * raised * (3 - 2 * raised)),
      sway: (sway - pull) * (1 - raised),
    };
  }

  /** How far round a broken ladder has swung, `seconds` after it broke: 0 laid, 1 hanging. It
   * falls faster and faster, knocks against the wall, rebounds a little and settles. */
  private static swung(seconds: number): number {
    const { fall, knock, back } = BrokenLadder.SWING;
    if (seconds < fall) {
      const share = seconds / fall;
      return share * share;
    }
    const after = seconds - fall;
    return 1 - back * Math.abs(Math.sin((Math.PI * after) / knock)) * Math.exp(-3 * after);
  }
}
