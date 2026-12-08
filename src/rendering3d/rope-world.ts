import { Vector3 } from "three";

import type { RopeGround } from "./rope-ground";
import { SoftRope } from "./soft-rope";
import type { RopeMake } from "./soft-rope";

/**
 * The ropes' physics in the 3D picture (#329, #365): the fixed lines and the climbers' cowstails
 * (`SoftRope`), and the ground they lie on (`RopeGround`), the route's snow and ice; stepped in
 * the picture's own time, as the frames go, each frame in short steps of its own, so a rope's
 * every touch of the ground and every hold on it is worked out as it moves, not after. The fixed
 * lines go first, then the climbers put their devices where the lines are (`step`'s `between`),
 * then the cowstails, tied to those devices, go. It keeps nothing of the game's: the climbers
 * and the physics' ropes say where things are, and it only says how the ropes hang.
 */
export class RopeWorld {
  /** A step's length, in seconds, at the longest; and the most steps a frame takes. */
  private static readonly STEP = 1 / 240;
  private static readonly MOST_STEPS = 8;
  /** How long a frame can be and still be stepped through, in seconds: past it, the ropes go
   * on from where they were, as after a pause. */
  private static readonly LONGEST_FRAME = 1 / 15;
  /** How long a step is as the ropes come to rest before the climb, in seconds; and how much of
   * its way a rope coming to rest keeps a 60th of a second: so slowed it slides and falls to
   * where it lies, and doesn't swing past it. */
  private static readonly RESTING_STEP = 1 / 120;
  private static readonly RESTING = 0.88;
  /** How much the wind on a rope may change, 0 to 1, before ropes lying still are woken by it. */
  private static readonly WAKING_GUST = 0.15;

  /** The fixed lines, stepped first, and the cowstails, tied to the devices on them, after. */
  private readonly lines: SoftRope[] = [];
  private readonly tails: SoftRope[] = [];
  private floor: RopeGround | null = null;
  private clock = 0;
  private woken = 0;
  private readonly wind = new Vector3();

  /** A world for the ropes. */
  static open(): RopeWorld {
    return new RopeWorld();
  }

  /** Whether the ropes move by their physics: always. */
  get moving(): boolean {
    return true;
  }

  /** A rope made as `make` says, in this world: a fixed line, or `tied` to what's on one, as a
   * cowstail is to its device, stepped after the lines. */
  rope(make: RopeMake, tied = false): SoftRope {
    const rope = new SoftRope(make);
    (tied ? this.tails : this.lines).push(rope);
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
    for (const rope of [...this.lines, ...this.tails]) {
      rope.rest(seconds, RopeWorld.RESTING_STEP, RopeWorld.RESTING, this.floor);
    }
  }

  /** A frame, `seconds` long: the ropes' steps through it, on the wind (`way`, level, its
   * strength `gust`, 0 to 1). Each rope's holds and its ends go in first, and its points are
   * read after; the fixed lines first, then `between`, then the cowstails. */
  step(seconds: number, way: Vector3, gust: number, between?: () => void): void {
    if (!(seconds > 0)) {
      between?.();
      return;
    }
    const frame = Math.min(seconds, RopeWorld.LONGEST_FRAME);
    const steps = Math.min(
      Math.max(Math.ceil(frame / RopeWorld.STEP - 1e-6), 1),
      RopeWorld.MOST_STEPS,
    );
    this.clock += frame;
    if (Math.abs(gust - this.woken) > RopeWorld.WAKING_GUST) {
      this.woken = gust;
      for (const rope of [...this.lines, ...this.tails]) {
        rope.wake();
      }
    }
    // A breeze's push on a metre of a 9 mm rope, in newtons, as hard as the gust.
    const wind = this.wind
      .set(way.x, 0, way.z)
      .normalize()
      .multiplyScalar(0.25 * gust * gust);
    for (const rope of this.lines) {
      rope.frame(frame, steps, wind, this.clock, this.floor);
    }
    between?.();
    for (const rope of this.tails) {
      rope.frame(frame, steps, wind, this.clock, this.floor);
    }
  }
}
