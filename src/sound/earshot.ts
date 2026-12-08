/** Where a sound is made, as the player's ears hear it (#371): whether it's their own, how far
 * from their ears it is, in metres, and how far to their right, from −1 on their left to 1 on
 * their right. The 3D picture tells it. */
export interface Heard {
  readonly own: boolean;
  readonly distance: number;
  readonly pan: number;
}

/** How a sound reaches the ears from where it's made: how loud, as a share of how loud it is
 * near; how bright, the pitch above which the air and the snow have taken it, in Hz; to which
 * side; and how much of it is the Icefall's echo, more the farther off. */
export interface Reached {
  readonly gain: number;
  readonly cutoff: number;
  readonly pan: number;
  readonly echo: number;
}

/**
 * How far a kind of sound carries (#352, #371): as loud as the player's own within `near` metres,
 * quieter the farther off, and not heard at all past `heard`; duller the farther, as the snow all
 * round soaks up the high notes, to a third of its brightness every `dulled` metres; more of it
 * the echo off the ice the farther off it's made, which is how the ears tell how far.
 */
export class Earshot {
  /** The brightest a sound is heard, in Hz, and the dullest, far off. */
  private static readonly BRIGHT = 18000;
  private static readonly DULL = 500;
  /** How much of a sound is echo at the ears, and at most, far off; and how far off it's half
   * of the most, in metres. */
  private static readonly ECHO = { own: 0.04, most: 0.55, half: 25 };

  constructor(
    private readonly heard: number,
    private readonly near: number,
    private readonly dulled: number,
  ) {}

  /** How a sound made where `from` says reaches the ears; none past earshot. */
  reach({ own, distance, pan }: Heard): Reached | null {
    const far = Math.max(distance, 0);
    if (!own && far > this.heard) {
      return null;
    }
    const side = Math.min(Math.max(pan, -1), 1);
    if (own) {
      return { gain: 1, cutoff: Earshot.BRIGHT, pan: side, echo: Earshot.ECHO.own };
    }
    const { BRIGHT, DULL } = Earshot;
    const { most, half } = Earshot.ECHO;
    return {
      gain: 1 / (1 + far / this.near),
      cutoff: DULL + (BRIGHT - DULL) * Math.exp(-far / this.dulled),
      pan: side,
      echo: Earshot.ECHO.own + ((most - Earshot.ECHO.own) * far) / (far + half),
    };
  }
}
