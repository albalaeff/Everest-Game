import type { Vector3 } from "three";

import type { Terrain } from "../physics";
import type { ClimberGround } from "./climbers";
import type { FallGround } from "./falling-body";
import type { Trail } from "./trail";
import type { Underfoot } from "./underfoot";

/**
 * The ground a falling body comes down on (#375), as the climbers stand on it: on the trail, the
 * physics' own line, its walls and the floors of its crevasses (`Terrain`), the same across the
 * trail's width as along its middle; off it, the glacier's own ground lifted or lowered from the
 * line's as `ClimberGround.spot` has it where the body is. Snow grips a body sliding on it; ice,
 * a wall's face or the route's bare ice, hardly; stone, hard.
 */
export class FallTerrain implements FallGround {
  /** How hard each kind of ground grips a body sliding on it: friction, cloth on it. */
  static readonly GRIP = { snow: 0.35, ice: 0.12, rock: 0.55 } as const;
  /** How steep ground is a face, gripping as ice does, by its way out of the ground's height. */
  private static readonly FACE = 0.6;
  /** How far round a point the ground is looked at closely, in metres: past this from it, the
   * ground is as far below as the line's height says. */
  private static readonly NEAR = 0.4;

  /** How far the glacier's own ground is above the line's where the body is, and its grip. */
  private lift = 0;
  private gripping: number = FallTerrain.GRIP.snow;
  private readonly at = { x: 0, y: 0 };

  constructor(
    private readonly terrain: Terrain,
    private readonly trail: Trail,
    private ground: ClimberGround | null = null,
    private underfoot: Underfoot | null = null,
  ) {}

  /** The glacier's ground across the trail, and what's underfoot, once the level is built. */
  standOn(ground: ClimberGround, underfoot: Underfoot | null): void {
    this.ground = ground;
    this.underfoot = underfoot;
  }

  /** Before a frame of a body's fall, its middle at `middle` in the world: how far off the line
   * the ground is there, and what it is. */
  around(middle: Vector3): void {
    const x = -middle.z;
    const side = middle.x - this.trail.aside(x);
    const line = { x, y: this.terrain.height(x) };
    this.lift = this.ground === null ? 0 : this.ground.spot(line, side).y - line.y;
    const footing = this.underfoot?.footing(this.terrain.nearest(line).along, side) ?? "snow";
    this.gripping = FallTerrain.GRIP[footing];
  }

  depth(at: Vector3, out: Vector3): number {
    const { terrain } = this;
    const { NEAR } = FallTerrain;
    const x = -at.z;
    const y = at.y - this.lift;
    const height = terrain.height(x);
    if (
      y - height > NEAR &&
      y - terrain.height(x - NEAR) > NEAR &&
      y - terrain.height(x + NEAR) > NEAR
    ) {
      // Well clear of the ground and of any wall beside it.
      out.set(0, 1, 0);
      return y - height;
    }
    this.at.x = x;
    this.at.y = y;
    const nearest = terrain.nearest(this.at);
    const dx = x - nearest.x;
    const dy = y - nearest.y;
    const away = Math.hypot(dx, dy);
    const inside = y < height;
    if (away > 1e-6) {
      // Out of the ground the way from its surface to the point, or back to it from inside.
      const sign = inside ? -1 : 1;
      out.set(0, (sign * dy) / away, (-sign * dx) / away);
    } else {
      this.surfaceOut(nearest.along, out);
    }
    return inside ? -away : away;
  }

  grip(_at: Vector3, out: Vector3): number {
    return out.y < FallTerrain.FACE ? FallTerrain.GRIP.ice : this.gripping;
  }

  /** The way out of the ground at a point of its surface `along` it, square to it: up on the
   * flat, back from a wall's face. */
  private surfaceOut(along: number, out: Vector3): void {
    const before = this.terrain.point(along - 0.01);
    const after = this.terrain.point(along + 0.01);
    const tx = after.x - before.x;
    const ty = after.y - before.y;
    const long = Math.hypot(tx, ty) || 1;
    // The line goes up the valley, towards −z: square to it, out of the ground.
    out.set(0, tx / long, ty / long);
  }
}
