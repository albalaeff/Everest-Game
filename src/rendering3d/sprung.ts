/**
 * A number going after where it's wanted as a critically damped spring goes (#365): it sets off
 * from still and comes to rest smoothly, as a body bending or turning does, never past where it
 * goes while that stays put, and the same at any frame rate (each step is the spring's own
 * motion over it, not a guess at it). It lags a steady move by twice the spring's time
 * (`lag`): a caller that knows where it will be wanted can ask for that ahead by so much.
 */
export class Sprung {
  private at = 0;
  private speed = 0;

  /** `quick`: how quick the spring is, a second; it takes about five times its time,
   * `1 / quick`, to come to rest. */
  constructor(private readonly quick: number) {}

  /** Where it is now. */
  get value(): number {
    return this.at;
  }

  /** How far behind a steady move it goes, in seconds. */
  get lag(): number {
    return 2 / this.quick;
  }

  /** Puts it at `value` at once, still: where a body is put somewhere, not moved there (#373). */
  put(value: number): void {
    this.at = value;
    this.speed = 0;
  }

  /** Goes `seconds` after `wanted`, and says where it got to. */
  go(wanted: number, seconds: number): number {
    const { quick } = this;
    const off = this.at - wanted;
    const kick = this.speed + quick * off;
    const fade = Math.exp(-quick * seconds);
    this.at = wanted + (off + kick * seconds) * fade;
    this.speed = (this.speed - quick * kick * seconds) * fade;
    return this.at;
  }
}
