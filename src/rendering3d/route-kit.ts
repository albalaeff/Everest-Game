import { Group, Matrix4, Mesh, Vector3 } from "three";
import type { Material } from "three";

import type { LadderCondition, Point, SlopePhysics } from "../physics";
import { BrokenLadder } from "../rendering/broken-ladder";
import { Palette } from "../rendering/palette";
import type { FallBar } from "./falling-body";
import type { FixedLines } from "./fixed-lines";
import { LadderHolds } from "./ladder-holds";
import type { Rungs } from "./ladder-holds";
import { Solid } from "./solid";
import { SunShadows } from "./sun-shadows";
import type { Trail } from "./trail";

/** What the kit reads of the physics' ladders: each one's ends, how it is, which end has torn
 * free of a broken one, and how far it's been hauled back up. */
export type KitLadders = Pick<
  SlopePhysics,
  "ladders" | "ladder" | "ladderCondition" | "ladderTorn" | "ladderRaised"
>;

/** A ladder as the kit lays it: its mesh, and the mesh's matrix as laid; its ends on the middle of
 * its rungs, the way across it, and its length; its rails and rungs as bars, and its middle; and
 * how it has broken, if it has (#375): since when, how far the picture has it hauled back up, and
 * whether it's swung off where it was laid. */
interface KitLadder {
  readonly id: string;
  readonly mesh: Mesh;
  readonly laid: Matrix4;
  readonly ends: readonly [Vector3, Vector3];
  readonly right: Vector3;
  readonly length: number;
  readonly bars: readonly FallBar[];
  readonly middle: Vector3;
  readonly broken: BrokenLadder;
  condition: LadderCondition;
  since: number;
  raised: number;
  swung: boolean;
}

/**
 * What the route is made of, where the physics has it: the fixed ropes (`FixedLines`), anchor to
 * anchor beside the trail, a hand's reach to the right, as a fixed line does, moving as the
 * climbers' gear holds them near the player; and the aluminium ladders, across the crevasses and
 * up the walls, lashed end to end where one isn't long enough. A ladder that breaks swings down
 * into its crevasse from the end that holds, as the 2D picture's does (`BrokenLadder`, #375).
 */
export class RouteKit {
  /** How far apart a ladder's rungs are, how wide it is, and how long each section is. */
  private static readonly RUNGS = LadderHolds.SPACING;
  static readonly WIDTH = 0.36;
  /** How far out from the ground's line a ladder's rungs are, to their middle: the ladder laid
   * off it, and the rails' half-depth. */
  private static readonly RUNG_OUT = 0.055;
  private static readonly SECTION = 2.4;
  /** How thick a rail and a rung are to a body falling against them, in metres from their
   * middles: a rail's half-depth, a rung's tube. */
  private static readonly RAIL = 0.035;
  private static readonly RUNG = 0.014;

  readonly group = new Group();
  /** The ladders alone: they stand still, and throw the ground's shadows; but a broken one, which
   * swings, throws its shadow with the climbers', drawn every frame (`SunShadows`). */
  readonly ladders = new Group();
  /** Each ladder as laid, with its rails and rungs as bars a falling body doesn't go through
   * (#375). */
  private readonly laidOut: KitLadder[] = [];
  /** The picture's seconds, which sway a broken ladder. */
  private elapsed = 0;
  private readonly turn = new Matrix4();
  private readonly pivot = new Matrix4();
  private readonly way = new Vector3();
  private readonly down = new Vector3(0, -1, 0);

  constructor(
    private readonly physics: KitLadders,
    private readonly trail: Trail,
    metal: Material,
    readonly lines: FixedLines,
  ) {
    for (const id of physics.ladders) {
      const [from, to] = physics.ladder(id);
      if (from !== undefined && to !== undefined) {
        const laid = this.ladder(id, from, to, metal);
        this.ladders.add(laid.mesh);
        this.laidOut.push(laid);
      }
    }
    // The anchors stand still too, and throw their shadows with the ladders'.
    this.group.add(this.ladders, lines.group);
  }

