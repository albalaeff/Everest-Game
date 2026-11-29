import type { Point } from "../physics";

/** What the aim reads of the ground: the physics' line, by how far along it. `Terrain` is one. */
export interface AimedGround {
  readonly length: number;
  point(along: number): Point;
  /** How far along the ground the next corner the way `way` points is, or its end. */
  cornerAhead(along: number, way: 1 | -1): number;
}

/** Where a look meets the ground: the point of the physics' line, how far along it, and how far
 * from the eyes, in metres. */
export interface Gazed {
  readonly x: number;
  readonly y: number;
  readonly along: number;
  readonly distance: number;
}

/**
 * Where the climber's eyes meet the ground in front of them (#344): where the tool their hand
 * swings goes. The physics knows the ground as a line in a plane, and the 3D picture bends that
 * plane into the trail by sliding each point of it sideways (`Trail.place`): a point of the world
 * is as far up the valley as its `-z`, the plane's `x`, and as high as its `y`, whatever it is
 * to the side. So a look cast from the eyes meets the ground where its shadow on the plane, the
 * same ray with its sideways part left out, meets the line, within the trodden trail's width,
 * where the ground is the line to the millimetre. Pure: the picture asks it as often as it likes.
 */
export class IceAim {
  /** How far from the eyes a look is followed, in metres: past an arm's reach with a tool. */
  static readonly REACH = 2.6;
  /** How far of the line, along it, is looked over behind the climber and ahead of them: the
   * tallest face of ice ahead, and the ground they stand on. */
  private static readonly BEHIND = 4;
  private static readonly AHEAD = 10;
  private static readonly EXACT = 1e-12;

  constructor(
    private readonly ground: AimedGround,
    /** How far from the eyes a look is followed, in metres. */
    private readonly reach: number = IceAim.REACH,
  ) {}

  /**
   * The first point where a look meets the line, near the climber `near` metres along it: from
   * the eyes `eye`, a point of the plane, along `look`, the look's direction in the world with its
   * sideways part left out (its `-z` and its `y`, from a direction one metre long), within reach.
   * None where the look meets nothing so near.
   */
  gaze(near: number, eye: Point, look: Point): Gazed | null {
    const { ground, reach } = this;
    const from = Math.max(near - IceAim.BEHIND, 0);
    const to = Math.min(near + IceAim.AHEAD, ground.length);
    let best: Gazed | null = null;
    let along = from;
    let start = ground.point(along);
    while (along < to) {
      const next = Math.min(ground.cornerAhead(along, 1), to);
      if (next <= along) {
        break;
      }
      const end = ground.point(next);
      const hit = IceAim.cross(eye, look, start, end);
      if (hit !== null && hit.t <= reach && (best === null || hit.t < best.distance)) {
        best = {
          x: start.x + (end.x - start.x) * hit.s,
          y: start.y + (end.y - start.y) * hit.s,
          along: along + (next - along) * hit.s,
          distance: hit.t,
        };
      }
      along = next;
      start = end;
    }
    return best;
  }

  /** Whether a look from `eye` along `look` goes over `lip`, the top of a face, within reach:
   * from below, where the flat beyond it can't be seen, the pick is swung over it. */
  over(eye: Point, look: Point, lip: Point): boolean {
    const across = lip.x - eye.x;
    if (Math.abs(look.x) < IceAim.EXACT || across / look.x < 0) {
      return false;
    }
    const t = across / look.x;
    return t <= this.reach && eye.y + t * look.y >= lip.y;
  }

  /** Where the ray from `eye` along `look` crosses the segment from `start` to `end`: how far
   * along the ray, `t`, and the share of the segment, `s`; none where it misses or runs beside. */
  private static cross(
    eye: Point,
    look: Point,
    start: Point,
    end: Point,
  ): { readonly t: number; readonly s: number } | null {
    const ex = end.x - start.x;
    const ey = end.y - start.y;
    const across = look.x * ey - look.y * ex;
    if (Math.abs(across) < IceAim.EXACT) {
      return null;
    }
    const ax = start.x - eye.x;
    const ay = start.y - eye.y;
    const t = (ax * ey - ay * ex) / across;
    const s = (ax * look.y - ay * look.x) / across;
    return t >= 0 && s >= 0 && s <= 1 ? { t, s } : null;
  }
}
