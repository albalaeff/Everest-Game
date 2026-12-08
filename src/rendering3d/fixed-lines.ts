import { Group, Vector3 } from "three";
import type { Material } from "three";

import { SlopePhysics } from "../physics";
import type { Pair, Point } from "../physics";
import { Palette } from "../rendering/palette";
import { RopeAnchors } from "./rope-anchors";
import { RopeGround } from "./rope-ground";
import type { AnchoredSlope } from "./rope-anchors";
import { RopeStrand } from "./rope-strand";
import type { RopeWorld } from "./rope-world";
import type { SoftRope } from "./soft-rope";
import type { Spot, Trail } from "./trail";

/** What the fixed lines read of the slope: the ropes, where each lies and how long it is, the
 * ground's line and where it's bare ice. `SlopePhysics` is one. */
export interface LinedSlope extends AnchoredSlope {
  ropeLength(id: string): number;
  readonly terrain: AnchoredSlope["terrain"] & { readonly points: readonly Pair[] };
}

/** A fixed line in the picture: the physics' rope and its rope in the ropes' world, drawn. */
interface Line {
  readonly id: string;
  readonly rope: SoftRope;
  readonly strand: RopeStrand;
  /** How long the physics' rope is. */
  readonly length: number;
  /** How far along the physics' chain each of the rope's points lay as it came to rest, in its
   * links from its first point, never less than the point's before: where a point of the chain
   * is along the rope, and back (`param`, `reference`). */
  along: Float64Array;
  /** Its anchors, in the world, and which is the higher. */
  readonly from: Vector3;
  readonly to: Vector3;
  readonly upper: 0 | 1;
  /** How finely it was last drawn (`FixedLines.DRAWN`), or not at all (−1), and whether it lay
   * still as it was. */
  fineness: number;
  drawnAsleep: boolean;
}

/**
 * The route's fixed lines in 3D (#329): each the physics' rope, anchor to anchor beside the
 * trail, a hand's reach to its right, as a rope of its own in the ropes' world (`SoftRope`), as
 * long as the physics' rope is and laid where it lies. Each lies on the snow and the ice under it
 * (the ground beside the trail is the physics' line there, `GlacierShape`), sags across a
 * crevasse and down a face, and moves as the climbers' gear holds it, near the player; far off
 * it lies still where it was last. Its ends are tied into its anchors (`RopeAnchors`). Each is
 * drawn as a 9 mm static rope (`RopeStrand`), smooth through its points.
 */
export class FixedLines {
  /** How far to the right of the trail's centre the fixed line runs, in metres: where the
   * physics has it, a cowstail's reach from those clipped to it (#338). */
  static readonly SIDE = SlopePhysics.ROPE_SIDE;
  /** A fixed line: 9 mm static rope, 65 g a metre; its points, how far apart, in metres: as far
   * as a jumar is long, which holds the rope straight through it, and few enough that a rope's
   * touches on the snow are cheap to work out. */
  static readonly RADIUS = 0.0045;
  private static readonly KILOS = 0.065;
  private static readonly SPACING = 0.24;
  /** How fast a bend springs back, in hertz: not at all, but by its weight, as a static line's
   * stiffness is little next to a metre of it, and it goes over an edge as it lies; and how fast
   * the air slows it, a second. */
  private static readonly BEND = 0;
  private static readonly DAMPING = 1;
  /** How near the player a rope must be for its physics to run, in metres. */
  private static readonly LIVE = 30;
  /** How long the ropes are let fall and lie still before the climb's first frame, in seconds. */
  private static readonly SETTLING = 2.5;
  /** How far a device on a rope looks along it for the rope nearest where the physics has it,
   * each frame, in metres. */
  private static readonly LOOK = 0.35;
  /** How far apart the points of a line are, in metres, as it's laid; how far aside of it its
   * slack is laid in waves on the snow, about, and how deep it sags across a crevasse, as a share
   * of the span, for as much slack again; how far over the ground a rope is in the air, in
   * metres, and how steep the ground it lies on may be, as its way out's upward share; and over
   * how much of it the waves give way to a sag. */
  private static readonly LAYING = 0.05;
  /** How many times a line going into the ground is lifted out of it, each time nearer it. */
  private static readonly LIFTS = 8;
  /** How much longer than the line it's laid along a rope is, at the least: a line pulled tight
   * still gives this much, and goes over a lip without being stretched across it. */
  private static readonly TAUT = 1.02;
  private static readonly ASIDE = 0.4;
  private static readonly SAG = 0.2;
  private static readonly FREE = 0.3;
  private static readonly LYING = 0.5;
  private static readonly EASING = 0.3;
  /** How finely a rope is drawn, by how far it is from the eye, in metres: near, smooth through
   * its points, three drawn points to the piece between two; further, a drawn point to each of
   * its own; far, every other one; and past the last, where a 9 mm rope is nothing, not at all. */
  private static readonly DRAWN = [
    { within: 25, pieces: 3 },
    { within: 70, pieces: 1 },
    { within: 120, pieces: 0.5 },
  ] as const;
  /** The ropes' colours, in turn: the Icefall's lines are of every colour, the orange most. */
  private static readonly COLOURS = [
    Palette.ROPE,
    Palette.ROPE,
    0xd2362b,
    0xe2bd2f,
    Palette.ROPE,
    0x3f7fd4,
  ];

