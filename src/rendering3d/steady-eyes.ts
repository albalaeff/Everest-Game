import { Vector3 } from "three";

/**
 * The player's eyes as the camera carries them: where the body has them over its feet, followed
 * a few hundredths of a second behind, by the same share of the way each second however many
 * frames that second is cut into. A step's bob comes through, a jolt doesn't: a stance that
 * changes at once, from walking to a ladder, a rope or a face, carries the eyes there over a
 * moment, as a head is carried, and not in a frame. The feet are followed at once, so the eyes
 * never trail behind a climber who moves; a jump further than a body reaches, a climber put
 * somewhere else, is followed at once too. A body that rises takes the eyes up with it, no further
 * below where it has them than the head has room for: standing up on the ice to swing a tool in
 * (#372), the camera never sinks into the collar.
 */
export class SteadyEyes {
  /** How long the eyes take to come most of the way (1 − 1/e) to where the body has them. */
  static readonly SETTLE = 0.08;
  /** How far the eyes' place over the feet changes in a frame, in metres, and is still followed
   * over a moment, not at once. */
  static readonly JUMP = 0.8;
  /** How fast the eyes' place over the feet goes as a body moves it, at the most, in metres a
   * second: faster, the stance has changed at once. */
  static readonly MOVING = 2.5;
  /** How far below where a rising body has its eyes they're carried, at the most, in metres:
   * within the head, over the collar. */
  static readonly BELOW = 0.04;

  private readonly over = new Vector3();
  private readonly wanted = new Vector3();
  /** Where the body had the eyes over the feet the frame before, and how far they went since. */
  private readonly before = new Vector3();
  private readonly moved = new Vector3();
  /** How far the eyes are still to be carried for the stances changed at once. */
  private readonly carried = new Vector3();
  private placed = false;

  /** A frame, `seconds` after the last: the eyes, `eyes` as the body has them over `feet`, into
   * `into`, which may be `eyes` itself. */
  follow(seconds: number, feet: Vector3, eyes: Vector3, into: Vector3): Vector3 {
    const { over, before, carried } = this;
    const wanted = this.wanted.subVectors(eyes, feet);
    if (!this.placed || wanted.distanceTo(over) > SteadyEyes.JUMP) {
      over.copy(wanted);
      carried.set(0, 0, 0);
      this.placed = true;
    } else {
      if (this.moved.subVectors(wanted, before).length() > SteadyEyes.MOVING * seconds) {
        carried.add(this.moved);
      }
      if (seconds > 0) {
        const left = Math.exp(-seconds / SteadyEyes.SETTLE);
        over.lerp(wanted, 1 - left);
        carried.multiplyScalar(left);
      }
      // Up with a body that rises, as far as a stance changed at once doesn't carry them.
      over.y = Math.max(over.y, wanted.y - carried.y - SteadyEyes.BELOW);
    }
    before.copy(wanted);
    return into.addVectors(feet, over);
  }
}
