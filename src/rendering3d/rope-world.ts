import { Vector3 } from "three";
import type * as Rapier from "@dimforge/rapier3d-compat";

import type { RopeGround } from "./rope-ground";
import { SoftRope } from "./soft-rope";
import type { RopeEngine, RopeMake } from "./soft-rope";

/**
 * The ropes' physics in the 3D picture (#329): Rapier's (`@dimforge/rapier3d-compat`), a world of
 * its own that holds the fixed lines and the climbers' cowstails (`SoftRope`), and the ground
 * they lie on (`RopeGround`), the route's snow and ice; it steps them in the picture's own time,
 * as the frames go: no faster than the screen draws, at most two steps a frame, so a slow frame
 * doesn't snowball. Rapier loads with the 3D picture, its engine inlined in its own module; where
 * it doesn't, the world is still, and its ropes lie where they were laid and go through what holds
 * them (`SoftRope`). It keeps nothing of the game's: the climbers and the physics' ropes say
 * where things are, and it only says how the ropes hang.
 */
export class RopeWorld {
  /** A step's length, in seconds, at the longest; and the most steps a frame takes. */
  private static readonly STEP = 1 / 60;
  private static readonly MOST_STEPS = 2;
  /** How long a frame can be and still be stepped through, in seconds: past it, the ropes go
   * on from where they were, as after a pause. */
  private static readonly LONGEST_FRAME = 0.1;
  /** How many times over Rapier works a step out, each a share of it: once, so each point's
   * way after it is as far as it went in it, and a rope's touches after it (`SoftRope.touch`),
   * taking their way into each point's, take as much as they moved it. */
  private static readonly SUBSTEPS = 1;
  /** Gravity, in metres a second a second. */
  private static readonly GRAVITY = -9.81;
  /** How much of its way a rope coming to rest keeps from one step to the next: so slowed it
   * slides and falls to where it lies, and doesn't swing past it. */
  private static readonly RESTING = 0.88;
  /** How much the wind on a rope may change, 0 to 1, before ropes lying still are woken by it. */
  private static readonly WAKING_GUST = 0.15;

  private readonly ropes: SoftRope[] = [];
  private floor: RopeGround | null = null;
  private clock = 0;
  private woken = 0;

  private constructor(
    private readonly engine: RopeEngine | null,
    private readonly world: Rapier.World | null,
  ) {}

  /** A world for the ropes, once Rapier has loaded; a still one where it can't. */
  static async open(): Promise<RopeWorld> {
    try {
      const engine = await import("@dimforge/rapier3d-compat");
      await engine.init();
      const world = new engine.World({ x: 0, y: RopeWorld.GRAVITY, z: 0 });
      world.numSolverIterations = RopeWorld.SUBSTEPS;
      return new RopeWorld(engine, world);
    } catch (error: unknown) {
      console.warn("3D: the ropes' physics didn't load: they lie still", error);
      return RopeWorld.still();
    }
  }

  /** A world without Rapier: its ropes lie where they're laid and go through what holds them. */
  static still(): RopeWorld {
    return new RopeWorld(null, null);
  }

  /** Whether the ropes move by Rapier's physics, or lie still. */
  get moving(): boolean {
    return this.world !== null;
  }

  /** A rope made as `make` says, in this world. */
  rope(make: RopeMake): SoftRope {
    const { engine, world } = this;
    const rope = new SoftRope(
      make,
      engine === null || world === null ? null : SoftRope.body(engine, world, make),
    );
    this.ropes.push(rope);
    return rope;
  }

  /** The ground the ropes lie on: the route's line, carried across the trail (`RopeGround`). */
  ground(ground: RopeGround): void {
    this.floor = ground;
  }

  /** Lets every rope fall from where it was laid and come to lie still, `seconds` of steps on
   * no wind, slowed each step as if through water, so it settles where it lies rather than swing
   * past it: before the climb's first frame, so it starts with the ropes lying as they lie. */
  rest(seconds: number): void {
    const calm = new Vector3();
    for (const rope of this.ropes) {
      rope.prepare(calm, 0);
    }
    const { world, floor, ropes } = this;
    if (world !== null) {
      world.timestep = RopeWorld.STEP;
      for (let step = 1; step * RopeWorld.STEP <= seconds; step += 1) {
        world.step();
        for (const rope of ropes) {
          rope.touch(floor, RopeWorld.STEP);
          rope.slow(RopeWorld.RESTING);
        }
      }
    }
    for (const rope of ropes) {
      rope.settle(seconds, true);
    }
  }

  /** A frame, `seconds` long: the ropes' steps through it, on the wind (`way`, level, its
   * strength `gust`, 0 to 1). Each rope's holds and its ends go in first, and its points are
   * read after. */
  step(seconds: number, way: Vector3, gust: number): void {
    if (!(seconds > 0)) {
      return;
    }
    const frame = Math.min(seconds, RopeWorld.LONGEST_FRAME);
    const steps = Math.min(Math.ceil(frame / RopeWorld.STEP - 1e-6), RopeWorld.MOST_STEPS);
    const each = Math.min(frame / steps, RopeWorld.STEP);
    this.clock += frame;
    if (Math.abs(gust - this.woken) > RopeWorld.WAKING_GUST) {
      this.woken = gust;
      for (const rope of this.ropes) {
        rope.wake();
      }
    }
    // A breeze's push on a metre of a 9 mm rope, in newtons, as hard as the gust.
    const wind = new Vector3(way.x, 0, way.z).normalize().multiplyScalar(0.25 * gust * gust);
    for (const rope of this.ropes) {
      rope.prepare(wind, this.clock);
    }
    const { world, floor, ropes } = this;
    if (world !== null) {
      world.timestep = each;
      for (let step = 0; step < steps; step += 1) {
        world.step();
        for (const rope of ropes) {
          rope.touch(floor, each);
        }
      }
    }
    for (const rope of ropes) {
      rope.settle(frame);
    }
  }
}
