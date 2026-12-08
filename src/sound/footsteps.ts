import type { SeededRandom } from "../simulation";
import { Earshot } from "./earshot";
import type { Heard } from "./earshot";
import type { Player } from "./voices";

/** The recordings a step is made of (#371): a boot in hard, cold snow, crunching, and in snow the
 * sun has softened; crampons on hard ice, and their points biting; a boot on the moraine's
 * stones; on a ladder's aluminium rung; and the front points kicked into a face of ice. */
export type StepKind = "snow-cold" | "snow-soft" | "ice" | "points" | "rock" | "rung" | "face";

/** A boot put down as it's heard (#352): what it came down on, how far it sank in metres, how
 * soft the snow is from 0 frozen hard to 1 at its softest, whose it is and where (`Heard`), and
 * how much of a walk it was, from 0 a shuffle to 1 in full stride. The 3D picture tells it. */
export interface StepHeard extends Heard {
  readonly footing: "snow" | "ice" | "rock" | "rung" | "face";
  readonly sink: number;
  readonly softness: number;
  readonly pace: number;
}

/** How a step is played: which recordings, each how loud; how far to a side; above what pitch
 * the air and the snow have taken it, in Hz; how fast it's played, slower and lower for a boot
 * sunk deep; and how much of it is the Icefall's echo. */
export interface StepMix {
  readonly layers: readonly { readonly kind: StepKind; readonly gain: number }[];
  readonly pan: number;
  readonly cutoff: number;
  readonly rate: number;
  readonly echo: number;
}

/**
 * The boots' steps, heard (#352), from real recordings (#371): the player's own under them, and
 * each other climber's from where they are (`Earshot`), quieter and duller the farther off, as
 * the snow all round soaks up the high notes, and to the side they're on. A step in the snow
 * crunches hard in the cold of the night and goes soft and muffled as the sun softens the snow,
 * a boot sunk deep in it slower and lower; the crampons' points bite under it in the hard snow,
 * on bare ice, on a ladder's rung and kicked into a face; on the moraine's stones, before the
 * crampons go on, the boots crunch on rock. A take is picked at random each step, a little
 * faster or slower and louder or quieter, so no two steps sound alike.
 */
export class Footsteps {
  /** How far off a step is heard at all, and how near it's as loud as the player's own, in
   * metres, and how far the snow takes a third of its brightness; how loud the player's own
   * are. */
  private static readonly EARSHOT = new Earshot(40, 2, 12);
  private static readonly OWN = 0.7;
  /** How loud the crampons' points are under a step, as a share of the step: in snow frozen
   * hard, on bare ice, on a rung and kicked into a face. */
  private static readonly POINTS = { snow: 0.3, ice: 0.6, rung: 0.35, face: 0.45 };
  /** How quiet a layer may be and still be played. */
  private static readonly QUIET = 0.005;

  constructor(
    private readonly player: Player,
    private readonly random: SeededRandom,
  ) {}

  /** How a step sounds where it's heard; none when it's too far off to hear. */
  static mix(step: StepHeard): StepMix | null {
    const reached = Footsteps.EARSHOT.reach(step);
    if (reached === null) {
      return null;
    }
    const { footing, sink, softness, pace } = step;
    // A shuffle is quieter than a stride, and a boot sunk deep in snow makes more of it.
    const loud =
      Footsteps.OWN * reached.gain * (0.55 + 0.45 * pace) * (1 + Math.min(sink, 0.25) * 2);
    const soft = Math.min(Math.max(softness, 0), 1);
    const points = (share: number): { readonly kind: StepKind; readonly gain: number } => ({
      kind: "points",
      gain: loud * share,
    });
    const layers: StepMix["layers"] =
      footing === "snow"
        ? [
            { kind: "snow-cold", gain: loud * (1 - soft) },
            { kind: "snow-soft", gain: loud * soft },
            points(Footsteps.POINTS.snow * (1 - soft)),
          ]
        : footing === "rock"
          ? [{ kind: "rock", gain: loud }]
          : [{ kind: footing, gain: loud }, points(Footsteps.POINTS[footing])];
    const rate = footing === "snow" ? 1 - Math.min(sink, 0.25) * 0.8 : 1;
    return { layers, pan: reached.pan, cutoff: reached.cutoff, rate, echo: reached.echo };
  }

  /** Plays a step as it's heard: true when it sounded, false when sound isn't on yet, its
   * recordings haven't come or the step is too far off. */
  play(step: StepHeard): boolean {
    const mix = Footsteps.mix(step);
    if (mix === null) {
      return false;
    }
    let sounded = false;
    for (const { kind, gain } of mix.layers) {
      if (gain < Footsteps.QUIET) {
        continue;
      }
      const played = this.player.play(kind, {
        gain: gain * (0.8 + 0.4 * this.random.fraction()),
        pan: mix.pan,
        cutoff: mix.cutoff,
        rate: mix.rate * (0.94 + 0.12 * this.random.fraction()),
        echo: mix.echo,
      });
      sounded = played || sounded;
    }
    return sounded;
  }
}
