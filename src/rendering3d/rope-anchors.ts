import { Group, Matrix4, Mesh, Quaternion, Vector3 } from "three";
import type { Material } from "three";
import { mergeGeometries } from "three/examples/jsm/utils/BufferGeometryUtils.js";

import type { Point } from "../physics";
import { Palette } from "../rendering/palette";
import { RopeHardware } from "./rope-hardware";
import { RopeStrand } from "./rope-strand";
import { Solid } from "./solid";
import type { Trail } from "./trail";

/** What the anchors read of the slope: the ropes and where each lies, the ground's line, and
 * where the route is bare ice. `SlopePhysics` is one. */
export interface AnchoredSlope {
  readonly ropes: readonly string[];
  rope(id: string): readonly Point[];
  readonly ice: readonly { readonly from: number; readonly to: number }[];
  readonly terrain: {
    nearest(point: Point): { readonly along: number };
    point(along: number): Point;
  };
}

/** A rope's end at an anchor: the rope, its colour, which end, and the way the rope leaves it,
 * in the world. */
interface End {
  readonly rope: string;
  readonly colour: number;
  readonly end: 0 | 1;
  readonly way: Vector3;
}

/** The anchors of a stretch of the route, drawn together: their hardware in one mesh, their
 * knots in another, each shown near enough to be seen. */
interface Stretch {
  readonly hardware: Mesh;
  readonly knots: Mesh | null;
  readonly centre: Vector3;
  readonly radius: number;
}

/**
 * The fixed ropes' anchors (#329), as the Icefall Doctors set them: on snow an aluminium picket
 * driven in at a slant, leaning back from the rope's pull, a third of it out of the snow; on ice,
 * or up a face, an ice screw, only its hanger out. A sling from it holds a screwgate carabiner
 * for each rope tied in there, and each rope is tied in with a figure-8 knot on a bight, its tail
 * out of it: where one rope ends and the next begins, both are tied to the same anchor. They
 * stand still, built once; each rope's end is held at its knot (`knot`).
 */
export class RopeAnchors {
  /** How near two ropes' ends are to share an anchor, in metres. */
  private static readonly SAME = 0.05;
  /** How steep the ground is, as the sine of its angle, where an anchor is an ice screw however
   * much snow there is. */
  private static readonly STEEP = 0.7;
  /** How thick a fixed line is: 9 mm static rope; the knot's is doubled, a little thicker. */
  private static readonly RADIUS = 0.0045;
  /** How long a stretch of the route whose anchors are drawn together is, in metres along the
   * ground; and how near the eye a stretch must come to be drawn: further off, a picket is a
   * pixel or two, lost in the snow, and a knot further than a few strides a speck. */
  private static readonly STRETCH = 40;
  private static readonly SEEN = 60;
  private static readonly KNOTS_SEEN = 25;

