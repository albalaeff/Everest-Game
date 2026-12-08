import type { SeededRandom } from "../simulation";
import type { Player } from "./voices";

/** A breath of the player's heard (#371): in or out; how hard, from 0 at rest at the mountain's
 * foot to 1 gasping; and whether it's through an oxygen mask. The 3D picture tells it, at the
 * pace the body breathes. */
export interface BreathHeard {
  readonly out: boolean;
  readonly hard: number;
  readonly masked: boolean;
}

/**
 * The player's own breath (#371), from real recordings: in the thin air of the Icefall it's
 * heard, quiet standing, and harder, louder, the faster the body breathes, on the move, high,
 * tired; through an oxygen mask, muffled in its rubber. The breath out a little louder than the
 * breath in. A take at random each time, a little louder or quieter, so no two sound alike.
 */
export class BreathSound {
  /** How loud a breath is at rest and gasping, in and out. */
  private static readonly LOUD = { in: { rest: 0.05, gasp: 0.38 }, out: { rest: 0.07, gasp: 0.5 } };
  /** How bright a breath is, in Hz, in the open air and through the mask. */
  private static readonly BRIGHT = { open: 9000, masked: 1500 };
  /** How much louder a breath through the mask is, for the hiss of it in the rubber. */
  private static readonly MASK = 1.2;

  constructor(
    private readonly player: Player,
    private readonly random: SeededRandom,
  ) {}

  /** Plays a breath: true when it sounded. */
  breathe({ out, hard, masked }: BreathHeard): boolean {
    const { rest, gasp } = out ? BreathSound.LOUD.out : BreathSound.LOUD.in;
    const share = Math.min(Math.max(hard, 0), 1);
    return this.player.play(out ? "breath-out" : "breath-in", {
      gain:
        (rest + (gasp - rest) * share) *
        (masked ? BreathSound.MASK : 1) *
        (0.85 + 0.3 * this.random.fraction()),
      pan: 0,
      cutoff: masked ? BreathSound.BRIGHT.masked : BreathSound.BRIGHT.open,
      rate: 0.96 + 0.08 * this.random.fraction(),
      echo: 0,
    });
  }
}