  readonly group = new Group();
  private readonly anchors: RopeAnchors;
  private readonly lines = new Map<string, Line>();
  private readonly drawn: Vector3[] = [];
  private readonly scratch = new Vector3();

  constructor(
    private readonly slope: LinedSlope,
    private readonly trail: Trail,
    world: RopeWorld,
    material: Material,
    metal: Material,
  ) {
    const colour = (id: string): number =>
      FixedLines.COLOURS[slope.ropes.indexOf(id) % FixedLines.COLOURS.length] ?? Palette.ROPE;
    const anchors = new RopeAnchors(slope, trail, FixedLines.SIDE, colour, metal, material);
    this.anchors = anchors;
    this.group.add(anchors.group);
    // The ropes lie on the route's own line, carried across the trail, as the ground beside it is.
    const ground = new RopeGround(slope.terrain.points);
    world.ground(ground);
    for (const id of slope.ropes) {
      const shape = slope.rope(id);
      const length = slope.ropeLength(id);
      const placed = shape.map((point) => this.placed(point));
      const first = anchors.knot(id, 0) ?? placed[0];
      const last = anchors.knot(id, 1) ?? placed.at(-1);
      if (first === undefined || last === undefined) {
        continue;
      }
      // Laid along the physics' line, but over the ground where its chain cuts through it, as
      // over a lip: so the rope's as long as the way it really goes.
      const laid = FixedLines.overGround([first, ...placed.slice(1, -1), last], ground);
      // As much longer than the line it's laid along as the physics' rope is than its chain: the
      // physics' chain runs straight from anchor to anchor, its slack in its links; the picture's
      // lies slack, laid in waves on the snow (`waved`).
      const scale = FixedLines.measure(placed) / Math.max(FixedLines.flat(shape), 1e-6);
      const long = Math.max(length * scale, FixedLines.measure(laid) * FixedLines.TAUT);
      const rope = world.rope({
        laid: FixedLines.waved(laid, long, slope.ropes.indexOf(id), ground),
        length: long,
        spacing: FixedLines.SPACING,
        kilos: FixedLines.KILOS,
        radius: FixedLines.RADIUS + 0.0005,
        bend: FixedLines.BEND,
        damping: FixedLines.DAMPING,
        held: [true, true],
        touches: true,
      });
      const strand = new RopeStrand(
        (rope.count - 1) * FixedLines.DRAWN[0].pieces + 1,
        FixedLines.RADIUS,
        colour(id),
        material,
      );
      this.group.add(strand.mesh);
      const from = new Vector3(first.x, first.y, first.z);
      const to = new Vector3(last.x, last.y, last.z);
      const line: Line = {
        id,
        rope,
        strand,
        length,
        along: new Float64Array(rope.count),
        from,
        to,
        upper: to.y > from.y ? 1 : 0,
        fineness: -1,
        drawnAsleep: false,
      };
      this.lines.set(id, line);
    }
    // The ropes fall from where they were laid and lie on the snow, sag across the crevasses and
    // hang down the faces, still, before the climb's first frame.
    world.rest(FixedLines.SETTLING);
    for (const line of this.lines.values()) {
      line.along = FixedLines.mapped(line.rope, slope.rope(line.id));
    }
  }

