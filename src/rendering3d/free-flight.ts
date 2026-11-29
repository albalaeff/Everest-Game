import { Vector3 } from "three";

import type { Spot } from "./trail";

/** What pushes a flight this frame, each from −1 to 1: forward the way it looks, to the right,
 * and straight up; and whether at the fast pace. */
export interface FlightPush {
  readonly forward: number;
  readonly right: number;
  readonly up: number;
  readonly fast: boolean;
}

/**
 * The god mode's camera in flight (#330): it leaves the climber's eyes and goes anywhere over
 * the level, a tester's, to look at a place without walking there. It flies the way it looks,
 * the head's yaw and pitch as `FirstPersonLook` has them, and to the sides and straight up and
 * down; it goes through the towers, and never under the ground. The picture's own, as the
 * head's turn is: the simulation never hears it.
 */
export class FreeFlight {
  /** How fast it flies, in metres a second, and how many times that at the fast pace. */
  static readonly SPEED = 12;
  static readonly FAST = 5;
  /** How high over the ground it stays at the least, in metres. */
  static readonly CLEARANCE = 1;

  /** Where the camera is in the world. */
  readonly at = new Vector3();
  private on = false;
  private readonly forward = new Vector3();
  private readonly right = new Vector3();

  constructor(
    /** How high the ground is under a point of the world. */
    private readonly ground: (x: number, z: number) => number,
  ) {}

  get flying(): boolean {
    return this.on;
  }

  /** Flies from `from`: the eyes, as it takes off. */
  start(from: Spot): void {
    this.place(from);
  }

  /** Back to the eyes. */
  stop(): void {
    this.on = false;
  }

  /** Flies at once to a point of the world, over the ground there. */
  place(at: Spot): void {
    this.at.set(at.x, at.y, at.z);
    this.on = true;
    this.overGround();
  }

  /** Flies for `seconds` as `push` has it, looking `yaw` about the vertical and `pitch` up. */
  move(seconds: number, yaw: number, pitch: number, push: FlightPush): void {
    if (!this.on) {
      return;
    }
    const metres = seconds * FreeFlight.SPEED * (push.fast ? FreeFlight.FAST : 1);
    this.nudge(push.forward * metres, push.right * metres, push.up * metres, yaw, pitch);
  }

  /** Moves by so many metres: `ahead` the way it looks, to the `right` and straight `up`. */
  nudge(ahead: number, right: number, up: number, yaw: number, pitch: number): void {
    const level = Math.cos(pitch);
    this.forward.set(-Math.sin(yaw) * level, Math.sin(pitch), -Math.cos(yaw) * level);
    this.right.set(Math.cos(yaw), 0, -Math.sin(yaw));
    this.at.addScaledVector(this.forward, ahead).addScaledVector(this.right, right);
    this.at.y += up;
    this.overGround();
  }

  private overGround(): void {
    const floor = this.ground(this.at.x, this.at.z) + FreeFlight.CLEARANCE;
    if (this.at.y < floor) {
      this.at.y = floor;
    }
  }
}