  /** A frame, `seconds` after the last, before the ropes' steps: the ropes near `player` move,
   * and a broken ladder swings. Whether a ladder broke, or was laid back, this frame: the
   * ground's shadows are to be drawn again. */
  update(player: Vector3, seconds = 0): boolean {
    this.lines.live(player);
    this.elapsed += seconds;
    let changed = false;
    for (const ladder of this.laidOut) {
      const condition = this.physics.ladderCondition(ladder.id);
      if (condition !== ladder.condition) {
        ladder.since = 0;
        ladder.condition = condition;
      }
      ladder.since += seconds;
      const raised = condition === "broken" ? this.physics.ladderRaised(ladder.id) : 0;
      ladder.raised +=
        (raised - ladder.raised) * Math.min(seconds / BrokenLadder.HANGING.catches, 1);
      changed = this.swing(ladder) || changed;
    }
    return changed;
  }

  /** The rungs of a ladder from one point of the physics' plane to another as a climber on it
   * reaches them (`LadderHolds`), in metres up it from its lower end: a rung every 28 cm from
   * the end it was laid from, as `ladder` draws them; and how far up it, in the same metres, a
   * point of the plane on it is. */
  rungs(from: Point, to: Point, at: Point): Rungs & { readonly up: number } {
    const { RUNGS } = RouteKit;
    const { length } = this.laid(from, to);
    const x = to.x - from.x;
    const y = to.y - from.y;
    const share = Math.min(
      Math.max(((at.x - from.x) * x + (at.y - from.y) * y) / (x * x + y * y || 1), 0),
      1,
    );
    const last = RUNGS / 2 + Math.max(Math.ceil((length - RUNGS / 2) / RUNGS) - 1, 0) * RUNGS;
    return y >= 0
      ? { lowest: RUNGS / 2, highest: last, up: share * length }
      : { lowest: length - last, highest: length - RUNGS / 2, up: (1 - share) * length };
  }

  /** Where a point of a ladder from one point of the physics' plane to another is in the
   * world, `up` metres up it from its lower end, on the middle of its rungs. */
  onLadder(from: Point, to: Point, up: number, into: Vector3): Vector3 {
    const { start, along, out, length } = this.laid(from, to);
    return into
      .copy(start)
      .addScaledVector(out, RouteKit.RUNG_OUT)
      .addScaledVector(along, to.y >= from.y ? up : length - up);
  }

  /** The ladders' rails and rungs within `reach` of `near`, a point of the world, as bars a
   * falling body doesn't go through (#375), into `into`. A broken ladder's aren't: it swings away
   * under the body, too fast for one to land on it, and the physics knows it no more. */
  bars(near: Vector3, reach: number, into: FallBar[]): FallBar[] {
    into.length = 0;
    for (const { bars, middle, length, swung } of this.laidOut) {
      if (!swung && middle.distanceTo(near) <= length / 2 + 0.5 + reach) {
        into.push(...bars);
      }
    }
    return into;
  }

  /** A broken ladder swung down into its crevasse from the end that holds, as far as it has come
   * round, its bars with it (`BrokenLadder`); a whole one laid. Whether it broke or was laid back
   * this frame. */
  private swing(ladder: KitLadder): boolean {
    const { mesh, laid } = ladder;
    const torn = ladder.condition === "broken" ? this.physics.ladderTorn(ladder.id) : null;
    const swung = torn !== null;
    const changed = swung !== ladder.swung;
    ladder.swung = swung;
    if (changed) {
      mesh.layers.set(swung ? SunShadows.CLIMBERS : SunShadows.GROUND);
    }
    if (torn === null) {
      if (changed) {
        mesh.matrix.copy(laid);
        mesh.matrixWorldNeedsUpdate = true;
      }
      return changed;
    }
    // Hanging straight down from the end that holds: turned about the way across it, as far
    // round as takes its free end from where it was laid to below that end.
    const [start, end] = ladder.ends;
    const holds = torn === "start" ? end : start;
    const way = this.way.subVectors(torn === "start" ? start : end, holds).normalize();
    const full = Math.atan2(way.clone().cross(this.down).dot(ladder.right), way.dot(this.down));
    const { round, sway } = ladder.broken.hanging(ladder.since, ladder.raised, this.elapsed);
    const turn = this.turn
      .makeTranslation(holds.x, holds.y, holds.z)
      .multiply(this.pivot.makeRotationAxis(ladder.right, full * round + Math.sign(full) * sway))
      .multiply(this.pivot.makeTranslation(-holds.x, -holds.y, -holds.z));
    mesh.matrix.multiplyMatrices(turn, laid);
    mesh.matrixWorldNeedsUpdate = true;
    return changed;
  }