  /** The rope `id` in the ropes' world, or none. */
  rope(id: string): SoftRope | null {
    return this.lines.get(id)?.rope ?? null;
  }

  /** Which end of the rope `id` is the higher: 0 its first, 1 its last. */
  upper(id: string): 0 | 1 {
    return this.lines.get(id)?.upper ?? 1;
  }

  /**
   * Where a device the physics has at `point` on the rope `id` is along the picture's rope, in
   * metres from its first end: where the rope lies nearest it, looking a little either side of
   * `near` (where it was last), or along the whole rope for a device just clipped to it. The
   * picture's rope lies slack where the physics' runs straight, so the device rides it where it
   * actually lies, beside the climber.
   */
  along(id: string, point: Point, near: number | null): number {
    const line = this.lines.get(id);
    if (line === undefined) {
      return 0;
    }
    const spot = this.placed(point);
    if (near === null) {
      return line.rope.nearest(spot);
    }
    const { LOOK } = FixedLines;
    return line.rope.nearest(spot, near - LOOK, near + LOOK);
  }

  /** Where a point of the rope `id` in the physics' plane is along the picture's rope, in metres
   * from its first end: where the picture's rope lay as far along the physics' chain, as it came
   * to rest. It goes along the picture's rope as smoothly as the point goes along the chain. */
  param(id: string, point: Point): number {
    const line = this.lines.get(id);
    if (line === undefined) {
      return 0;
    }
    const found = FixedLines.onChain(this.slope.rope(id), point.x, point.y);
    const { along, rope } = line;
    // The first of the rope's points as far along the chain, or further, and the one before.
    let low = 0;
    let high = along.length - 1;
    if (found <= (along[0] ?? 0)) {
      return 0;
    }
    if (found >= (along[high] ?? 0)) {
      return rope.length;
    }
    while (high - low > 1) {
      const middle = (low + high) >> 1;
      if ((along[middle] ?? 0) < found) {
        low = middle;
      } else {
        high = middle;
      }
    }
    const from = along[low] ?? 0;
    const span = (along[high] ?? from) - from;
    const share = span > 1e-9 ? (found - from) / span : 0;
    return (low + share) * rope.spacing;
  }

  /** Where the physics has the rope `id` `param` metres along the picture's, in the world: the
   * line it lies along on its own, or taut to a climber it holds. */
  reference(id: string, param: number, into: Vector3): Vector3 {
    const line = this.lines.get(id);
    const shape = this.slope.rope(id);
    if (line === undefined || shape.length < 2) {
      return into.set(0, 0, 0);
    }
    const links = shape.length - 1;
    const { along, rope } = line;
    const on = Math.min(Math.max(param / rope.spacing, 0), rope.count - 1);
    const point = Math.min(Math.floor(on), rope.count - 2);
    const lying =
      (along[point] ?? 0) + ((along[point + 1] ?? 0) - (along[point] ?? 0)) * (on - point);
    const at = Math.min(Math.max(lying, 0), links);
    const index = Math.min(Math.floor(at), links - 1);
    const share = at - index;
    const a = shape[index] ?? { x: 0, y: 0 };
    const b = shape[index + 1] ?? a;
    const spot = this.placed({ x: a.x + (b.x - a.x) * share, y: a.y + (b.y - a.y) * share });
    return into.set(spot.x, spot.y, spot.z);
  }