  readonly group = new Group();
  /** Where each rope's end is tied, in the world: its knot. */
  private readonly knots = new Map<string, Vector3>();
  private readonly stretches: Stretch[] = [];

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
      for (const [end, tip, next] of [
        [0, shape[0], shape[1]],
        [1, shape.at(-1), shape.at(-2)],
      ] as const) {
        if (tip === undefined || next === undefined) {
          continue;
        }
        const from = trail.place(tip, side);
        const to = trail.place(next, side);
        const way = new Vector3(to.x - from.x, to.y - from.y, to.z - from.z).normalize();
        const tied = { rope: id, colour: colours(id), end, way };
        const shared = anchors.find(
          ({ at }) => Math.hypot(at.x - tip.x, at.y - tip.y) < RopeAnchors.SAME,
        );
        if (shared === undefined) {
          anchors.push({ at: tip, ends: [tied] });
        } else {
          shared.ends.push(tied);
        }
      }
    }
    const stretches = new Map<number, { solid: Solid; knots: RopeStrand[]; spots: Vector3[] }>();
    for (const { at, ends } of anchors) {
      const key = Math.floor(slope.terrain.nearest(at).along / RopeAnchors.STRETCH);
      const stretch = stretches.get(key) ?? { solid: new Solid(), knots: [], spots: [] };
      stretches.set(key, stretch);
      const { solid, knots } = stretch;
      const place = trail.place(at, side);
      const ground = new Vector3(place.x, place.y, place.z);
      const iced = RopeAnchors.iced(slope, at);
      // The ropes' pull, along the ground away from the anchor: it leans back from it.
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
      stretch.spots.push(head);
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
        const lean = new Vector3(0, 1, 0).addScaledVector(pull, -0.75).normalize();
        RopeAnchors.stand(solid, RopeHardware.picket(), head, lean, pull);
      }
      for (const [index, { rope: id, colour, end, way }] of ends.entries()) {
        // A carabiner for each rope, side by side on the sling, its knot hanging in it.
        const across = new Vector3(-way.z, 0, way.x).normalize();
        const offset = (index - (ends.length - 1) / 2) * 0.035;
        const clip = head
          .clone()
          .addScaledVector(across, offset * 0.6)
          .addScaledVector(up, 0.012);
        const hang = way.clone().addScaledVector(up, -0.3).normalize();
        const knot = clip.clone().addScaledVector(hang, 0.085);
        solid.piece(RopeHardware.sling(head, clip), Palette.ANCHOR_SLING);
        RopeAnchors.stand(solid, RopeHardware.carabiner(false), clip, hang.clone().negate(), way);
        knots.push(RopeAnchors.knot(knot, hang, colour, rope));
        // The rope leaves the knot along the way it goes.
        this.knots.set(`${id}:${end}`, knot.clone().addScaledVector(hang, 0.035));
      }
    }
    for (const { solid, knots, spots } of stretches.values()) {
      const hardware = new Mesh(solid.build(), metal);
      hardware.matrixAutoUpdate = false;
      this.group.add(hardware);
      const mesh = new Mesh(mergeGeometries(knots.map((knot) => knot.mesh.geometry)), rope);
      for (const knot of knots) {
        knot.mesh.geometry.dispose();
      }
      mesh.frustumCulled = false;
      mesh.matrixAutoUpdate = false;
      this.group.add(mesh);
      const centre = spots
        .reduce((sum, spot) => sum.add(spot), new Vector3())
        .divideScalar(Math.max(spots.length, 1));
      const radius = Math.max(...spots.map((spot) => spot.distanceTo(centre)), 0) + 0.5;
      this.stretches.push({ hardware, knots: mesh, centre, radius });
    }
  }

  /** The anchors near enough the eye at `eye` shown, and their knots if nearer still. */
  show(eye: Vector3): void {
    for (const { hardware, knots, centre, radius } of this.stretches) {
      const far = eye.distanceTo(centre) - radius;
      hardware.visible = far < RopeAnchors.SEEN;
      if (knots !== null) {
        knots.visible = far < RopeAnchors.KNOTS_SEEN;
      }
    }
  }

  /** How many triangles the anchors shown draw. */
  get triangles(): number {
    let sum = 0;
    for (const { hardware, knots } of this.stretches) {
      for (const mesh of [hardware, knots]) {
        sum += mesh?.visible === true ? (mesh.geometry.index?.count ?? 0) / 3 : 0;
      }
    }
    return sum;
  }

  /** Where the end `end` of the rope `id` is tied, in the world: where it leaves its knot. */
  knot(id: string, end: 0 | 1): Vector3 | null {
    return this.knots.get(`${id}:${end}`) ?? null;
  }

  /** Whether the ground under an anchor is ice, as the route's bare ice and its faces are, and
   * the way out of the ground there. */
  private static iced(slope: AnchoredSlope, at: Point): { ice: boolean; normal: Vector3 } {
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
    solid.merged(piece, RopeHardware.frame(at, up, toward, new Matrix4()));
  }

  /** A rope's end tied into its carabiner at `at`: a figure-8 on a bight hanging along `hang`,
   * its tail out of the other side. */
  private static knot(at: Vector3, hang: Vector3, colour: number, material: Material): RopeStrand {
    const line = RopeHardware.eightKnot(0.05, 30);
    const turn = new Quaternion().setFromUnitVectors(new Vector3(0, 1, 0), hang.clone().negate());
    const points = line.map((point) =>
      new Vector3(point.x, point.y, point.z).applyQuaternion(turn).add(at),
    );
    // The tail, out of the knot and down onto the ground.
    const last = points.at(-1) ?? at;
    points.push(
      last.clone().addScaledVector(hang, -0.04),
      last
        .clone()
        .addScaledVector(hang, -0.08)
        .setY(last.y - 0.03),
    );
    const strand = new RopeStrand(points.length, RopeAnchors.RADIUS * 1.25, colour, material);
    strand.along(points);
    return strand;
  }
}
