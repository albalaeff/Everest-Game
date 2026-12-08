import { Sprung } from "./sprung";

/**
 * How far a climber's body stands back from where the physics has their feet (#373): a body's
 * depth off a wall they climb or stand at the foot of, nearer up a ladder, nothing in the open.
 * The body steps there as a spring goes (`Sprung`), never in a frame: over a face's lip it came
 * a body's depth forward at once, and the player's eyes, carried after it, trailed into their
 * own jacket. A climber drawn for the first time, or put somewhere, stands there at once.
 */
export class StandOff {
  /** How quick the body steps to where it stands, a second, as a spring: about half a second
   * from a face's lip onto its top. */
  static readonly QUICK = 10;

  private readonly spring = new Sprung(StandOff.QUICK);
  private placed = false;

  /** A frame, `seconds` after the last: how far back the body stands, going for `wanted`; at
   * once where the climber was `put` there, not walked. */
  go(wanted: number, seconds: number, put: boolean): number {
    if (put || !this.placed) {
      this.spring.put(wanted);
      this.placed = true;
      return wanted;
    }
    return this.spring.go(wanted, seconds);
  }
}