  /** The anchor at an end of the rope `id`, in the world. */
  anchor(id: string, end: 0 | 1): Vector3 | null {
    const line = this.lines.get(id);
    return line === undefined ? null : end === 0 ? line.from : line.to;
  }

  /** A frame, after the climbers have held the ropes: which ropes' physics runs, those near
   * the player at `player`. */
  live(player: Vector3): void {
    for (const line of this.lines.values()) {
      const near = FixedLines.distance(player, line.from, line.to, this.scratch) < FixedLines.LIVE;
      line.rope.live = near;
    }
  }

  /** After the ropes' steps: each rope where it is, as finely as it's near the eye at `eye`;
   * one lying still as it was drawn, not again. The anchors near enough to be seen with them. */
  draw(eye: Vector3): void {
    const { DRAWN } = FixedLines;
    for (const line of this.lines.values()) {
      const { rope, strand } = line;
      const far = FixedLines.distance(eye, line.from, line.to, this.scratch);
      const fineness = DRAWN.findIndex(({ within }) => far < within);
      strand.mesh.visible = fineness >= 0;
      const asleep = rope.asleep;
      if (fineness < 0 || (asleep && line.drawnAsleep && fineness === line.fineness)) {
        continue;
      }
      const pieces = DRAWN[fineness]?.pieces ?? 1;
      const count =
        pieces >= 1
          ? RopeStrand.smoothed(rope.points, rope.count, pieces, this.drawn, rope.bentAt)
          : RopeStrand.thinned(rope.points, rope.count, Math.round(1 / pieces), this.drawn);
      strand.along(this.drawn, count);
      line.fineness = fineness;
      line.drawnAsleep = asleep;
    }
    this.anchors.show(eye);
  }

  /** How many triangles the ropes and their anchors draw now. */
  get triangles(): number {
    let sum = this.anchors.triangles;
    for (const { strand } of this.lines.values()) {
      sum += strand.mesh.visible ? strand.triangles : 0;
    }
    return sum;
  }

  /** How far along the physics' chain `shape` its point nearest (`x`, `y`) of the physics' plane
   * is, in its links from its first point. */
  private static onChain(shape: readonly Point[], x: number, y: number): number {
    const links = Math.max(shape.length - 1, 1);
    let best = Infinity;
    let found = 0;
    for (let index = 0; index < links; index += 1) {
      const a = shape[index];
      const b = shape[index + 1];
      if (a === undefined || b === undefined) {
        continue;
      }
      const dx = b.x - a.x;
      const dy = b.y - a.y;
      const long = dx * dx + dy * dy;
      const share =
        long < 1e-12 ? 0 : Math.min(Math.max(((x - a.x) * dx + (y - a.y) * dy) / long, 0), 1);
      const far = (a.x + dx * share - x) ** 2 + (a.y + dy * share - y) ** 2;
      if (far < best) {
        best = far;
        found = index + share;
      }
    }
    return found;
  }

  /** How far along the physics' chain `shape` each point of `rope` lies, in its links, as the
   * physics' plane has it (a point `z` of the world is `−z` up the route), never less than the
   * point's before. */
  private static mapped(rope: SoftRope, shape: readonly Point[]): Float64Array {
    const along = new Float64Array(rope.count);
    let most = 0;
    for (let point = 0; point < rope.count; point += 1) {
      const found = FixedLines.onChain(
        shape,
        -(rope.points[3 * point + 2] ?? 0),
        rope.points[3 * point + 1] ?? 0,
      );
      most = Math.max(most, found);
      along[point] = most;
    }
    return along;
  }

  /** A point of the physics' plane where a rope lies on the snow, in the world. */
  private placed(point: Point): Spot {
    const at = this.trail.place(point, FixedLines.SIDE);
    return { x: at.x, y: at.y + FixedLines.RADIUS, z: at.z };
  }

