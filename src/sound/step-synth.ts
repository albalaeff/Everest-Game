import type { SeededRandom } from "../simulation";

/** The sounds a step makes, by what it comes down on: cold snow that squeaks, snow the sun has
 * softened, bare ice, the moraine's stones, a ladder's rung, and a face of ice kicked into. */
export type StepKind = "snow-cold" | "snow-soft" | "ice" | "rock" | "rung" | "face";

/**
 * A step's sound, made in code (#352): no recording, so a step never sounds the same twice. Each is
 * built of what makes it, laid into the samples one after another: the boot's dull thud as the
 * weight comes down; the crunch of the snow's grains breaking under it, a few hundred crackles over
 * the heel and then the ball of the foot, each a little ringing click of its own pitch; in snow
 * colder than about −10 °C the squeak of its crystals rubbed together, near 1000 Hz (A. J.
 * Patitsas, "Snow rubbing squeal vibrations, and roaring cold snow", 2013; Montana State
 * University's Acoustic Atlas, "Squeaky snow"); in snow the sun has softened, a muffled whump and
 * hardly a crackle; and on hard ice, stone or a ladder's aluminium, the crampon's twelve steel
 * points biting one after another, each a bright ping, and what rings: a rung's tube, or the ice
 * chipping. Pure: the same kind and the same draws make the same samples, in a browser and in Node.
 */
export class StepSynth {
  /** How long each kind lasts, in seconds. */
  private static readonly LENGTH: Readonly<Record<StepKind, number>> = {
    "snow-cold": 0.34,
    "snow-soft": 0.42,
    ice: 0.26,
    rock: 0.3,
    rung: 0.45,
    face: 0.4,
  };
  /** How a ladder's aluminium rung rings: its partials, as a beam's, over its lowest. */
  private static readonly BEAM = [1, 2.76, 5.4, 8.93];

  constructor(
    /** Samples a second. */
    private readonly rate: number,
  ) {}

  /** One step on `kind`, as samples from −1 to 1, from the draws of `random`. */
  make(kind: StepKind, random: SeededRandom): Float32Array<ArrayBuffer> {
    const out = new Float32Array(Math.round(StepSynth.LENGTH[kind] * this.rate));
    const draw = (low: number, high: number): number => low + random.fraction() * (high - low);
    switch (kind) {
      case "snow-cold":
        this.thud(out, 0, draw(70, 95), 0.03, 0.5, random);
        this.crunch(out, random, { grains: 260, low: 700, high: 5200, decay: [0.0006, 0.0025] });
        // The crystals rubbed together as the weight rolls onto the ball of the foot: a squeak,
        // stick and slip, a note near 1000 Hz and its octave.
        for (let squeal = 0; squeal < 10; squeal += 1) {
          const at = draw(0.07, 0.22);
          const pitch = draw(880, 1120);
          const ring = draw(0.012, 0.03);
          const strength = draw(0.1, 0.22);
          this.tone(out, at, pitch, ring, strength, random);
          this.tone(out, at, pitch * 2, ring * 0.6, strength * 0.35, random);
        }
        break;
      case "snow-soft":
        this.thud(out, 0, draw(55, 75), 0.06, 0.9, random);
        this.whump(out, random);
        this.crunch(out, random, { grains: 70, low: 200, high: 900, decay: [0.001, 0.004] });
        break;
      case "ice":
        this.thud(out, 0, draw(90, 130), 0.025, 0.35, random);
        this.points(out, random, { count: 12, spread: 0.03, low: 2800, high: 6500, ring: 0.008 });
        this.crunch(out, random, { grains: 60, low: 1500, high: 7000, decay: [0.0004, 0.0015] });
        break;
      case "rock":
        this.thud(out, 0, draw(80, 110), 0.03, 0.4, random);
        this.points(out, random, { count: 8, spread: 0.06, low: 2200, high: 5200, ring: 0.012 });
        // The grit and the small stones shifting under the boot.
        this.crunch(out, random, { grains: 180, low: 300, high: 2600, decay: [0.001, 0.004] });
        break;
      case "rung": {
        this.points(out, random, { count: 6, spread: 0.02, low: 3000, high: 6000, ring: 0.01 });
        this.noise(out, 0, 0.012, 5000, 0.5, random);
        // The boot stays on the rung, so its ring dies quickly.
        const lowest = draw(420, 560);
        for (const [index, partial] of StepSynth.BEAM.entries()) {
          const ring = 0.09 / (1 + index * 0.9);
          this.tone(out, 0.002, lowest * partial, ring, 0.32 / (1 + index), random);
        }
        // The ladder's sections, lashed together, knock against each other a moment later.
        this.tone(out, draw(0.04, 0.09), lowest * draw(1.3, 1.6), 0.05, 0.12, random);
        break;
      }
      case "face":
        this.thud(out, 0, draw(100, 140), 0.02, 0.45, random);
        this.points(out, random, { count: 2, spread: 0.004, low: 3500, high: 6000, ring: 0.03 });
        this.crunch(out, random, { grains: 90, low: 1800, high: 8000, decay: [0.0004, 0.002] });
        // Chips of ice broken off the face, falling and ticking off it.
        for (let chip = 0; chip < 9; chip += 1) {
          const at = draw(0.05, 0.38);
          this.tone(out, at, draw(3500, 9000), draw(0.001, 0.004), draw(0.03, 0.1), random);
        }
        break;
    }
    return StepSynth.levelled(out, Math.round(0.01 * this.rate));
  }

