import type { Point } from "../physics";
import type { ClimberId } from "../simulation";
import { FieldNoise } from "./field-noise";
import type { Pad } from "./glacier-shape";
import type { Serac } from "./serac-field";
import type { Spot, Trail } from "./trail";

/** What the footing reads of the glacier: how high its ground is at a point of the world.
 * `GlacierShape` is one. */
export interface FootingGround {
  heightAt(x: number, z: number): number;
}

/** Where the player is held on the route's line, as the footing asks it: on a ladder, a face of
 * ice, the rope or in the air the line is all there is; clipped to a fixed rope, the cowstail's
 * length is as far as they go from it. */
export interface Held {
  readonly onLine: boolean;
  readonly clipped: boolean;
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
 * Where the player stands across the glacier, off the trail or on it (free movement): the
 * physics walks them along the route's line, and this is how far to the right of the trail's
 * middle they've stepped, as far as the ground lets them. Nothing stands in a tower of ice or a
 * tent, nor goes up or down a step steeper than a body climbs on its feet: a wall of ice, a
 * crevasse's lip or the side of the trench the trail walks down in, nor past the valley's walls; clipped to a fixed rope a cowstail's length is all the room there is, and
 * on a ladder, a face, the rope or in the air the line is where they are, so the footing eases
 * back onto it. The trail's own middle is always theirs: there the physics' line is the ground.
 * It's the picture's own, as where the head turns is: no action, replay or room hears it.
 */
export class FreeFooting {
  /** A body's half-width, in metres: nothing comes nearer its middle. */
  static readonly BODY = 0.32;
  /** The trail's middle, in metres to each side, where the physics' line is the ground and
   * nothing is in the way; and how far off it the climber is off the trail. */
  static readonly ON_LINE = 0.6;
  static readonly OFF_TRAIL = 1.2;
  /** How far from the fixed rope a clipped climber goes: a cowstail's length and some slack. */
  static readonly ROPE_REACH = 1.6;
  /** The steepest a step goes up or down on the feet, as a rise over its run: 50°. */
  static readonly STEEPEST = 1.2;
  /** How far across the valley a climber goes at the most: its walls rise past it. */
  static readonly VALLEY = 150;
  /** How far a step is looked at in one, in metres, and how fast the line takes a climber back
   * onto it, in metres a second. */
  private static readonly STRIDE = 0.2;
  private static readonly BACK_ON = 2.5;
  /** The towers are kept in bands this long up the valley, to look at few of them. */
  private static readonly BAND = 10;

  private across = 0;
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

  /** How far to the right of the trail's middle the climber stands, in metres. */
  get side(): number {
    return this.across;
  }

  /** Whether they're off the trail, where the route's walls and ladders aren't theirs. */
  get offTrail(): boolean {
    return Math.abs(this.across) > FreeFooting.OFF_TRAIL;
  }

  /** Where a climber the physics has at `point` stands in the world, `side` metres to the right
   * of the trail: on the glacier's own ground there, as far above or below the line's as it is. */
  spot(point: Point, side = this.across): Spot {
    const on = this.trail.place(point, 0);
    const at = this.trail.place(point, side);
    const share = FieldNoise.smooth(
      FreeFooting.ON_LINE * 0.5,
      FreeFooting.OFF_TRAIL,
      Math.abs(side),
    );
    if (share === 0) {
      return at;
    }
    const lift = this.ground.heightAt(at.x, at.z) - this.ground.heightAt(on.x, on.z);
    return { x: at.x, y: point.y + lift * share, z: at.z };
  }

  /** Steps `metres` to the right, or the left, standing at `point` of the physics' plane, as
   * far as the ground lets them; held on the line, they're eased back onto it instead. */
  step(point: Point, metres: number, held: Held, seconds: number): void {
    if (held.onLine) {
      const back = FreeFooting.BACK_ON * seconds;
      this.across -= Math.sign(this.across) * Math.min(Math.abs(this.across), back);
      return;
    }
    const most = held.clipped ? FreeFooting.ROPE_REACH : FreeFooting.VALLEY;
    if (Math.abs(this.across) > most) {
      // Clipped out past the cowstail's length: the rope draws them in.
      const back = FreeFooting.BACK_ON * seconds;
      this.across = Math.sign(this.across) * Math.max(Math.abs(this.across) - back, most);
    }
    let left = metres;
    while (Math.abs(left) > 1e-9) {
      const stride = Math.sign(left) * Math.min(Math.abs(left), FreeFooting.STRIDE);
      const next = Math.min(Math.max(this.across + stride, -most), most);
      if (next === this.across || !this.clear(point, this.across, point, next)) {
        return;
      }
      this.across = next;
      left -= stride;
    }
  }