  /**
   * A rope's line to lay it along, `length` long, before it settles: along `laid`, the physics'
   * line from knot to knot, with its slack where a slack rope's lies. Where the line lies on
   * snow or ice no steeper than a ramp, swung from side to side in waves, as a slack rope lies on
   * the snow, each wave no further aside than `ASIDE`, no two alike, as the `seed`th rope was
   * laid; over a crevasse, sagging into it, the deeper the wider it is; up a face, straight, as
   * it hangs. Laid so, its points are as far apart as the rope's, so none of its length is
   * pushed together to wrinkle it, and it's laid near where it comes to rest.
   */
  private static waved(
    laid: readonly Spot[],
    length: number,
    seed: number,
    ground: RopeGround,
  ): Spot[] {
    const base = FixedLines.dense(laid, FixedLines.LAYING);
    const flat = FixedLines.measure(base);
    if (length <= flat * 1.0005) {
      return base;
    }
    const along: number[] = [0];
    for (let index = 1; index < base.length; index += 1) {
      const a = base[index - 1];
      const b = base[index];
      const piece =
        a === undefined || b === undefined ? 0 : Math.hypot(b.x - a.x, b.y - a.y, b.z - a.z);
      along.push((along[index - 1] ?? 0) + piece);
    }
    // Which of it lies on the ground, gentle enough to lie on, and which is in the air: each
    // point's own, then eased over a few of them either side, so the waves and the sags meet
    // smoothly.
    const out = new Vector3();
    const on = base.map((point) => {
      const above = ground.above(point.y, point.z, out);
      return above < FixedLines.FREE && out.y > FixedLines.LYING ? 1 : 0;
    });
    const free = base.map((point) =>
      ground.above(point.y, point.z, out) < FixedLines.FREE ? 0 : 1,
    );
    const reach = Math.round(FixedLines.EASING / FixedLines.LAYING);
    const eased = (marks: readonly number[]): number[] =>
      marks.map((_, index) => {
        let sum = 0;
        let count = 0;
        for (let other = index - reach; other <= index + reach; other += 1) {
          const mark = marks[other];
          if (mark !== undefined) {
            sum += mark;
            count += 1;
          }
        }
        return count > 0 ? sum / count : 0;
      });
    const lying = eased(on);
    const hanging = eased(free);
    // Each run in the air: where it starts and ends along the line.
    const runs: { from: number; to: number }[] = [];
    for (const [index, mark] of free.entries()) {
      const at = along[index] ?? 0;
      const last = runs.at(-1);
      if (mark === 1 && last !== undefined && (free[index - 1] ?? 0) === 1) {
        last.to = at;
      } else if (mark === 1) {
        runs.push({ from: at, to: at });
      }
    }
    const lain = lying.reduce((sum, share) => sum + share, 0) * FixedLines.LAYING;
    // As many half waves as keep each within `ASIDE` of the line: a half wave of height h over
    // a length l is about π²h²/4l longer than it.
    const waves = Math.max(
      Math.ceil(
        ((2 / Math.PI) * Math.sqrt(Math.max(lain, 1) * (length - flat))) / FixedLines.ASIDE,
      ),
      1,
    );
    // Waves of uneven length and height: the share along the rope warped, and the height
    // swelling and falling along it, each the same at its ends.
    const turn = seed * 2.39996;
    const slack = (height: number): Spot[] =>
      base.map((point, index) => {
        const at = along[index] ?? 0;
        const share = at / flat;
        const warped = share + 0.07 * Math.sin(2 * Math.PI * share) * Math.cos(turn);
        const swell = 0.7 + 0.3 * Math.sin(3 * Math.PI * share + turn);
        const aside =
          height *
          FixedLines.ASIDE *
          swell *
          Math.sin(Math.PI * waves * warped) *
          (lying[index] ?? 0);
        const run = runs.find(({ from, to }) => at >= from && at <= to);
        const span = run === undefined ? 0 : run.to - run.from;
        const sag =
          run === undefined || span <= 0
            ? 0
            : height * FixedLines.SAG * span * Math.sin((Math.PI * (at - run.from)) / span);
        return {
          x: point.x + aside,
          y: point.y - sag * (hanging[index] ?? 0),
          z: point.z,
        };
      });
    // How much slack in each, found by halving: the line through it all as long as the rope.
    let low = 0;
    let high = 1;
    while (FixedLines.measure(slack(high)) < length && high < 64) {
      high *= 2;
    }
    for (let pass = 0; pass < 40; pass += 1) {
      const middle = (low + high) / 2;
      if (FixedLines.measure(slack(middle)) < length) {
        low = middle;
      } else {
        high = middle;
      }
    }
    return slack((low + high) / 2);
  }

