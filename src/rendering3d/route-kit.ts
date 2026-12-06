import { Group, Mesh, Vector3 } from "three";
import type { Material } from "three";

import type { Point, SlopePhysics } from "../physics";
import { Palette } from "../rendering/palette";
import type { FixedLines } from "./fixed-lines";
import { LadderHolds } from "./ladder-holds";
import type { Rungs } from "./ladder-holds";
import { Solid } from "./solid";
import type { Trail } from "./trail";

/**
 * What the route is made of, where the physics has it: the fixed ropes (`FixedLines`), anchor to
 * anchor beside the trail, a hand's reach to the right, as a fixed line does, moving as the
 * climbers' gear holds them near the player; and the aluminium ladders, across the crevasses and
 * up the walls, lashed end to end where one isn't long enough.
 */
export class RouteKit {
  /** How far apart a ladder's rungs are, how wide it is, and how long each section is. */
  private static readonly RUNGS = LadderHolds.SPACING;
  static readonly WIDTH = 0.36;
  /** How far out from the ground's line a ladder's rungs are, to their middle: the ladder laid
   * off it, and the rails' half-depth. */
  private static readonly RUNG_OUT = 0.055;
  private static readonly SECTION = 2.4;

  readonly group = new Group();
  /** The ladders alone: they stand still, and throw the ground's shadows. */
  readonly ladders = new Group();

  constructor(
    physics: SlopePhysics,
    private readonly trail: Trail,
    metal: Material,
    readonly lines: FixedLines,
  ) {
    for (const id of physics.ladders) {
      const [from, to] = physics.ladder(id);
      if (from !== undefined && to !== undefined) {
        this.ladders.add(this.ladder(from, to, metal));
      }
    }
    // The anchors stand still too, and throw their shadows with the ladders'.
    this.group.add(this.ladders, lines.group);
  }

  /** A frame, before the ropes' steps: the ropes near `player` move. */
  update(player: Vector3): void {
    this.lines.live(player);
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
  private ladder(from: Point, to: Point, metal: Material): Mesh {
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
    const mesh = new Mesh(solid.build(), metal);
    mesh.matrix
      .makeBasis(right, out, along)
      .setPosition(start.addScaledVector(out, RouteKit.RUNG_OUT - 0.035));
    mesh.matrixAutoUpdate = false;
    return mesh;
  }
}
