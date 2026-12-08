import { SlopePhysics } from "../physics";
import type { Point } from "../physics";
import type { ClimberId } from "../simulation";
import { FieldNoise } from "./field-noise";
import type { Pad } from "./glacier-shape";
import type { Serac } from "./serac-field";
import type { Spot, Trail } from "./trail";

/** What the footing reads of the glacier: how high its ground is drawn at a point of the world,
 * −∞ where none is. `DrawnGround` is one. */
export interface FootingGround {
  heightAt(x: number, z: number): number;
}

/** A tower of ice or a tent's pitch as a block in the way: its middle, how far it reaches each
 * way from it, and how it's turned about the vertical. */
interface Block {
  readonly x: number;
  readonly z: number;
  readonly half: number;
  readonly deep: number;
  readonly turn: number;
}

/**
 * The glacier's ground across the trail, as a body walks it (free movement, #338): where a climber
 * the physics has at a point of the route's line, so many metres to the right of the trail's
 * middle, stands in the world, on the glacier's own ground there; and how far a walk across goes
 * before something's in the way. Nothing stands in a tower of ice or a tent, nor goes up or down
 * a step steeper than a body climbs on its feet: a wall of ice, a crevasse's lip or the side of
 * the trench the trail walks down in, nor past the valley's walls. The trail's own middle is
 * always clear: there the physics' line is the ground. Where a climber stands across the glacier
 * is the physics' (`ClimberView.side`): this is what the player's game reads of the ground to
 * tell it how far the way is clear (`Across.to`), until the ground's shape is the physics' too.
 */
export class FreeFooting {
  /** A body's half-width, in metres: nothing comes nearer its middle. */
  static readonly BODY = 0.32;
  /** The trail's middle, in metres to each side, where the physics' line is the ground and
   * nothing is in the way. */
  static readonly ON_LINE = 0.6;
  /** The steepest a step goes up or down on the feet, as a rise over its run: 50°. */
  static readonly STEEPEST = 1.2;
  /** How far a step is looked at in one, in metres. */
  private static readonly STRIDE = 0.2;
  /** The towers are kept in bands this long up the valley, to look at few of them. */
  private static readonly BAND = 10;

  private readonly bands = new Map<number, Block[]>();

  constructor(
    private readonly trail: Trail,
    private readonly ground: FootingGround,
    seracs: readonly Serac[],
    pads: readonly Pad[],
  ) {
    const blocks: Block[] = [
      // A tower's shape is cut from its block and worn: most of it is inside.
      ...seracs.map(({ x, z, width, depth, turn }) => ({
        x,
        z,
        half: width * 0.45,
        deep: depth * 0.45,
        turn,
      })),
      ...pads.map(({ x, z, long, wide, heading }) => ({
        x,
        z,
        half: wide,
        deep: long,
        turn: heading,
      })),
    ];
    for (const block of blocks) {
      const reach = Math.hypot(block.half, block.deep) + FreeFooting.BODY;
      const first = Math.floor((-block.z - reach) / FreeFooting.BAND);
      const last = Math.floor((-block.z + reach) / FreeFooting.BAND);
      for (let band = first; band <= last; band += 1) {
        const kept = this.bands.get(band) ?? [];
        kept.push(block);
        this.bands.set(band, kept);
      }
    }
  }

  /** Where a climber the physics has at `point` stands in the world, `side` metres to the right
   * of the trail: on the ground as it's drawn there, where the eyes see it, from the line's
   * height on the trail's middle to the drawn ground's at its edge. Not the glacier's shape's
   * own height: beside a wall of the route that was up to 2.5 m under the drawn ice, and the
   * eyes looked out from inside it. */
  spot(point: Point, side: number): Spot {
    const at = this.trail.place(point, side);
    const share = FieldNoise.smooth(FreeFooting.ON_LINE * 0.5, SlopePhysics.TRAIL, Math.abs(side));
    if (share === 0) {
      return at;
    }
    const ground = this.ground.heightAt(at.x, at.z);
    if (!Number.isFinite(ground)) {
      return at;
    }
    return { x: at.x, y: point.y + (ground - point.y) * share, z: at.z };
  }

  /** How far a walk across the glacier `way`, to the right (1) or the left (−1), goes from `side`
   * metres to the right of the trail at `point` before something's in the way, looking no
   * further than `horizon` metres on: the side it stops at, never past the valley's walls. One
   * who stands in a tower already, as a jump put them, walks out of it. */
  reach(point: Point, side: number, way: 1 | -1, horizon: number): number {
    const { VALLEY } = SlopePhysics;
    const most = Math.min(Math.max(side + way * horizon, -VALLEY), VALLEY);
    const stuck = !this.free(this.spot(point, side));
    let here = side;
    let at = this.spot(point, here);
    while ((most - here) * way > 1e-9) {
      const next =
        way > 0
          ? Math.min(here + FreeFooting.STRIDE, most)
          : Math.max(here - FreeFooting.STRIDE, most);
      const there = this.spot(point, next);
      if (Math.abs(next) > FreeFooting.ON_LINE && !this.takes(at, there, stuck)) {
        return here;
      }
      here = next;
      at = there;
    }
    return here;
  }

