import { Vector3 } from "three";

/**
 * The player's eyes as the camera carries them: where the body has them over its feet, followed
 * a few hundredths of a second behind, by the same share of the way each second however many
 * frames that second is cut into. A step's bob comes through, a jolt doesn't: a stance that
 * changes at once, from walking to a ladder, a rope or a face, carries the eyes there over a
 * moment, as a head is carried, and not in a frame. The feet are followed at once, so the eyes
 * never trail behind a climber who moves; a jump further than a body reaches, a climber put
 * somewhere else, is followed at once too.
 */
export class SteadyEyes {
  /** How long the eyes take to come most of the way (1 − 1/e) to where the body has them. */
  static readonly SETTLE = 0.08;
  /** How far the eyes' place over the feet changes in a frame, in metres, and is still followed
   * over a moment, not at once. */
  static readonly JUMP = 0.8;

  private readonly over = new Vector3();
  private readonly wanted = new Vector3();
  private placed = false;

  /** A frame, `seconds` after the last: the eyes, `eyes` as the body has them over `feet`, into
   * `into`, which may be `eyes` itself. */
  follow(seconds: number, feet: Vector3, eyes: Vector3, into: Vector3): Vector3 {
    const wanted = this.wanted.subVectors(eyes, feet);
    if (!this.placed || wanted.distanceTo(this.over) > SteadyEyes.JUMP) {
      this.over.copy(wanted);
      this.placed = true;
    } else if (seconds > 0) {
      this.over.lerp(wanted, 1 - Math.exp(-seconds / SteadyEyes.SETTLE));
    }
    return into.addVectors(feet, this.over);
  }
}
