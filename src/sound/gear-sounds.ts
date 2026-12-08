import type { SeededRandom } from "../simulation";
import { Earshot } from "./earshot";
import type { Heard } from "./earshot";
import type { TakeKind } from "./takes";
import type { Player } from "./voices";

/** A pick heard (#371): one struck into the ice, biting well or poorly, or worked out of it;
 * whose and where (`Heard`). The 3D picture tells it. */
export interface StrikeHeard extends Heard {
  readonly kind: "strike" | "poor" | "pull";
}

/** The rope work heard (#371): a device taken off the harness, a carabiner's gate pressed open,
 * its snap shut on the rope, taken off the rope, racked on the harness again, or the jumar's cam
 * ratcheting up the rope; whose and where. The 3D picture tells it. */
export interface RopeHeard extends Heard {
  readonly kind: "unrack" | "gate" | "clip" | "unclip" | "rack" | "jumar";
}

/** How loud a kind of the gear's sounds is near, its takes, and how far it carries. */
interface GearKind {
  readonly takes: readonly { readonly take: TakeKind; readonly gain: number }[];
  readonly earshot: Earshot;
}

/**
 * The climbers' gear, heard (#371), from real recordings: an ice tool's pick thudding into hard
 * ice, the ice shattering round one that bites poorly, a pick worked out; and the steel of the
 * rope work, a carabiner off the harness's gear loop with the jingle of the rest, its gate
 * pressed open and snapping shut on the rope, and the jumar's cam ratcheting up it. The player's
 * own at their hands, another climber's from where they are (`Earshot`): a pick's thud carries
 * across the ice, a carabiner's click only a rope's length or two. Each a little louder or
 * quieter, faster or slower than the last.
 */
export class GearSounds {
  /** How far a pick's thud carries, and the steel's clicks; see `Earshot`. */
  private static readonly PICKS = new Earshot(70, 3, 15);
  private static readonly STEEL = new Earshot(25, 1.5, 8);
  private static readonly KINDS: Readonly<
    Record<StrikeHeard["kind"] | RopeHeard["kind"], GearKind>
  > = {
    strike: { takes: [{ take: "strike", gain: 0.8 }], earshot: GearSounds.PICKS },
    // Ice that shatters round the pick: the crash of it over a duller thud.
    poor: {
      takes: [
        { take: "strike-poor", gain: 0.7 },
        { take: "strike", gain: 0.3 },
      ],
      earshot: GearSounds.PICKS,
    },
    pull: { takes: [{ take: "pull", gain: 0.45 }], earshot: GearSounds.PICKS },
    unrack: { takes: [{ take: "jingle", gain: 0.3 }], earshot: GearSounds.STEEL },
    gate: { takes: [{ take: "gate", gain: 0.28 }], earshot: GearSounds.STEEL },
    clip: { takes: [{ take: "clip", gain: 0.5 }], earshot: GearSounds.STEEL },
    unclip: { takes: [{ take: "unclip", gain: 0.42 }], earshot: GearSounds.STEEL },
    rack: { takes: [{ take: "jingle", gain: 0.34 }], earshot: GearSounds.STEEL },
    jumar: { takes: [{ take: "jumar", gain: 0.4 }], earshot: GearSounds.STEEL },
  };

  constructor(
    private readonly player: Player,
    private readonly random: SeededRandom,
  ) {}

  /** Plays a pick's sound or the rope work's where it's heard: true when it sounded. */
  play(heard: StrikeHeard | RopeHeard): boolean {
    const { takes, earshot } = GearSounds.KINDS[heard.kind];
    const reached = earshot.reach(heard);
    if (reached === null) {
      return false;
    }
    let sounded = false;
    for (const { take, gain } of takes) {
      const played = this.player.play(take, {
        gain: gain * reached.gain * (0.85 + 0.3 * this.random.fraction()),
        pan: reached.pan,
        cutoff: reached.cutoff,
        rate: 0.95 + 0.1 * this.random.fraction(),
        echo: reached.echo,
      });
      sounded = played || sounded;
    }
    return sounded;
  }
}