  /** Whether a step along the route from `from` to `to` of the physics' plane is clear `side`
   * metres to the right of the trail. */
  clearAlong(from: Point, to: Point, side: number): boolean {
    return this.clear(from, side, to, side);
  }

  /** Whether a step from `side` at `from` to `next` at `to` is one a body takes: the ground
   * there free and no steeper than the feet go. */
  private clear(from: Point, side: number, to: Point, next: number): boolean {
    if (Math.abs(next) <= FreeFooting.ON_LINE) {
      return true;
    }
    return this.takes(this.spot(from, side), this.spot(to, next), false);
  }

  /** Whether a body steps from `here` to `there` of the world: no tower or tent there, unless it
   * stands in one already (`stuck`), and no steeper than the feet go. */
  private takes(here: Spot, there: Spot, stuck: boolean): boolean {
    if (!stuck && !this.free(there)) {
      return false;
    }
    const run = Math.hypot(there.x - here.x, there.z - here.z);
    const rise = Math.abs(there.y - here.y);
    return rise <= FreeFooting.STEEPEST * run;
  }

  /** Whether a body stands at a point of the world: no tower or tent in it. */
  private free(at: Spot): boolean {
    const band = this.bands.get(Math.floor(-at.z / FreeFooting.BAND)) ?? [];
    return !band.some((block) => FreeFooting.inside(block, at));
  }

  /** Whether a point comes within a body's half-width of a block, turned as it is. */
  private static inside({ x, z, half, deep, turn }: Block, at: Spot): boolean {
    const dx = at.x - x;
    const dz = at.z - z;
    const cos = Math.cos(turn);
    const sin = Math.sin(turn);
    const across = dx * cos - dz * sin;
    const along = dx * sin + dz * cos;
    return Math.abs(across) < half + FreeFooting.BODY && Math.abs(along) < deep + FreeFooting.BODY;
  }
}

/** What the player's footing reads of the physics: the climber, where they stand across the
 * glacier among it, how far along the ground they are, and the ground's line. `SlopePhysics` is
 * one. */
export interface FootedSlope {
  climber(id: ClimberId): {
    readonly x: number;
    readonly y: number;
    readonly ladder: string | null;
    readonly falling: boolean;
    readonly hanging: boolean;
    readonly onIce: boolean;
    readonly lowering: boolean;
    readonly side: number;
    readonly onTrail: boolean;
  };
  along(id: ClimberId): number;
  readonly terrain: { point(along: number): Point };
}

/**
 * The player's footing across the glacier, as the first person's pushes read it (#338): where
 * the physics has them across it, whether it holds them on the route's line, and how far the
 * glacier's ground lets them walk on from there, along the route and across it. Until the level
 * is built there's only the trail.
 */
export class PlayerFooting {
  /** How far a step along is looked at ahead, and a walk across, in metres. */
  private static readonly AHEAD = 0.6;
  private static readonly HORIZON = 4;

  private free: FreeFooting | null = null;

  constructor(
    private readonly slope: FootedSlope,
    private readonly player: ClimberId,
  ) {}

  /** The level is built: from now on the glacier's ground is theirs. */
  ready(free: FreeFooting): void {
    this.free = free;
  }

  /** How far to the right of the trail's middle the player stands, in metres: the physics'. */
  get side(): number {
    return this.slope.climber(this.player).side;
  }

  /** Held on the route's line: on a ladder, a face, the rope or in the air. */
  get onLine(): boolean {
    const view = this.slope.climber(this.player);
    return view.ladder !== null || view.falling || view.hanging || view.onIce || view.lowering;
  }

  /** Off the trail, where the route's walls and ladders aren't theirs. */
  get offTrail(): boolean {
    return !this.slope.climber(this.player).onTrail;
  }

  /** Whether a step along the route `way` is clear where they stand across it. */
  clearAlong(way: 1 | -1): boolean {
    if (this.free === null) {
      return true;
    }
    const along = this.slope.along(this.player);
    const { terrain } = this.slope;
    return this.free.clearAlong(
      terrain.point(along),
      terrain.point(along + way * PlayerFooting.AHEAD),
      this.side,
    );
  }

  /** How far to the right of the trail's middle a walk across `way` takes them before
   * something's in the way, a few metres on at the most: where they stand, before the level is
   * built. */
  reach(way: 1 | -1): number {
    const view = this.slope.climber(this.player);
    return (
      this.free?.reach({ x: view.x, y: view.y }, view.side, way, PlayerFooting.HORIZON) ?? view.side
    );
  }
}