  /**
   * A line of the world laid over the ground where it goes into it, as a rope laid on it lies:
   * each of its points in the ground lifted out onto it, the way out nearest it, and again for
   * the points between them, a few times over, so where it went through a lip it now goes over
   * it. Its ends stay where they are, tied to their anchors.
   */
  private static overGround(line: readonly Spot[], ground: RopeGround): Spot[] {
    const out = new Vector3();
    let laid: Spot[] = FixedLines.dense(line, FixedLines.LAYING);
    for (let pass = 0; pass < FixedLines.LIFTS; pass += 1) {
      const last = laid.length - 1;
      laid = laid.map((point, index) => {
        const above = ground.above(point.y, point.z, out);
        if (index === 0 || index === last || above >= FixedLines.RADIUS) {
          return point;
        }
        const lift = FixedLines.RADIUS - above;
        return { x: point.x, y: point.y + out.y * lift, z: point.z + out.z * lift };
      });
      laid = FixedLines.dense(laid, FixedLines.LAYING);
    }
    return laid;
  }

  /** A line of the world with points added between its own, none more than `step` apart. */
  private static dense(line: readonly Spot[], step: number): Spot[] {
    const points: Spot[] = [];
    for (let index = 1; index < line.length; index += 1) {
      const a = line[index - 1];
      const b = line[index];
      if (a === undefined || b === undefined) {
        continue;
      }
      const pieces = Math.max(Math.ceil(Math.hypot(b.x - a.x, b.y - a.y, b.z - a.z) / step), 1);
      for (let piece = 0; piece < pieces; piece += 1) {
        const share = piece / pieces;
        points.push({
          x: a.x + (b.x - a.x) * share,
          y: a.y + (b.y - a.y) * share,
          z: a.z + (b.z - a.z) * share,
        });
      }
    }
    const end = line.at(-1);
    if (end !== undefined) {
      points.push(end);
    }
    return points;
  }

  /** How long a line of the world is. */
  private static measure(points: readonly Spot[]): number {
    let sum = 0;
    for (let index = 1; index < points.length; index += 1) {
      const a = points[index - 1];
      const b = points[index];
      if (a !== undefined && b !== undefined) {
        sum += Math.hypot(b.x - a.x, b.y - a.y, b.z - a.z);
      }
    }
    return sum;
  }

  /** How long a line of the physics' plane is. */
  private static flat(points: readonly Point[]): number {
    let sum = 0;
    for (let index = 1; index < points.length; index += 1) {
      const a = points[index - 1];
      const b = points[index];
      if (a !== undefined && b !== undefined) {
        sum += Math.hypot(b.x - a.x, b.y - a.y);
      }
    }
    return sum;
  }

  /** How far a point is from the straight line between two others. */
  private static distance(point: Vector3, from: Vector3, to: Vector3, scratch: Vector3): number {
    scratch.copy(to).sub(from);
    const long = scratch.lengthSq();
    const share =
      long < 1e-12 ? 0 : Math.min(Math.max(scratch.dot(point.clone().sub(from)) / long, 0), 1);
    return scratch.multiplyScalar(share).add(from).distanceTo(point);
  }
}
