import { CampSigns } from "../rendering/camp-signs";
import type { TentSizes } from "../rendering/camp-signs";
import type { Spot } from "./trail";

/** A point of a tent's surface by where it is on it: `along` metres in from the door's end, and
 * `share` of the way out from the middle line to the ground on its right, −1 on its left. */
export interface OnFly {
  readonly along: number;
  readonly share: number;
}

/**
 * An expedition dome's shape in its own frame (#314), the 2D picture's tent in three dimensions:
 * `x` across to the right as one looks in at its door, `y` up from the ground, and `z` out of the
 * door, so a point `along` metres in from the door's end is at `z = −along`. Along its middle
 * line the fly is the 2D side view's own profile (`CampSigns.profile`), from the stake at the
 * vestibule's point over the room to the stake behind the tail; across, it comes down to the
 * ground as a dome's walls do, round at the top and steep at the foot. The floor is the knowledge
 * base's, 2.64 m by 2.16 m, and the fly stands a little out past it; the front vestibule narrows
 * to its stake as its ground, 1 m², has it, and the one behind to its own. The inner tent is a
 * dome of its own over the room's floor, as high inside as the knowledge base says, under the
 * fly. Pure: the same tent on every device and in a test.
 */
export class TentForm {
  /** How far out past the inner tent's walls the fly comes to the ground, in metres. */
  private static readonly OVERHANG = 0.06;
  /** How a dome's walls come down across it: round at the top and steep at the foot, the cloth
   * between the poles' arches falling away as a dome's panels do. */
  private static readonly WALL = { power: 1.9, round: 0.7 };
  /** How much of the room's corners its plan cuts off, a geodesic dome's six sides, as a share
   * of its half-width, and from how far out along its length. */
  private static readonly CORNERS = { cut: 0.2, from: 0.55 };
  /** How the vestibules widen from their stakes to the room: a little fuller than straight. */
  private static readonly APSE = 0.8;
  /** How the inner tent's ends come down to its floor: steep, as a dome's inner walls stand, so
   * there's room to sit in front of the door. */
  private static readonly ENDS = { power: 4, round: 0.35 };

  readonly length: number;
  readonly width: number;
  readonly vestibule: number;
  readonly tail: number;
  /** How high the inner tent is at its peak, and the fly over it. */
  readonly height: number;
  readonly tall: number;
  /** From the vestibule's stake to the tail's, along the ground. */
  readonly span: number;
  private readonly profile: readonly (readonly [number, number])[];

  constructor(sizes: TentSizes) {
    this.length = sizes.length;
    this.width = sizes.width;
    this.vestibule = sizes.vestibule;
    this.tail = sizes.tail;
    this.height = sizes.height;
    this.profile = CampSigns.profile(sizes);
    this.tall = Math.max(...this.profile.map(([, up]) => up));
    this.span = sizes.vestibule + sizes.length + sizes.tail;
  }

  /** Where the room's floor begins and ends along the tent. */
  get room(): { readonly from: number; readonly to: number } {
    return { from: this.vestibule, to: this.vestibule + this.length };
  }

  /** How high the fly's crest is over the tent's middle line, `along` metres in. */
  crest(along: number): number {
    const { profile } = this;
    for (let index = 1; index < profile.length; index += 1) {
      const [fromAlong, fromUp] = profile[index - 1] ?? [0, 0];
      const [toAlong, toUp] = profile[index] ?? [0, 0];
      if (along <= toAlong) {
        const share = toAlong === fromAlong ? 0 : (along - fromAlong) / (toAlong - fromAlong);
        return Math.max(fromUp + (toUp - fromUp) * Math.min(Math.max(share, 0), 1), 0);
      }
    }
    return 0;
  }

  /** How far out to each side of the middle line the fly comes to the ground, `along` in: the
   * room's half-width, its corners cut, and the vestibules narrowing to their stakes. */
  reach(along: number): number {
    const { vestibule, tail } = this;
    const { from, to } = this.room;
    if (along <= 0 || along >= this.span) {
      return 0;
    }
    const corner = this.half(from) + TentForm.OVERHANG;
    if (along < from) {
      return corner * Math.pow(along / vestibule, TentForm.APSE);
    }
    if (along > to) {
      return corner * Math.pow(1 - (along - to) / tail, TentForm.APSE);
    }
    return this.half(along) + TentForm.OVERHANG;
  }