  /** A ladder from one point of the physics' plane to another as bars, as `ladder` draws it:
   * each rail from end to end, past the ends where it's lashed, and each rung between them. */
  private barsOf(from: Point, to: Point): readonly FallBar[] {
    const { RUNGS, WIDTH, RAIL, RUNG } = RouteKit;
    const { length } = this.laid(from, to);
    const at = (across: number, up: number): Vector3 => this.onRungs(from, to, across, up);
    const bars: FallBar[] = [-1, 1].map((side) => ({
      from: at((side * WIDTH) / 2, -0.25),
      to: at((side * WIDTH) / 2, length + 0.25),
      radius: RAIL,
    }));
    for (let rung = RUNGS / 2; rung < length; rung += RUNGS) {
      bars.push({ from: at(-WIDTH / 2, rung), to: at(WIDTH / 2, rung), radius: RUNG });
    }
    return bars;
  }

  /** A point of a ladder from one point of the physics' plane to another, in the world: so far
   * across it, and so far along it from its `from` end, on the middle of its rungs. */
  private onRungs(from: Point, to: Point, across: number, along: number): Vector3 {
    const laid = this.laid(from, to);
    return laid.start
      .addScaledVector(laid.out, RouteKit.RUNG_OUT)
      .addScaledVector(laid.right, across)
      .addScaledVector(laid.along, along);
  }

  /** A ladder's frame in the world: its `from` end, the way along it, the way out of the
   * ground it's laid on and across it, and its length. */
  private laid(
    from: Point,
    to: Point,
  ): {
    readonly start: Vector3;
    readonly along: Vector3;
    readonly out: Vector3;
    readonly right: Vector3;
    readonly length: number;
  } {
    const a = this.trail.place(from);
    const b = this.trail.place(to);
    const start = new Vector3(a.x, a.y, a.z);
    const along = new Vector3(b.x - a.x, b.y - a.y, b.z - a.z);
    const length = along.length();
    along.normalize();
    const right = new Vector3(1, 0, 0);
    const out = new Vector3().crossVectors(right, along).normalize();
    right.crossVectors(out, along).normalize();
    return { start, along, out, right, length };
  }

  /** A ladder from one point of the physics' plane to another: two rails and a rung every
   * 28 cm, in sections lashed end to end with cord, its ends tied back to stakes. */
  private ladder(id: string, from: Point, to: Point, metal: Material): KitLadder {
    const { RUNGS, WIDTH, SECTION } = RouteKit;
    const { start, along, out, right, length } = this.laid(from, to);
    const solid = new Solid();
    const alloy = Palette.LADDER;
    for (const side of [-1, 1]) {
      solid.box(alloy, {
        at: [(side * WIDTH) / 2, 0.035, length / 2],
        size: [0.028, 0.07, length + 0.5],
      });
    }
    for (let rung = RUNGS / 2; rung < length; rung += RUNGS) {
      solid.tube(
        alloy,
        { at: [0, 0.035, rung], size: [0.028, WIDTH, 0.028], turn: [0, 0, Math.PI / 2] },
        1,
        6,
      );
    }
    for (let joint = SECTION; joint < length - 0.6; joint += SECTION) {
      for (const side of [-1, 1]) {
        solid.box(Palette.LASHING, {
          at: [(side * WIDTH) / 2, 0.035, joint],
          size: [0.05, 0.09, 0.22],
        });
      }
    }
    const condition = this.physics.ladderCondition(id);
    const mesh = new Mesh(solid.build(), metal);
    mesh.matrix
      .makeBasis(right, out, along)
      .setPosition(start.clone().addScaledVector(out, RouteKit.RUNG_OUT - 0.035));
    mesh.matrixAutoUpdate = false;
    const bars = this.barsOf(from, to);
    return {
      id,
      mesh,
      laid: mesh.matrix.clone(),
      ends: [this.onRungs(from, to, 0, 0), this.onRungs(from, to, 0, length)],
      right,
      length,
      bars,
      middle: this.onRungs(from, to, 0, length / 2),
      broken: new BrokenLadder(length),
      condition,
      // A ladder already broken when the climb loads hangs from the first frame.
      since: condition === "broken" ? BrokenLadder.SWING.settle : 0,
      raised: this.physics.ladderRaised(id),
      swung: false,
    };
  }
}
