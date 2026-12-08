import type { HazardKind, SeededRandom } from "../simulation";
import type { AirHeard } from "./air";
import { Earshot } from "./earshot";
import type { Heard } from "./earshot";
import type { TakeKind } from "./takes";
import type { Player } from "./voices";

/** A hazard heard (#371): a zone of the route beginning to go, a serac cracking, a slab or a
 * cornice breaking off high above, a snow bridge creaking; or what goes coming down; where it is
 * (`Heard`). The 3D picture tells it, from the simulation's hazards. */
export interface HazardHeard extends Heard {
  readonly kind: HazardKind;
  readonly phase: "warning" | "falling";
}

/** A take a sound is made of: which, how loud near, and how many seconds after the first. */
interface Part {
  readonly take: TakeKind;
  readonly gain: number;
  readonly after?: number;
}

/** The glacier's own sounds of a kind, heard at random: how many a minute in the cold of the
 * night and at the warmest of the day, how near and how far off they're made, in metres, and
 * the takes they're made of, each as likely as its weight. */
interface Ambient {
  readonly perMinute: { readonly cold: number; readonly warm: number };
  readonly near: number;
  readonly far: number;
  readonly takes: readonly {
    readonly take: TakeKind;
    readonly weight: number;
    readonly gain: number;
  }[];
  readonly earshot: Earshot;
}

/**
 * The glacier (#371), from real recordings: the Icefall is moving ice, and it's heard moving,
 * a creak, a crack, a low groan somewhere in it, more often as the day warms it; now and then,
 * far off, a serac coming down or an avalanche off the valley's walls, a rumble from a kilometre
 * away, more of them by day. And the route's own hazards, as the simulation has them go: a
 * serac's crack and groan before it comes down (#209, the training's crack), long enough to stop
 * or back off, and its fall; a slab or a cornice breaking off high above, and the avalanche;
 * a snow bridge creaking, and the snow pouring down into the crevasse. Sat in a tent, the walls
 * take the most of it.
 */
export class GlacierSounds {
  /** How far the glacier's sounds carry; see `Earshot`. A serac's fall is heard across the
   * valley, a dull rumble from far off. */
  private static readonly ICE = new Earshot(400, 15, 60);
  private static readonly VALLEY = new Earshot(6000, 40, 250);
  private static readonly AMBIENT: readonly Ambient[] = [
    {
      perMinute: { cold: 0.4, warm: 2.4 },
      near: 15,
      far: 120,
      takes: [
        { take: "creak", weight: 5, gain: 0.7 },
        { take: "crack", weight: 3, gain: 0.8 },
        { take: "groan", weight: 2, gain: 0.8 },
      ],
      earshot: GlacierSounds.ICE,
    },
    {
      perMinute: { cold: 0.03, warm: 0.2 },
      near: 400,
      far: 1800,
      takes: [
        { take: "collapse", weight: 5, gain: 1 },
        { take: "avalanche", weight: 3, gain: 1 },
        { take: "slough", weight: 2, gain: 0.8 },
      ],
      earshot: GlacierSounds.VALLEY,
    },
  ];
  /** Each kind of hazard: its warning and its fall, louder than anything else on the glacier:
   * the limiter holds a near one down. */
  private static readonly HAZARDS: Readonly<
    Record<HazardKind, Readonly<Record<HazardHeard["phase"], readonly Part[]>>>
  > = {
    serac: {
      warning: [
        { take: "crack", gain: 1.4 },
        { take: "groan", gain: 1.2, after: 0.6 },
      ],
      falling: [{ take: "collapse", gain: 2 }],
    },
    avalanche: {
      warning: [{ take: "crack", gain: 1.4 }],
      falling: [{ take: "avalanche", gain: 2 }],
    },
    cornice: {
      warning: [{ take: "crack", gain: 1.4 }],
      falling: [
        { take: "collapse", gain: 1.6 },
        { take: "slough", gain: 1, after: 1.5 },
      ],
    },
    crevasse: {
      warning: [
        { take: "creak", gain: 1.2 },
        { take: "crack", gain: 0.8, after: 0.8 },
      ],
      falling: [{ take: "slough", gain: 1.4 }],
    },
  };
  /** How much of the glacier a tent's walls let through, sat in it: of its loudness and of its
   * brightness. */
  private static readonly WALLS = { gain: 0.6, cutoff: 0.3 };

  constructor(
    private readonly player: Player,
    private readonly random: SeededRandom,
  ) {}

  /** The glacier's own sounds `seconds` after the last frame, at random, as warm as `air` says
   * the day is. */
  listen(seconds: number, air: AirHeard): void {
    const warmth = Math.min(Math.max(air.warmth, 0), 1);
    for (const ambient of GlacierSounds.AMBIENT) {
      const { cold, warm } = ambient.perMinute;
      const often = (cold + (warm - cold) * warmth) / 60;
      if (!this.random.chance(often * Math.max(seconds, 0))) {
        continue;
      }
      const { take, gain } = this.pick(ambient.takes);
      const distance = ambient.near + (ambient.far - ambient.near) * this.random.fraction();
      const pan = 2 * this.random.fraction() - 1;
      this.sound([{ take, gain }], { own: false, distance, pan }, ambient.earshot, air.inside);
    }
  }

  /** Plays a hazard as it's heard: true when it sounded. */
  hazard(hazard: HazardHeard, inside = 0): boolean {
    return this.sound(
      GlacierSounds.HAZARDS[hazard.kind][hazard.phase],
      hazard,
      GlacierSounds.VALLEY,
      inside,
    );
  }

  /** Plays the takes of a sound made where `from` says, through a tent's walls `inside` it. */
  private sound(parts: readonly Part[], from: Heard, earshot: Earshot, inside: number): boolean {
    const reached = earshot.reach(from);
    if (reached === null) {
      return false;
    }
    const walls = Math.min(Math.max(inside, 0), 1);
    const { WALLS } = GlacierSounds;
    let sounded = false;
    for (const { take, gain, after } of parts) {
      const played = this.player.play(take, {
        gain:
          gain *
          reached.gain *
          (1 - (1 - WALLS.gain) * walls) *
          (0.85 + 0.3 * this.random.fraction()),
        pan: reached.pan,
        cutoff: reached.cutoff * (1 - (1 - WALLS.cutoff) * walls),
        rate: 0.9 + 0.15 * this.random.fraction(),
        echo: reached.echo,
        after: after ?? 0,
      });
      sounded = played || sounded;
    }
    return sounded;
  }

  /** One of `takes`, each as likely as its weight. */
  private pick<Take extends { readonly weight: number }>(takes: readonly Take[]): Take {
    const total = takes.reduce((sum, { weight }) => sum + weight, 0);
    let left = this.random.fraction() * total;
    for (const take of takes) {
      left -= take.weight;
      if (left < 0) {
        return take;
      }
    }
    const last = takes[takes.length - 1];
    if (last === undefined) {
      throw new RangeError("No takes to pick from");
    }
    return last;
  }
}