  /** Half the room's floor's width `along` in: all of it in the middle, less toward its ends,
   * where its corners are cut. */
  half(along: number): number {
    const { from, to } = this.room;
    const middle = (from + to) / 2;
    const off = Math.min(Math.abs(along - middle) / ((to - from) / 2), 1);
    const { cut, from: start } = TentForm.CORNERS;
    const share = Math.max(off - start, 0) / (1 - start);
    return (this.width / 2) * (1 - cut * share * share);
  }

  /** A point of the fly. */
  fly({ along, share }: OnFly): Spot {
    const out = Math.min(Math.abs(share), 1);
    return {
      x: Math.sign(share) * out * this.reach(along),
      y: this.crest(along) * TentForm.wall(out, TentForm.WALL),
      z: -along,
    };
  }

  /** The way out of the fly at a point, a unit long: worked out from its neighbours, and
   * turned away from the tent's middle. */
  flyNormal(at: OnFly): Spot {
    const step = 0.004;
    const ahead = this.fly({ along: at.along + step, share: at.share });
    const behind = this.fly({ along: at.along - step, share: at.share });
    const right = this.fly({ along: at.along, share: Math.min(at.share + step, 1) });
    const left = this.fly({ along: at.along, share: Math.max(at.share - step, -1) });
    const middle = { x: 0, y: this.tall * 0.3, z: -this.span / 2 };
    return TentForm.outward(this.fly(at), middle, ahead, behind, right, left);
  }

  /** How high the fly is over a point of the ground in its frame: nought outside it. */
  flyOver(x: number, z: number): number {
    const along = -z;
    const reach = this.reach(along);
    if (reach <= 0 || Math.abs(x) >= reach) {
      return 0;
    }
    return this.crest(along) * TentForm.wall(Math.abs(x) / reach, TentForm.WALL);
  }

  /** A point of the inner tent: a dome over the room's floor, `height` at its peak, its ends
   * coming down to the floor at the room's ends and its sides to the floor's edges. */
  inner({ along, share }: OnFly): Spot {
    const out = Math.min(Math.abs(share), 1);
    return {
      x: Math.sign(share) * out * this.half(along),
      y: this.innerCrest(along) * TentForm.wall(out, TentForm.WALL),
      z: -along,
    };
  }

  /** How high the inner tent is over its middle line, `along` in: nought past the room. */
  innerCrest(along: number): number {
    const { from, to } = this.room;
    if (along <= from || along >= to) {
      return 0;
    }
    const middle = (from + to) / 2;
    const off = Math.abs(along - middle) / ((to - from) / 2);
    return this.height * TentForm.wall(off, TentForm.ENDS);
  }

  /** How high the inner tent's roof is over a point of its floor: nought outside the room. */
  innerOver(x: number, z: number): number {
    const half = this.half(-z);
    if (Math.abs(x) >= half) {
      return 0;
    }
    return this.innerCrest(-z) * TentForm.wall(Math.abs(x) / half, TentForm.WALL);
  }

  /** The ground the fly covers, in square metres, worked out from its reach: the room's floor
   * and the two vestibules round it. */
  get covered(): number {
    const steps = 400;
    let area = 0;
    for (let step = 0; step < steps; step += 1) {
      const along = ((step + 0.5) / steps) * this.span;
      area += (2 * this.reach(along) * this.span) / steps;
    }
    return area;
  }

  /** How high a dome's wall stands `share` of the way out from its middle, as a share of its
   * crest. */
  private static wall(share: number, { power, round }: { power: number; round: number }): number {
    return Math.pow(Math.max(1 - Math.pow(Math.min(share, 1), power), 0), round);
  }

  /** The unit way out of a surface at `point`, from four points round it, turned away from
   * `middle`. */
  private static outward(
    point: Spot,
    middle: Spot,
    ahead: Spot,
    behind: Spot,
    right: Spot,
    left: Spot,
  ): Spot {
    const ax = ahead.x - behind.x;
    const ay = ahead.y - behind.y;
    const az = ahead.z - behind.z;
    const bx = right.x - left.x;
    const by = right.y - left.y;
    const bz = right.z - left.z;
    let x = ay * bz - az * by;
    let y = az * bx - ax * bz;
    let z = ax * by - ay * bx;
    const size = Math.hypot(x, y, z);
    if (size < 1e-9) {
      return { x: 0, y: 1, z: 0 };
    }
    const away = x * (point.x - middle.x) + y * (point.y - middle.y) + z * (point.z - middle.z);
    const sign = away < 0 ? -1 : 1;
    x = (sign * x) / size;
    y = (sign * y) / size;
    z = (sign * z) / size;
    return { x, y, z };
  }
}
