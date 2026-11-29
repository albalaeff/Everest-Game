/** Where a rope is held, as `RopeSides` reads it: the point of the slope's plane it's drawn at,
 * how far to the side of the trail that is, the share of a climber's weight it bears, 0 to 1,
 * and whether hands pull the rope tight from it both ways. */
export interface SideHold {
  readonly x: number;
  readonly y: number;
  readonly side: number;
  readonly load: number;
  readonly pulled: boolean;
}

/**
 * How far to the side of the trail each point of a rope is drawn (#329). The physics and the 2D
 * picture lay a rope in the slope's plane (`RopeCurve`); the 3D picture runs it beside the
 * trail, `anchor` metres to the right, where its anchors are. Where a hand or a cowstail's
 * carabiner holds it, it runs to them where they are: out from its line to their side, back and
 * on with them less and less, over the same length the 2D rope is lifted by a jumar
 * (`RopeCurve.LIFT_METRES`), to nothing at an anchor or the next hold; and where it bears a
 * climber's weight toward an anchor or a hold above them, straight to it, its side changing
 * evenly all the way. Pure: it fills an array it's given.
 */
export class RopeSides {
  /** How far along the rope a hold draws it to its side, back and on. */
  static readonly REACH_METRES = 2.5;
  /** How far above a hold what it pulls toward is to be for the rope to be all taut to it, in
   * metres: as `RopeCurve` has it. */
  private static readonly BEAR_METRES = 0.4;

  private along = new Float64Array(0);
  private readonly holds: { at: number; y: number; side: number; load: number; pulled: boolean }[] =
    [];

  /** The side of each of the curve's `count` points, `xs` and `ys` in the slope's plane, into
   * `sides`: `anchor` at its ends, and out to each hold. */
  fill(
    xs: ArrayLike<number>,
    ys: ArrayLike<number>,
    count: number,
    anchor: number,
    held: readonly SideHold[],
    sides: Float64Array,
  ): void {
    if (this.along.length < count) {
      this.along = new Float64Array(count);
    }
    const { along, holds } = this;
    let total = 0;
    for (let index = 0; index < count; index += 1) {
      if (index > 0) {
        total += Math.hypot(
          (xs[index] ?? 0) - (xs[index - 1] ?? 0),
          (ys[index] ?? 0) - (ys[index - 1] ?? 0),
        );
      }
      along[index] = total;
      sides[index] = anchor;
    }
    holds.length = 0;
    for (const hold of held) {
      let nearest = 0;
      let best = Infinity;
      for (let index = 0; index < count; index += 1) {
        const far = Math.hypot((xs[index] ?? 0) - hold.x, (ys[index] ?? 0) - hold.y);
        if (far < best) {
          best = far;
          nearest = index;
        }
      }
      holds.push({
        at: along[nearest] ?? 0,
        y: hold.y,
        side: hold.side,
        load: Math.min(Math.max(hold.load, 0), 1),
        pulled: hold.pulled,
      });
    }
    holds.sort((one, other) => one.at - other.at);
    const firstY = ys[0] ?? 0;
    const lastY = ys[count - 1] ?? 0;
    for (const [index, hold] of holds.entries()) {
      const before = holds[index - 1];
      const after = holds[index + 1];
      const back = { at: before?.at ?? 0, y: before?.y ?? firstY };
      const on = { at: after?.at ?? total, y: after?.y ?? lastY };
      const backTaut = RopeSides.taut(hold, back.y);
      const onTaut = RopeSides.taut(hold, on.y);
      const backGap = hold.at - back.at;
      const onGap = on.at - hold.at;
      const backReach =
        Math.min(RopeSides.REACH_METRES, backGap) * (1 - backTaut) + backGap * backTaut;
      const onReach = Math.min(RopeSides.REACH_METRES, onGap) * (1 - onTaut) + onGap * onTaut;
      const out = hold.side - anchor;
      for (let point = 0; point < count; point += 1) {
        const away = (along[point] ?? 0) - hold.at;
        const reach = away < 0 ? backReach : onReach;
        const taut = away < 0 ? backTaut : onTaut;
        const share = reach > 1e-9 ? Math.abs(away) / reach : away === 0 ? 0 : 1;
        if (share >= 1) {
          continue;
        }
        const weight = (1 - share) * taut + ((1 + Math.cos(Math.PI * share)) / 2) * (1 - taut);
        sides[point] = (sides[point] ?? anchor) + out * weight;
      }
    }
  }

  /** How taut the rope is from a hold to what's next along it at height `toward`: as far as the
   * weight it bears, all of it up to a point `BEAR_METRES` above, or both ways if pulled. */
  private static taut(hold: { y: number; load: number; pulled: boolean }, toward: number): number {
    if (hold.pulled) {
      return hold.load;
    }
    const rise = Math.min(Math.max((toward - hold.y) / RopeSides.BEAR_METRES, 0), 1);
    return hold.load * rise * rise * (3 - 2 * rise);
  }
}
