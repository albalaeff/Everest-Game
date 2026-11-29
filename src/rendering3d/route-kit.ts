import { Group, Mesh, Vector3 } from "three";
import type { Material } from "three";

import type { Point, SlopePhysics } from "../physics";
import { Palette } from "../rendering/palette";
import { OldRopes } from "./old-ropes";
import { RopeAnchors } from "./rope-anchors";
import { RopeLine } from "./rope-line";
import type { RopeHold } from "./rope-line";
import { Solid } from "./solid";
import type { Trail } from "./trail";

/**
 * What the route is made of, where the physics has it: the fixed ropes and the aluminium ladders.
 * Each fixed line (#329) is a static rope beside the trail, a hand's reach to the right as a
 * fixed line runs, drawn by `RopeLine` along the physics' own chain, again each frame while a
 * climber is near enough to move it: through the jumars and carabiners on it where they are,
 * taut under a climber's weight; tied in at each end to a picket or an ice screw
 * (`RopeAnchors`), where the next one begins. Faded lines of past seasons lie half buried beside
 * it (`OldRopes`). The ladders cross the crevasses and stand up the walls, lashed end to end where
 * one isn't long enough.
 */
export class RouteKit {
  /** How far to the right of the trail's centre the fixed line runs, in metres. */
  static readonly ROPE_SIDE = 0.55;
  /** The colours a season's fixed lines come in, most of them the first. */
  private static readonly COLOURS = [
    Palette.ROPE,
    Palette.ROPE,
    0xd2362b,
    0xe2bd2f,
    Palette.ROPE,
    0x3f7fd4,
  ] as const;
  /** How far apart a ladder's rungs are, how wide it is, and how long each section is. */
  private static readonly RUNGS = 0.28;
  private static readonly WIDTH = 0.36;
  private static readonly SECTION = 2.4;
  /** How near the player a rope must be to be drawn again each frame, in metres. */
  private static readonly LIVE = 30;

  readonly group = new Group();
  /** The ladders and the anchors: they stand still, and throw the ground's shadows. */
  readonly ladders = new Group();
  private readonly lines = new Map<string, { line: RopeLine; middle: Vector3; drawn: boolean }>();
  private readonly ground: (x: number) => number;
  /** How many triangles the anchors and the old ropes draw. */
  readonly triangles: number;

  constructor(
    private readonly physics: SlopePhysics,
    private readonly trail: Trail,
    rope: Material,
    metal: Material,
    seed: number,
  ) {
    this.ground = (x) => physics.terrain.height(x);
    for (const [index, id] of physics.ropes.entries()) {
      const shape = physics.rope(id);
      const line = new RopeLine(
        shape.length,
        RouteKit.colour(index),
        rope,
        trail,
        RouteKit.ROPE_SIDE,
      );
      line.shape(shape, [], this.ground, 0, 0);
      const middle = this.middleOf(line);
      this.lines.set(id, { line, middle, drawn: false });
      this.group.add(line.strand.mesh);
    }
    const anchors = new RopeAnchors(
      physics,
      trail,
      RouteKit.ROPE_SIDE,
      (id) => RouteKit.colour(physics.ropes.indexOf(id)),
      metal,
      rope,
    );
    this.ladders.add(anchors.group);
    const old = new OldRopes(physics, trail, RouteKit.ROPE_SIDE, rope, seed);
    this.group.add(old.group);
    this.triangles =
      anchors.triangles +
      old.triangles +
      [...this.lines.values()].reduce((sum, { line }) => sum + line.strand.triangles, 0);
    for (const id of physics.ladders) {
      const [from, to] = physics.ladder(id);
      if (from !== undefined && to !== undefined) {
        this.ladders.add(this.ladder(from, to, metal));
      }
    }
    this.group.add(this.ladders);
  }

  /** A frame: the ropes near `player` follow the physics' chains, through `holds`, each rope's
   * by its id, on a gust of `gust`, 0 to 1, `elapsed` seconds into the picture. */
  update(
    player: Vector3,
    holds: ReadonlyMap<string, readonly RopeHold[]>,
    gust: number,
    elapsed: number,
  ): void {
    for (const [id, rope] of this.lines) {
      const held = holds.get(id) ?? [];
      if (rope.middle.distanceTo(player) < RouteKit.LIVE || held.length > 0) {
        rope.line.shape(this.physics.rope(id), held, this.ground, gust, elapsed);
        rope.middle.copy(this.middleOf(rope.line));
      }
    }
  }

  /** A rope as it's drawn now. */
  line(id: string): RopeLine | undefined {
    return this.lines.get(id)?.line;
  }

  /** Where a point of a rope, in the physics' plane, is in the world, as it lies. */
  onRope(point: Point, into: Vector3): Vector3 {
    const at = this.trail.place(point, RouteKit.ROPE_SIDE);
    return into.set(at.x, at.y + RopeLine.ON_THE_SNOW, at.z);
  }

  /** The colour of the rope that's `index`th in the route. */
  private static colour(index: number): number {
    const { COLOURS } = RouteKit;
    return COLOURS[((index % COLOURS.length) + COLOURS.length) % COLOURS.length] ?? Palette.ROPE;
  }

  private middleOf(line: RopeLine): Vector3 {
    const { drawn, length } = line;
    return (drawn[Math.floor(length / 2)] ?? new Vector3()).clone();
  }

  /** A ladder from one point of the physics' plane to another: two rails and a rung every
   * 28 cm, in sections lashed end to end with cord, its ends tied back to stakes. */
  private ladder(from: Point, to: Point, metal: Material): Mesh {
    const { RUNGS, WIDTH, SECTION } = RouteKit;
    const a = this.trail.place(from);
    const b = this.trail.place(to);
    const start = new Vector3(a.x, a.y, a.z);
    const along = new Vector3(b.x - a.x, b.y - a.y, b.z - a.z);
    const length = along.length();
    along.normalize();
    const right = new Vector3(1, 0, 0);
    const out = new Vector3().crossVectors(right, along).normalize();
    right.crossVectors(out, along).normalize();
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
    mesh.matrix.makeBasis(right, out, along).setPosition(start.addScaledVector(out, 0.02));
    mesh.matrixAutoUpdate = false;
    return mesh;
  }
}
