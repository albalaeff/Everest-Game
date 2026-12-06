import { SeededRandom } from "../simulation";
import type { SoundOut } from "./sound-out";
import { StepSynth } from "./step-synth";
import type { StepKind } from "./step-synth";

/** A boot put down as it's heard (#352): what it came down on, how far it sank in metres, how
 * soft the snow is from 0 frozen hard to 1 at its softest, whether it's the player's own, how far
 * from their ears in metres, how far to their right from −1 on the left to 1 on the right, and
 * how much of a walk it was, from 0 a shuffle to 1 in full stride. The 3D picture tells it. */
export interface StepHeard {
  readonly footing: "snow" | "ice" | "rock" | "rung" | "face";
  readonly sink: number;
  readonly softness: number;
  readonly own: boolean;
  readonly distance: number;
  readonly pan: number;
  readonly pace: number;
}

/** How a step is played: which kinds of step's sound, each how loud; how far to a side; above
 * what pitch the air and the snow have taken it, in Hz; and how fast it's played, slower and
 * lower for a boot sunk deep. */
export interface StepMix {
  readonly layers: readonly { readonly kind: StepKind; readonly gain: number }[];
  readonly pan: number;
  readonly cutoff: number;
  readonly rate: number;
}

/**
 * The boots' steps, heard (#352): the player's own under them, and each other climber's from where
 * they are, quieter and duller the farther off, as the snow all round soaks up the high notes, and
 * to the side they're on. A step in the snow squeaks in the cold of the night and goes soft and
 * muffled as the sun softens the snow, a boot sunk deep in it slower and lower; on bare ice and on
 * the moraine's stones the crampon's points bite; on a ladder's rung they ring. Each kind's takes
 * are made in code (`StepSynth`) the first time one is heard, a few of each, and one is picked at
 * random each step, a little faster or slower, so no two steps sound alike.
 */
export class Footsteps {
  /** How many takes of each kind are made; how far off a step is heard at all, in metres, and
   * how near it is as loud as the player's own; how loud the player's own are. */
  private static readonly TAKES = 6;
  private static readonly HEARD = 40;
  private static readonly NEAR = 2;
  private static readonly OWN = 0.5;
  /** The highest pitch a step is heard to, in Hz, and how fast the snow and the air take the high
   * notes from one farther off: to a third every so many metres. */
  private static readonly BRIGHT = 18000;
  private static readonly DULLED = 12;

  private readonly random: SeededRandom;
  private readonly made = new Map<StepKind, AudioBuffer[]>();

  constructor(
    private readonly sound: SoundOut,
    seed: number,
  ) {
    this.random = SeededRandom.fromSeed(seed);
  }

  /** How a step sounds where it's heard; none when it's too far off to hear. */
  static mix({ footing, sink, softness, own, distance, pan, pace }: StepHeard): StepMix | null {
    if (!own && distance > Footsteps.HEARD) {
      return null;
    }
    const near = own ? Footsteps.OWN : Footsteps.OWN / (1 + Math.max(distance, 0) / Footsteps.NEAR);
    // A shuffle is quieter than a stride, and a boot sunk deep in snow makes more of it.
    const loud = near * (0.55 + 0.45 * pace) * (1 + Math.min(sink, 0.25) * 2);
    const soft = Math.min(Math.max(softness, 0), 1);
    const layers: StepMix["layers"] =
      footing === "snow"
        ? [
            { kind: "snow-cold", gain: loud * (1 - soft) },
            { kind: "snow-soft", gain: loud * soft },
          ]
        : [{ kind: footing, gain: loud }];
    const cutoff = own
      ? Footsteps.BRIGHT
      : 700 + (Footsteps.BRIGHT - 700) * Math.exp(-Math.max(distance, 0) / Footsteps.DULLED);
    const rate = footing === "snow" ? 1 - Math.min(sink, 0.25) * 0.8 : 1;
    return { layers, pan: Math.min(Math.max(pan, -1), 1), cutoff, rate };
  }

  /** Plays a step as it's heard: true when it sounded, false when sound hasn't started yet or the
   * step is too far off. */
  play(step: StepHeard): boolean {
    const mix = Footsteps.mix(step);
    const out = this.sound.out;
    if (mix === null || out === null) {
      return false;
    }
    const { context, into } = out;
    const pan = context.createStereoPanner();
    pan.pan.value = mix.pan;
    const muffle = context.createBiquadFilter();
    muffle.type = "lowpass";
    muffle.frequency.value = mix.cutoff;
    muffle.connect(pan).connect(into);
    for (const { kind, gain } of mix.layers) {
      if (gain < 0.005) {
        continue;
      }
      const takes = this.takes(kind, context);
      const take = takes[this.random.between(0, takes.length - 1)];
      if (take === undefined) {
        continue;
      }
      const source = context.createBufferSource();
      source.buffer = take;
      source.playbackRate.value = mix.rate * (0.94 + 0.12 * this.random.fraction());
      const level = context.createGain();
      level.gain.value = gain * (0.8 + 0.4 * this.random.fraction());
      source.connect(level).connect(muffle);
      source.start();
    }
    return true;
  }

  /** The takes of a kind of step's sound, made the first time it's heard. */
  private takes(kind: StepKind, context: BaseAudioContext): readonly AudioBuffer[] {
    const made = this.made.get(kind);
    if (made !== undefined) {
      return made;
    }
    const synth = new StepSynth(context.sampleRate);
    const takes = Array.from({ length: Footsteps.TAKES }, () => {
      const samples = synth.make(kind, this.random);
      const buffer = context.createBuffer(1, samples.length, context.sampleRate);
      buffer.copyToChannel(samples, 0);
      return buffer;
    });
    this.made.set(kind, takes);
    return takes;
  }
}