  /** Whether a step along the route from `from` to `to` of the physics' plane is clear where the
   * climber stands across it. */
  clearAlong(from: Point, to: Point): boolean {
    return this.clear(from, this.across, to, this.across);
  }

  /** Puts the climber `side` metres to the right of the trail at once, where god mode lands
   * them, if it's ground to stand on; otherwise on the trail. */
  land(point: Point, side: number): void {
    const wanted = Math.min(Math.max(side, -FreeFooting.VALLEY), FreeFooting.VALLEY);
    this.across = this.free(this.spot(point, wanted)) ? wanted : 0;
  }

  /** Whether a step from `side` at `from` to `next` at `to` is one a body takes: the ground
   * there free and no steeper than the feet go. */
  private clear(from: Point, side: number, to: Point, next: number): boolean {
    if (Math.abs(next) <= FreeFooting.ON_LINE) {
      return true;
    }
    const here = this.spot(from, side);
    const there = this.spot(to, next);
    if (!this.free(there)) {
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

/** What the player's footing reads of the physics: the climber, how far along the ground they
 * are, and the ground's line. `SlopePhysics` is one. */
export interface FootedSlope {
  climber(id: ClimberId): {
    readonly x: number;
    readonly y: number;
    readonly ladder: string | null;
    readonly falling: boolean;
    readonly hanging: boolean;
    readonly onIce: boolean;
    readonly lowering: boolean;
    readonly first: string | null;
    readonly second: string | null;
    readonly moving: boolean;
  };
  along(id: ClimberId): number;
  readonly terrain: { point(along: number): Point };
}

/**
 * The player's own footing across the glacier, as the first person's pushes step it: where the
 * physics has them, whether it holds them on the line, and how fast they walk lately, so a step
 * across goes at the pace a step along does. Until the level is built there's only the trail.
 */
export class PlayerFooting {
  /** How fast a step across goes before they've walked the route, in metres a second; how far
   * a step along is looked at ahead; and how long the pace takes to follow the walk, a second. */
  private static readonly WALK = 0.6;
  private static readonly AHEAD = 0.6;
  private static readonly SETTLE = 1.5;
  /** How far in a frame along the ground is a jump, not a walk, in metres. */
  private static readonly JUMP = 2;

  private free: FreeFooting | null = null;
  private walked = PlayerFooting.WALK;
  private last: number | null = null;

  constructor(
    private readonly slope: FootedSlope,
    private readonly player: ClimberId,
  ) {}

  /** The level is built: from now on the glacier's ground is theirs. */
  ready(free: FreeFooting): void {
    this.free = free;
  }

  /** How far to the right of the trail's middle the player stands, in metres. */
  get side(): number {
    return this.free?.side ?? 0;
  }

  /** Where a climber the physics has at `point` stands in the world, where the player stands
   * across the trail. */
  spot(point: Point): Spot | null {
    return this.free?.spot(point) ?? null;
  }

  get onLine(): boolean {
    const view = this.slope.climber(this.player);
    return view.ladder !== null || view.falling || view.hanging || view.onIce || view.lowering;
  }

  get offTrail(): boolean {
    return this.free?.offTrail ?? false;
  }

  get speed(): number {
    return this.walked;
  }

  clearAlong(way: 1 | -1): boolean {
    if (this.free === null) {
      return true;
    }
    const along = this.slope.along(this.player);
    const { terrain } = this.slope;
    return this.free.clearAlong(
      terrain.point(along),
      terrain.point(along + way * PlayerFooting.AHEAD),
    );
  }

  step(metres: number, seconds: number): void {
    const view = this.slope.climber(this.player);
    const along = this.slope.along(this.player);
    if (this.last !== null && seconds > 0) {
      const went = Math.abs(along - this.last);
      if (view.moving && !this.onLine && went < PlayerFooting.JUMP) {
        const share = Math.min(seconds / PlayerFooting.SETTLE, 1);
        this.walked += (went / seconds - this.walked) * share;
      }
    }
    this.last = along;
    this.free?.step(
      { x: view.x, y: view.y },
      metres,
      { onLine: this.onLine, clipped: view.first !== null || view.second !== null },
      seconds,
    );
  }

  /** Puts the player `side` metres to the right of the trail, where god mode lands them. */
  land(side: number): void {
    const view = this.slope.climber(this.player);
    this.free?.land({ x: view.x, y: view.y }, side);
    this.last = null;
  }
}
