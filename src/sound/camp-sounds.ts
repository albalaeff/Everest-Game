import type { AirHeard } from "./air";
import { Earshot } from "./earshot";
import type { LoopKind } from "./takes";
import type { Loop, Player } from "./voices";

/**
 * The camps (#371), from real recordings: a tent's nylon shaking and snapping in the wind, the
 * harder it blows the louder, heard from outside as the player comes up to a tent, from where it
 * stands, and all round them sat in one; and the gas stove's roar beside them while it melts snow
 * or cooks. Asleep, they hear the tent on, a little quieter.
 */
export class CampSounds {
  /** How far a tent's cloth is heard, how near it's as loud as sat in it, and how far the snow
   * takes a third of its brightness; see `Earshot`. */
  private static readonly CLOTH = new Earshot(40, 1.5, 10);
  /** How loud the cloth is in a calm and in a gale, sat in the tent; how much of it is heard
   * asleep. */
  private static readonly FLAP = { calm: 0.03, gale: 0.55, asleep: 0.6 };
  /** How loud the stove roars sat beside it, how bright, and to which side. */
  private static readonly STOVE = { gain: 0.32, cutoff: 12000, pan: 0.3 };
  /** How fast they follow the wind, a tent and the stove, in seconds. */
  private static readonly SMOOTHING = 0.4;

  private readonly loops = new Map<LoopKind, Loop>();

  constructor(private readonly player: Player) {}

  /** The camp's sounds as the air is now. */
  listen(air: AirHeard): void {
    const inside = Math.min(Math.max(air.inside, 0), 1);
    const wind = Math.min(Math.max(air.wind, 0), 1);
    const { FLAP, STOVE, SMOOTHING } = CampSounds;
    const near = air.tent === null ? null : CampSounds.CLOTH.reach({ own: false, ...air.tent });
    const nearness = near?.gain ?? 0;
    // Sat in it, the tent is all round, bright; outside, it's where it stands.
    const inTent = inside >= nearness;
    const flap = (FLAP.calm + (FLAP.gale - FLAP.calm) * wind) * Math.max(inside, nearness);
    this.loop("tent", flap)?.set(
      flap * (air.asleep ? FLAP.asleep : 1),
      inTent ? 18000 : (near?.cutoff ?? 18000),
      inTent ? 0 : (near?.pan ?? 0) * (1 - inside),
      SMOOTHING,
    );
    const roar = air.stove ? STOVE.gain * inside : 0;
    this.loop("stove", roar)?.set(roar, STOVE.cutoff, STOVE.pan, SMOOTHING);
  }

  /** A loop, started once it's first heard; none before. */
  private loop(kind: LoopKind, gain: number): Loop | null {
    const playing = this.loops.get(kind);
    if (playing !== undefined || gain <= 0) {
      return playing ?? null;
    }
    const started = this.player.loop(kind, false);
    if (started !== null) {
      this.loops.set(kind, started);
    }
    return started;
  }
}
