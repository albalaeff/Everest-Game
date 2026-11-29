import { Group, Matrix4, Mesh, Quaternion, Vector3 } from "three";
import type { Material } from "three";

import type { Point } from "../physics";
import { Palette } from "../rendering/palette";
import { RopeHardware } from "./rope-hardware";
import { RopeLine } from "./rope-line";
import { RopeStrand } from "./rope-strand";
import { Solid } from "./solid";
import type { Trail } from "./trail";

/** What the anchors read of the slope: the ropes, where each lies, the ground's line, and where
 * the route is bare ice. `SlopePhysics` is one. */
export interface AnchoredSlope {
  readonly ropes: readonly string[];
  rope(id: string): readonly Point[];
  readonly ice: readonly { readonly from: number; readonly to: number }[];
  readonly terrain: {
    nearest(point: Point): { readonly along: number };
    point(along: number): Point;
  };
}

/** A rope's end at an anchor: the rope, which end, and the way the rope leaves it, in the
 * world. */
interface End {
  readonly rope: string;
  readonly colour: number;
  readonly way: Vector3;
}

/**
 * The fixed ropes' anchors (#329), as the Icefall Doctors set them: on snow an aluminium picket
 * driven in at a slant, leaning away from the rope's pull, its head out of the snow; on ice, or
 * up a face, an ice screw, only its hanger out. A sling from it holds a screwgate carabiner for
 * each rope that's tied in there, and each rope is tied in with a figure-8 knot on a bight, its
 * tail out of it: where one rope ends and the next begins, both are tied to the same anchor. They
 * stand still, built once.
 */
export class RopeAnchors {
  /** How near two ropes' ends are to share an anchor, in metres. */
  private static readonly SAME = 0.05;
  /** How steep the ground is, as the sine of its angle, where an anchor is an ice screw however
   * much snow there is. */
  private static readonly STEEP = 0.7;

  readonly group = new Group();
  /** Each anchor: where it is in the slope's plane, whether it's an ice screw (or a picket), and
   * how many ropes are tied in there. */
  readonly placed: { readonly at: Point; readonly ice: boolean; readonly ropes: number }[] = [];
  /** How many triangles they draw. */
  readonly triangles: number;

  constructor(
    slope: AnchoredSlope,
    trail: Trail,
    side: number,
    colours: (rope: string) => number,
    metal: Material,
    rope: Material,
  ) {
    const anchors: { at: Point; ends: End[] }[] = [];
    for (const id of slope.ropes) {
      const shape = slope.rope(id);
      for (const [end, next] of [
        [shape[0], shape[1]],
        [shape.at(-1), shape.at(-2)],
      ] as const) {
        if (end === undefined || next === undefined) {
          continue;
        }
        const from = trail.place(end, side);
        const to = trail.place(next, side);
        const way = new Vector3(to.x - from.x, to.y - from.y, to.z - from.z).normalize();
        const end3 = { rope: id, colour: colours(id), way };
        const shared = anchors.find(
          ({ at }) => Math.hypot(at.x - end.x, at.y - end.y) < RopeAnchors.SAME,
        );
        if (shared === undefined) {
          anchors.push({ at: end, ends: [end3] });
        } else {
          shared.ends.push(end3);
        }
      }
    }
    const solid = new Solid();
    const knots: RopeStrand[] = [];
    for (const { at, ends } of anchors) {
      const place = trail.place(at, side);
      const ground = new Vector3(place.x, place.y, place.z);
      const iced = this.iced(slope, at);
      this.placed.push({ at, ice: iced.ice, ropes: ends.length });
      // The rope's pull, along the ground away from the anchor, and the anchor leans back from it.
      const pull = new Vector3();
      for (const { way } of ends) {
        pull.add(way);
      }
      pull.y = 0;
      if (pull.lengthSq() < 1e-6) {
        pull.set(0, 0, -1);
      }
      pull.normalize();
      const up = iced.normal;
      const head = ground.clone().addScaledVector(pull, -0.07).addScaledVector(up, 0.1);
      if (iced.ice) {
        // The screw goes in square to the ice, tipped a little down against the pull.
        const into = up.clone().negate().addScaledVector(pull, -0.2).normalize();
        RopeAnchors.stand(
          solid,
          RopeHardware.iceScrew(),
          head.clone().addScaledVector(up, -0.09),
          into.negate(),
          pull,
        );
      } else {
        // The picket leans back from the pull, a third of its length out of the snow.
        const lean = new Vector3(0, 1, 0).addScaledVector(pull, -0.75).normalize();
        RopeAnchors.stand(solid, RopeHardware.picket(), head, lean, pull);
      }
      for (const [index, { colour, way }] of ends.entries()) {
        // A carabiner for each rope, side by side on the sling, its knot hanging in it.
        const across = new Vector3(-way.z, 0, way.x).normalize();
        const offset = (index - (ends.length - 1) / 2) * 0.035;
        const knot = ground
          .clone()
          .addScaledVector(across, offset)
          .addScaledVector(up, 0.035)
          .addScaledVector(way, 0.02);
        const clip = head
          .clone()
          .addScaledVector(across, offset * 0.6)
          .addScaledVector(up, 0.012);
        solid.piece(RopeHardware.sling(head, clip), Palette.ANCHOR_SLING);
        const hang = knot.clone().sub(clip).normalize();
        RopeAnchors.stand(solid, RopeHardware.carabiner(false), clip, hang.clone().negate(), way);
        knots.push(RopeAnchors.knot(knot, way, colour, rope));
      }
    }
    const mesh = new Mesh(solid.build(), metal);
    mesh.matrixAutoUpdate = false;
    this.group.add(mesh, ...knots.map((knot) => knot.mesh));
    const index = mesh.geometry.index;
    this.triangles =
      (index === null ? 0 : index.count / 3) + knots.reduce((sum, knot) => sum + knot.triangles, 0);
  }

