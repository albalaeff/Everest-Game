import type { SeededRandom } from "../simulation";
import type { AirHeard } from "./air";
import type { LoopKind } from "./takes";
import type { Loop, Player } from "./voices";

/** A bed of the wind: its loop; from how hard a wind it's heard and how hard one it's at its
 * loudest in, 0 to 1; how loud it is then; and how much of that it keeps in a calm. */
interface Bed {
  readonly kind: LoopKind;
  readonly from: number;
  readonly full: number;
  readonly gain: number;
  readonly calm: number;
}

/**
 * The wind (#371), from real recordings, all round the player: the wind over the glacier in any
 * weather, a breath of it on a clear night and a roar in a gale; a snowstorm's wind over it as
 * the wind rises; the wind whistling over the ridges in the hardest of it; and gusts, that come
 * and go in a wind, and one that's on its way to jolt the climbers, heard before it hits (#197).
 * The harder it blows, the higher it hisses. Sat in a tent, its walls take the most of it, and
 * its hiss.
 */
export class WindSound {
  private static readonly BEDS: readonly Bed[] = [
    { kind: "wind", from: 0, full: 0.75, gain: 0.5, calm: 0.15 },
    { kind: "storm", from: 0.35, full: 0.9, gain: 0.7, calm: 0 },
    { kind: "whistle", from: 0.5, full: 1, gain: 0.3, calm: 0 },
  ];
  /** How bright the wind is in a calm and in a gale, in Hz. */
  private static readonly BRIGHT = { calm: 1400, gale: 9000 };
  /** How much of the wind a tent's walls let through, sat in it: of its loudness and of its
   * brightness. */
  private static readonly WALLS = { gain: 0.45, cutoff: 0.15 };
  /** How fast the beds follow the wind, in seconds. */
  private static readonly SMOOTHING = 0.8;
  /** The gusts: how hard one on its way blows when it's first heard; how many of the wind's own
   * come a minute, for each tenth it blows harder than `from`; how loud one is, in a calm and in
   * a gale; and how far to a side it may come from. */
  private static readonly GUSTS = {
    heard: 0.15,
    perMinute: 0.5,
    from: 0.3,
    calm: 0.25,
    gale: 0.7,
    side: 0.6,
  };

  private readonly loops = new Map<LoopKind, Loop>();
  private blew = 0;

  constructor(
    private readonly player: Player,
    private readonly random: SeededRandom,
  ) {}

  /** The wind `seconds` after the last frame, in the air as it is now. */
  blow(seconds: number, air: AirHeard): void {
    const wind = WindSound.unit(air.wind);
    const walls = WindSound.unit(air.inside);
    const { BRIGHT, WALLS, SMOOTHING, GUSTS } = WindSound;
    const muffled = 1 - (1 - WALLS.gain) * walls;
    const cutoff =
      (BRIGHT.calm + (BRIGHT.gale - BRIGHT.calm) * wind) * (1 - (1 - WALLS.cutoff) * walls);
    for (const bed of WindSound.BEDS) {
      const share = WindSound.ramp(bed.from, bed.full, wind);
      const gain = bed.gain * (bed.calm + (1 - bed.calm) * share) * muffled;
      this.bed(bed.kind, gain)?.set(gain, cutoff, 0, SMOOTHING);
    }
    const blowing = WindSound.unit(air.blowing);
    const coming = blowing >= GUSTS.heard && this.blew < GUSTS.heard;
    this.blew = blowing;
    const often = (GUSTS.perMinute * Math.max(wind - GUSTS.from, 0) * 10) / 60;
    if (coming || this.random.chance(often * Math.max(seconds, 0))) {
      const loud = coming ? 1 : wind;
      this.player.play("gust", {
        gain: (GUSTS.calm + (GUSTS.gale - GUSTS.calm) * loud) * muffled,
        pan: (2 * this.random.fraction() - 1) * GUSTS.side,
        cutoff,
        rate: 0.9 + 0.2 * this.random.fraction(),
        echo: 0,
      });
    }
  }

  /** A bed's loop, started once it's first heard; none before. */
  private bed(kind: LoopKind, gain: number): Loop | null {
    const playing = this.loops.get(kind);
    if (playing !== undefined || gain <= 0) {
      return playing ?? null;
    }
    const started = this.player.loop(kind, true);
    if (started !== null) {
      this.loops.set(kind, started);
    }
    return started;
  }

  /** 0 below `from`, 1 above `full`, and smoothly between. */
  private static ramp(from: number, full: number, value: number): number {
    const share = WindSound.unit((value - from) / Math.max(full - from, 1e-6));
    return share * share * (3 - 2 * share);
  }

  private static unit(value: number): number {
    return Math.min(Math.max(value, 0), 1);
  }
}
