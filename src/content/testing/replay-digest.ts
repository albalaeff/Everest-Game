/** FNV-1a's 32-bit offset basis and prime. */
const OFFSET = 0x811c9dc5;
const PRIME = 0x01000193;

/** What each kind of value starts with in a digest, so that no two kinds read alike. */
const TAG = {
  null: 0,
  false: 1,
  true: 2,
  number: 3,
  string: 4,
  array: 5,
  object: 6,
  end: 7,
  nan: 8,
} as const;

/** Ends a string or a key: no byte of UTF-8 is 0xff. */
const END_OF_TEXT = 0xff;

/**
 * A digest of plain data, the same in today's game and the Godot game's tests (#399,
 * `godot/core-tests/Replays/ReplayDigest.cs`), so that a rule's state after a step can be checked
 * against the other game's in eight hex digits: FNV-1a, 32 bits, over the data as JSON has it, an
 * object's keys in order, a number by its 64 bits, little end first, and a key left undefined left
 * out, as `JSON.stringify` leaves it. Nought is nought, whatever its sign. Only tests use it.
 */
export class ReplayDigest {
  private static readonly ENCODER = new TextEncoder();
  private hash: number = OFFSET;
  private readonly bits = new DataView(new ArrayBuffer(8));

  private constructor() {}

  /** The digest of `value`, in eight hex digits. */
  static of(value: unknown): string {
    const digest = new ReplayDigest();
    digest.value(value);
    return (digest.hash >>> 0).toString(16).padStart(8, "0");
  }

  private value(value: unknown): void {
    if (value === null || value === undefined) {
      this.byte(TAG.null);
    } else if (typeof value === "boolean") {
      this.byte(value ? TAG.true : TAG.false);
    } else if (typeof value === "number") {
      this.number(value);
    } else if (typeof value === "string") {
      this.byte(TAG.string);
      this.text(value);
    } else if (Array.isArray(value)) {
      this.byte(TAG.array);
      for (const item of value) {
        this.value(item);
      }
      this.byte(TAG.end);
    } else if (typeof value === "object") {
      this.object(value as Readonly<Record<string, unknown>>);
    } else {
      throw new RangeError(`Plain data holds no ${typeof value}`);
    }
  }

  private number(value: number): void {
    if (Number.isNaN(value)) {
      this.byte(TAG.nan);
      return;
    }
    this.byte(TAG.number);
    const { bits } = this;
    bits.setFloat64(0, value === 0 ? 0 : value, true);
    for (let at = 0; at < 8; at += 1) {
      this.byte(bits.getUint8(at));
    }
  }

  private object(value: Readonly<Record<string, unknown>>): void {
    this.byte(TAG.object);
    const keys = Object.keys(value)
      .filter((key) => value[key] !== undefined)
      .sort();
    for (const key of keys) {
      this.text(key);
      this.value(value[key]);
    }
    this.byte(TAG.end);
  }

  private text(text: string): void {
    for (const byte of ReplayDigest.ENCODER.encode(text)) {
      this.byte(byte);
    }
    this.byte(END_OF_TEXT);
  }

  private byte(byte: number): void {
    this.hash = Math.imul(this.hash ^ byte, PRIME);
  }
}
