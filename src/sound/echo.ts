import { SeededRandom } from "../simulation";

/**
 * The Icefall's echo (#371), as a sound's own reverberation: what the ice's walls and towers all
 * round throw back of it, a few walls near at first, each its own way, then the whole valley's,
 * dying away over a second and a half and duller as it goes, as the snow takes the high notes
 * first. Heard more of a sound the farther off it's made, it tells how far. Made once, in code,
 * as an impulse response for a convolver, the same every time, as a place sounds.
 */
export class Echo {
  /** The echo's own seed: the same walls on every climb. */
  private static readonly SEED = 371;
  /** How long the echo lasts, in seconds, and how long it takes to die away by 60 dB. */
  private static readonly SECONDS = 2;
  private static readonly DIES = 1.5;
  /** How long before the first wall answers, in seconds, and when the nearest walls do: each
   * the seconds after the sound, how loud, and on which side, 0 left or 1 right. */
  private static readonly FIRST = 0.012;
  private static readonly WALLS: readonly (readonly [number, number, 0 | 1])[] = [
    [0.029, 0.45, 0],
    [0.041, 0.38, 1],
    [0.063, 0.3, 1],
    [0.087, 0.26, 0],
    [0.112, 0.2, 0],
    [0.139, 0.17, 1],
  ];
  /** When the valley's echo comes in, after the sound, and how long it takes to swell. */
  private static readonly VALLEY = { from: 0.035, swell: 0.07 };
  /** How bright the echo is at first, and at its end: how much of the change a sample lets
   * through, of a low-pass that closes as the echo goes on, by the same share each moment. */
  private static readonly BRIGHT = { first: 0.75, last: 0.03 };

  /** The echo's two channels, left then right. */
  readonly channels: readonly [Float32Array<ArrayBuffer>, Float32Array<ArrayBuffer>];

  /** The echo at `rate` samples a second. */
  constructor(private readonly rate: number) {
    this.channels = Echo.impulse(rate);
  }

  /** The echo as a buffer of `context`'s, for its convolver: at its rate. */
  buffer(context: BaseAudioContext): AudioBuffer {
    const [left, right] = this.channels;
    const buffer = context.createBuffer(2, left.length, this.rate);
    buffer.copyToChannel(left, 0);
    buffer.copyToChannel(right, 1);
    return buffer;
  }

  private static impulse(
    rate: number,
  ): readonly [Float32Array<ArrayBuffer>, Float32Array<ArrayBuffer>] {
    const random = SeededRandom.fromSeed(Echo.SEED);
    const length = Math.round(Echo.SECONDS * rate);
    const channels: readonly [Float32Array<ArrayBuffer>, Float32Array<ArrayBuffer>] = [
      new Float32Array(length),
      new Float32Array(length),
    ];
    const { from, swell } = Echo.VALLEY;
    for (const channel of channels) {
      let dull = 0;
      for (let index = 0; index < length; index += 1) {
        const time = index / rate;
        if (time < from) {
          continue;
        }
        const left = Math.exp((-6.91 * time) / Echo.DIES) * Math.min((time - from) / swell, 1);
        const { first, last } = Echo.BRIGHT;
        const open = first * Math.pow(last / first, time / Echo.SECONDS);
        dull += open * ((random.fraction() * 2 - 1) * left - dull);
        channel[index] = dull;
      }
    }
    for (const [time, loud, side] of Echo.WALLS) {
      const index = Math.round((time + Echo.FIRST) * rate);
      // A wall answers with a short burst, not a click: a few samples, dying fast.
      for (let tap = 0; tap < 24 && index + tap < length; tap += 1) {
        const sample = (random.fraction() * 2 - 1) * loud * Math.exp(-tap / 6);
        const channel = channels[side];
        channel[index + tap] = (channel[index + tap] ?? 0) + sample;
      }
    }
    // As loud, all told, as the sound itself.
    let energy = 0;
    for (const channel of channels) {
      for (const sample of channel) {
        energy += sample * sample;
      }
    }
    const scale = 1 / Math.sqrt(Math.max(energy, 1e-12));
    for (const channel of channels) {
      for (let index = 0; index < length; index += 1) {
        channel[index] = (channel[index] ?? 0) * scale;
      }
    }
    return channels;
  }
}