  /** Whether the ground under an anchor is ice, as the route's bare ice and its faces are, and
   * the way out of the ground there. */
  private iced(slope: AnchoredSlope, at: Point): { ice: boolean; normal: Vector3 } {
    const { along } = slope.terrain.nearest(at);
    const before = slope.terrain.point(along - 0.25);
    const after = slope.terrain.point(along + 0.25);
    const dx = after.x - before.x;
    const dy = after.y - before.y;
    const length = Math.hypot(dx, dy) || 1;
    // Up the valley is −z in the world: the ground's normal in the plane, turned into it.
    const normal = new Vector3(0, dx / length, dy / length).normalize();
    const bare = slope.ice.some(({ from, to }) => along >= from && along <= to);
    return { ice: bare || Math.abs(dy / length) > RopeAnchors.STEEP, normal };
  }

  /** A piece of hardware made upright in its own frame (its −y down it), stood at `at` with
   * its +y along `up` and its +x as near `toward` as that lets it. */
  private static stand(
    solid: Solid,
    piece: Solid,
    at: Vector3,
    up: Vector3,
    toward: Vector3,
  ): void {
    const y = up.clone().normalize();
    const x = toward.clone().addScaledVector(y, -toward.dot(y));
    if (x.lengthSq() < 1e-8) {
      x.set(1, 0, 0).addScaledVector(y, -y.x);
    }
    x.normalize();
    const z = new Vector3().crossVectors(x, y);
    const place = new Matrix4().makeBasis(x, y, z).setPosition(at);
    solid.merged(piece, place);
  }

  /** A rope's end tied into its carabiner at `at`: a figure-8 on a bight, the rope leaving it
   * along `way`, its tail out the other side. */
  private static knot(at: Vector3, way: Vector3, colour: number, material: Material): RopeStrand {
    const line = RopeHardware.eightKnot(0.05, 14);
    const turn = new Quaternion().setFromUnitVectors(new Vector3(0, 1, 0), way.clone().negate());
    const points = line.map((point) =>
      new Vector3(point.x, point.y, point.z).applyQuaternion(turn).add(at),
    );
    // The tail, out of the knot and back along the ground.
    const last = points.at(-1) ?? at;
    points.push(
      last.clone().addScaledVector(way, -0.05),
      last
        .clone()
        .addScaledVector(way, -0.09)
        .setY(last.y - 0.02),
    );
    const strand = new RopeStrand(points.length, RopeLine.RADIUS * 1.25, colour, material);
    strand.along(points);
    return strand;
  }
}
