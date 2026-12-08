import type { SeededRandom } from "../simulation";
import { Earshot } from "./earshot";
import type { Heard } from "./earshot";
import type { Player } from "./voices";

/** The recordings a step is made of (#371): a boot in hard, cold snow, crunching, and in snow the
 * sun has softened; crampons on hard ice; a boot on the moraine's stones; on a ladder's aluminium
 * rung; and the front points kicked into a face of ice. */
export type StepKind = "snow-cold" | "snow-soft" | "ice" | "rock" | "rung" | "face";

/** A boot put down as it's heard (#352): what it came down on, how far it sank in metres, how
 * soft the snow is from 0 frozen hard to 1 at its softest, whose it is and where (`Heard`), and
 * how much of a walk it was, from 0 a shuffle to 1 in full stride. The 3D picture tells it. */
export interface StepHeard extends Heard {
  readonly footing: "snow" | "ice" | "rock" | "rung" | "face";
  readonly sink: number;
  readonly softness: number;
  readonly pace: number;
}

/** How a step is played: the recordings it may be, each with its share of the steps, one of
 * them played; how loud; how far to a side; above what pitch the air and the snow have taken it,
 * in Hz; and how much of it is the Icefall's echo. */
export interface StepMix {
  readonly kinds: readonly { readonly kind: StepKind; readonly share: number }[];
  readonly gain: number;
  readonly pan: number;
  readonly cutoff: number;
  readonly echo: number;
}

/**
 * The boots' steps, heard (#352), from real recordings (#371): the player's own under them, and
 * each other climber's from where they are (`Earshot`), quieter and duller the farther off, as
 * the snow all round soaks up the high notes, and to the side they're on. Each step is one
 * recording of what the boot came down on, never two at once, which would sound like two boots:
 * a step in the snow crunches hard in the cold of the night and goes soft and muffled as the sun
 * softens the snow, more of the steps the softer it is, and a boot sunk deep in it is louder; on
 * bare ice the crampons bite, on a ladder they ring on the rung, kicked into a face of ice the
 * front points go in, and on the moraine's stones, before the crampons go on, the boots crunch
 * on rock. A take is picked at random each step, a little louder or quieter and faster or
 * slower, so no two steps sound alike.
 */
export class Footsteps {
  /** How far off a step is heard at all, and how near it's as loud as the player's own, in
   * metres, and how far the snow takes a third of its brightness; how loud the player's own
   * are. */
  private static readonly EARSHOT = new Earshot(40, 2, 12);
  private static readonly OWN = 0.7;
  /** How much louder or quieter, and faster or slower, a take may be played than recorded. */
  private static readonly LOUDER = 0.15;
  private static readonly FASTER = 0.03;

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
    const gain =
      Footsteps.OWN * reached.gain * (0.55 + 0.45 * pace) * (1 + Math.min(sink, 0.25) * 2);
    const soft = Math.min(Math.max(softness, 0), 1);
    const kinds: StepMix["kinds"] =
      footing === "snow"
        ? [
            { kind: "snow-cold" as const, share: 1 - soft },
            { kind: "snow-soft" as const, share: soft },
          ].filter(({ share }) => share > 0)
        : [{ kind: footing, share: 1 }];
    return { kinds, gain, pan: reached.pan, cutoff: reached.cutoff, echo: reached.echo };
  }

  /** Plays a step as it's heard: true when it sounded, false when sound isn't on yet, its
   * recordings haven't come or the step is too far off. */
  play(step: StepHeard): boolean {
    const mix = Footsteps.mix(step);
    if (mix === null) {
      return false;
    }
    return this.player.play(this.pick(mix.kinds), {
      gain: mix.gain * (1 + Footsteps.LOUDER * (2 * this.random.fraction() - 1)),
      pan: mix.pan,
      cutoff: mix.cutoff,
      rate: 1 + Footsteps.FASTER * (2 * this.random.fraction() - 1),
      echo: mix.echo,
    });
  }

  /** One of the recordings a step may be, each as often as its share. */
  private pick(kinds: StepMix["kinds"]): StepKind {
    let left = this.random.fraction() * kinds.reduce((sum, { share }) => sum + share, 0);
    for (const { kind, share } of kinds) {
      left -= share;
      if (left < 0) {
        return kind;
      }
    }
    return kinds[kinds.length - 1]?.kind ?? "snow-cold";
  }
}