  /** The boot's dull thud as the weight comes down: a low note dying in `decay` seconds, under a
   * puff of low noise. */
  private thud(
    out: Float32Array,
    at: number,
    pitch: number,
    decay: number,
    strength: number,
    random: SeededRandom,
  ): void {
    this.tone(out, at, pitch, decay, strength, random);
    this.noise(out, at, decay * 0.8, 400, strength * 0.6, random);
  }

  /** Snow the sun has softened, packed down under the boot: a muffled whump that swells as the
   * boot sinks in and dies away. */
  private whump(out: Float32Array, random: SeededRandom): void {
    const start = 0;
    const length = Math.round(0.24 * this.rate);
    let low = 0;
    let lower = 0;
    for (let index = 0; index < length && start + index < out.length; index += 1) {
      const time = index / this.rate;
      const swell = (time / 0.03) * Math.exp(1 - time / 0.03);
      low += (random.fraction() * 2 - 1 - low) * 0.05;
      lower += (low - lower) * 0.08;
      out[start + index] = (out[start + index] ?? 0) + lower * swell * 3.2;
    }
  }

  /** The snow's grains breaking under the boot: `grains` crackles, each a click ringing at its
   * own pitch, from `low` to `high` Hz, dying in `decay` seconds; most as the heel comes down,
   * the rest as the weight rolls onto the ball of the foot. */
  private crunch(
    out: Float32Array,
    random: SeededRandom,
    {
      grains,
      low,
      high,
      decay,
    }: {
      readonly grains: number;
      readonly low: number;
      readonly high: number;
      readonly decay: readonly [number, number];
    },
  ): void {
    const span = out.length / this.rate;
    for (let grain = 0; grain < grains; grain += 1) {
      const heel = random.fraction() < 0.6;
      // The heel's in the first tenth of a second; the roll onto the ball, after it.
      const at = heel
        ? Math.abs(StepSynth.spread(random)) * 0.045
        : 0.06 + Math.abs(StepSynth.spread(random)) * Math.min(0.09, span * 0.3);
      if (at >= span) {
        continue;
      }
      const pitch = low * (high / low) ** random.fraction();
      const ring = decay[0] + random.fraction() * (decay[1] - decay[0]);
      // Most grains break quietly, a few loudly.
      const loud = random.fraction() ** 3 * 0.5;
      this.tone(out, at, pitch, ring, loud, random);
    }
  }

  /** A crampon's steel points biting one after another over `spread` seconds: each a bright
   * ping from `low` to `high` Hz, ringing for about `ring` seconds. */
  private points(
    out: Float32Array,
    random: SeededRandom,
    {
      count,
      spread,
      low,
      high,
      ring,
    }: {
      readonly count: number;
      readonly spread: number;
      readonly low: number;
      readonly high: number;
      readonly ring: number;
    },
  ): void {
    for (let point = 0; point < count; point += 1) {
      const at = random.fraction() * spread;
      const pitch = low + random.fraction() * (high - low);
      this.tone(out, at, pitch, ring * (0.5 + random.fraction()), 0.25, random);
      this.noise(out, at, 0.004, 9000, 0.15, random);
    }
  }

  /** A note of `pitch` Hz struck `at` seconds in, as loud as `strength`, dying away to a third in
   * `decay` seconds, from a phase of its own. */
  private tone(
    out: Float32Array,
    at: number,
    pitch: number,
    decay: number,
    strength: number,
    random: SeededRandom,
  ): void {
    const start = Math.round(at * this.rate);
    const length = Math.min(Math.round(decay * 7 * this.rate), out.length - start);
    const turn = (2 * Math.PI * pitch) / this.rate;
    const fade = Math.exp(-1 / (decay * this.rate));
    const phase = random.fraction() * 2 * Math.PI;
    let level = strength;
    for (let index = 0; index < length; index += 1) {
      out[start + index] = (out[start + index] ?? 0) + level * Math.sin(phase + turn * index);
      level *= fade;
    }
  }

  /** A puff of noise `at` seconds in, below `cutoff` Hz, dying away in `decay` seconds. */
  private noise(
    out: Float32Array,
    at: number,
    decay: number,
    cutoff: number,
    strength: number,
    random: SeededRandom,
  ): void {
    const start = Math.round(at * this.rate);
    const length = Math.min(Math.round(decay * 7 * this.rate), out.length - start);
    const fade = Math.exp(-1 / (decay * this.rate));
    const smooth = 1 - Math.exp((-2 * Math.PI * cutoff) / this.rate);
    let level = strength;
    let low = 0;
    for (let index = 0; index < length; index += 1) {
      low += (random.fraction() * 2 - 1 - low) * smooth;
      out[start + index] = (out[start + index] ?? 0) + level * low;
      level *= fade;
    }
  }

  /** A draw that's most often near 0 and seldom far from it, from −1 to 1. */
  private static spread(random: SeededRandom): number {
    return (random.fraction() + random.fraction() + random.fraction()) / 1.5 - 1;
  }

  /** The samples scaled so the loudest is at 0.9, and the end faded out over its last `tail`. */
  private static levelled(out: Float32Array<ArrayBuffer>, tail: number): Float32Array<ArrayBuffer> {
    const loudest = out.reduce((most, sample) => Math.max(most, Math.abs(sample)), 0);
    const scale = loudest > 0 ? 0.9 / loudest : 0;
    const fading = Math.max(Math.min(tail, out.length), 1);
    for (let index = 0; index < out.length; index += 1) {
      const left = out.length - index;
      out[index] = (out[index] ?? 0) * scale * Math.min(left / fading, 1);
    }
    return out;
  }
}
