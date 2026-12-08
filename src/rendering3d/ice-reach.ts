import type { Point } from "../physics";

/** How a pick swung at a point of the physics' plane would bite, as the physics judges it
 * (`SlopePhysics.pickBite`): soundly, poorly, or not at all. */
export type Bite = "sound" | "poor" | null;

/** What the reach reads of the physics: the ground's line by how far along it, and how a pick
 * swung now at a point of it would bite. */
export interface ReachedIce {
  point(along: number): Point;
  bite(at: Point): Bite;
}

/** A face of ice, by its ends along the ground: its foot and its top, the lip. */
export interface ReachedFace {
  readonly foot: number;
  readonly top: number;
}

/** Where a pick goes into a face, and how it bites there. */
export interface Reached {
  readonly at: Point;
  readonly along: number;
  readonly bite: "sound" | "poor";
  /** Whether it's planted over the face's lip, into the ground at its top. */
  readonly over: boolean;
}

/**
 * How high up a face of ice a climber's pick goes, by how far up they look (#372): no aim at a
 * point, as on a climb in a film. Looking down at the ice, the pick goes in as low as their arm
 * swings it; looking at the ice in front of them, higher; looking up it, as high as it bites
 * soundly, which is over the face's lip once the lip is that near, and over a band of brittle ice
 * where one is in reach; craned right up, at full stretch, where it bites poorly. Where a pick
 * bites at all, and how, is the physics' to say (`ReachedIce.bite`): the reach finds the band it
 * says a pick bites in, a couple of centimetres at a time up the face from the feet, and picks
 * the place in it the look asks for. Pure: the picture asks it as often as it likes.
 */
export class IceReach {
  /** How far the look is tipped, in radians, where the pick goes as low as it bites; where it
   * goes as high as it bites soundly, and up to where it stays there; and where it goes at full
   * stretch. */
  static readonly LOOK = { low: -0.35, sound: 0.3, over: 0.8, stretch: 1.1 };
  /** How high over the feet the face is looked over for where a pick bites, in metres: from
   * below a lock-off to past full stretch; and in steps of how much. */
  private static readonly FROM = 1;
  private static readonly TO = 2.6;
  private static readonly STEP = 0.02;
  /** How far past a face's lip a pick is planted to top out over it, along the ground. */
  static readonly OVER_LIP = 0.3;

  constructor(private readonly ice: ReachedIce) {}

  /**
   * Where a pick goes into `face` for a climber whose feet are `feet` high, looking `pitch` up
   * from level, and how it bites: none where it bites nowhere in their reach.
   */
  spot(face: ReachedFace, feet: number, pitch: number): Reached | null {
    const { ice } = this;
    const foot = ice.point(face.foot);
    const lip = ice.point(face.top);
    const rises = lip.y >= foot.y;
    const bottom = Math.min(foot.y, lip.y);
    const topY = Math.max(foot.y, lip.y);
    // Up the face from the feet, where a pick bites at all and where soundly.
    const tried: Reached[] = [];
    const steps = Math.round((IceReach.TO - IceReach.FROM) / IceReach.STEP);
    for (let step = 0; step <= steps; step += 1) {
      const height = feet + IceReach.FROM + step * IceReach.STEP;
      if (height < bottom || height > topY) {
        continue;
      }
      const along = this.alongAt(face, height);
      const at = ice.point(along);
      const bite = ice.bite(at);
      if (bite !== null) {
        tried.push({ at, along, bite, over: false });
      }
    }
    // Over the lip, into the ground at the top, where that's in reach.
    const way = Math.sign(face.top - face.foot) || 1;
    const pastLip = face.top + way * IceReach.OVER_LIP;
    const overAt = ice.point(pastLip);
    const overBite = rises ? ice.bite(overAt) : null;
    const lowest = tried[0];
    const highest = tried.at(-1);
    const sound = tried.filter(({ bite }) => bite === "sound").at(-1);
    if (lowest === undefined || highest === undefined) {
      return overBite === null ? null : { at: overAt, along: pastLip, bite: overBite, over: true };
    }
    // Over the lip once its sound reach comes up to the lip, or it's craned up for.
    const reachesLip = (sound ?? highest).at.y >= topY - 2 * IceReach.STEP;
    const { LOOK } = IceReach;
    if (overBite !== null && reachesLip && pitch >= LOOK.sound) {
      return { at: overAt, along: pastLip, bite: overBite, over: true };
    }
    const best = sound ?? highest;
    const wanted =
      pitch <= LOOK.low
        ? lowest.at.y
        : pitch < LOOK.sound
          ? IceReach.between(lowest.at.y, best.at.y, (pitch - LOOK.low) / (LOOK.sound - LOOK.low))
          : pitch <= LOOK.over
            ? best.at.y
            : IceReach.between(
                best.at.y,
                highest.at.y,
                (pitch - LOOK.over) / (LOOK.stretch - LOOK.over),
              );
    let chosen = lowest;
    for (const one of tried) {
      if (Math.abs(one.at.y - wanted) < Math.abs(chosen.at.y - wanted)) {
        chosen = one;
      }
    }
    return chosen;
  }

  /** How far along the ground `face` is `height` high: its line rises, or falls, the whole way
   * from its foot to its top. */
  private alongAt(face: ReachedFace, height: number): number {
    const { ice } = this;
    let low = Math.min(face.foot, face.top);
    let high = Math.max(face.foot, face.top);
    const upwards = ice.point(high).y >= ice.point(low).y;
    for (let halving = 0; halving < 40; halving += 1) {
      const middle = (low + high) / 2;
      const below = ice.point(middle).y < height;
      if (below === upwards) {
        low = middle;
      } else {
        high = middle;
      }
    }
    return (low + high) / 2;
  }

  /** From `from` to `to`, `share` of the way, the share kept within 0 and 1. */
  private static between(from: number, to: number, share: number): number {
    return from + (to - from) * Math.min(Math.max(share, 0), 1);
  }
}
