import type { SeededRandom } from "../simulation";
import type { SoundBank } from "./sound-bank";
import type { SoundInto, SoundOut } from "./sound-out";
import { LOOPS, TAKES } from "./takes";
import type { LoopKind, TakeKind } from "./takes";

/** How a take is played (#371): how loud; how far to the right, from −1 on the left to 1 on the
 * right; above what pitch the air and the snow have taken it, in Hz; how fast, 1 as recorded;
 * how much of it goes into the Icefall's echo; and how many seconds from now, if not at once. */
export interface Mix {
  readonly gain: number;
  readonly pan: number;
  readonly cutoff: number;
  readonly rate: number;
  readonly echo: number;
  readonly after?: number;
}

/** A loop that plays on: how loud it is, how bright, to which side, each set as it changes and
 * coming to it over `smoothing` seconds, so it swells and falls away rather than jumping. */
export interface Loop {
  set(gain: number, cutoff: number, pan: number, smoothing: number): void;
}

/** What the sounds play their takes and loops through: `Voices`, and in the tests a fake. */
export interface Player {
  /** Plays a take of `kind`: true if it sounded, false while sound isn't on or its sprite
   * hasn't come. */
  play(kind: TakeKind, mix: Mix): boolean;
  /** The loop of `kind`, started the first time it's asked for, silent till it's set; `wide`,
   * it's played twice half its cycle apart, to the left and to the right, as wind is all round.
   * None while sound isn't on or its sprite hasn't come. */
  loop(kind: LoopKind, wide: boolean): Loop | null;
}

/**
 * The one way the game's sounds are played (#371): a take of the kind asked for, picked at
 * random from its sprite, never the one played last, so no two steps sound alike; through its
 * level, a low-pass for the air and the snow between, its side, and as much into the Icefall's
 * echo as its distance asks. A loop is started once and plays on, at the level it's set to.
 */
export class Voices implements Player {
  /** How quiet a take may be and still be played; from what pitch up nothing is taken off it. */
  private static readonly QUIET = 0.002;
  private static readonly OPEN = 18000;
  /** How little of a take into the echo isn't sent there at all. */
  private static readonly DRY = 0.01;

  private readonly last = new Map<TakeKind, number>();
  private readonly loops = new Map<LoopKind, LoopVoice>();
  private readonly counts = new Map<string, number>();

  constructor(
    private readonly sound: SoundOut,
    private readonly bank: SoundBank,
    private readonly random: SeededRandom,
  ) {}

  /** How many takes of each kind have been played, and which loops started: for the page's
   * stories. */
  get played(): Readonly<Record<string, number>> {
    return Object.fromEntries(this.counts);
  }

  play(kind: TakeKind, mix: Mix): boolean {
    const out = this.sound.out;
    if (out === null || !Voices.playable(mix)) {
      return false;
    }
    const { sprite, takes } = TAKES[kind];
    const buffer = this.bank.sprite(sprite);
    const take = takes[this.pick(kind, takes.length)];
    if (buffer === null || take === undefined) {
      return false;
    }
    const [start, length] = take;
    const { context } = out;
    const source = context.createBufferSource();
    source.buffer = buffer;
    source.playbackRate.value = mix.rate;
    source.connect(Voices.chain(out, mix));
    source.start(context.currentTime + Math.max(mix.after ?? 0, 0), start, length);
    this.counts.set(kind, (this.counts.get(kind) ?? 0) + 1);
    return true;
  }

  loop(kind: LoopKind, wide: boolean): Loop | null {
    const playing = this.loops.get(kind);
    if (playing !== undefined) {
      return playing;
    }
    const out = this.sound.out;
    const { sprite, from, length } = LOOPS[kind];
    const buffer = this.bank.sprite(sprite);
    if (out === null || buffer === null) {
      return null;
    }
    const voice = new LoopVoice(out, buffer, { from, length }, wide, this.random.fraction());
    this.loops.set(kind, voice);
    this.counts.set(kind, 1);
    return voice;
  }

  /** Whether a take mixed so is heard: loud enough, and every setting a number Web Audio takes,
   * since a frame that went wrong upstream mustn't stop the picture. */
  private static playable({ gain, pan, cutoff, rate, echo, after = 0 }: Mix): boolean {
    return [gain, pan, cutoff, rate, echo, after].every(Number.isFinite) && gain >= Voices.QUIET;
  }

  /** What a take goes into: its level, the low-pass if it takes anything off, its side, and
   * from there into the echo, as much as `mix` says. */
  private static chain({ context, into, echo }: SoundInto, mix: Mix): AudioNode {
    const level = context.createGain();
    level.gain.value = mix.gain;
    let last: AudioNode = level;
    if (mix.cutoff < Voices.OPEN) {
      const muffle = context.createBiquadFilter();
      muffle.type = "lowpass";
      muffle.frequency.value = Math.max(mix.cutoff, 40);
      last = last.connect(muffle);
    }
    const side = context.createStereoPanner();
    side.pan.value = Math.min(Math.max(mix.pan, -1), 1);
    last.connect(side).connect(into);
    if (mix.echo > Voices.DRY) {
      const send = context.createGain();
      send.gain.value = mix.echo;
      last.connect(send).connect(echo);
    }
    return level;
  }

  /** Which of a kind's `count` takes to play: any at random, but the one played last. */
  private pick(kind: TakeKind, count: number): number {
    const last = this.last.get(kind);
    let index: number;
    if (last === undefined || count < 2) {
      index = this.random.between(0, Math.max(count - 1, 0));
    } else {
      index = this.random.between(0, count - 2);
      if (index >= last) {
        index += 1;
      }
    }
    this.last.set(kind, index);
    return index;
  }
}

/** A loop playing (#371): its stretch of its sprite, round and round from `offset` of the way
 * into it, through its level, a low-pass and its side; wide, twice, half a cycle apart, one to
 * each side. Silent until it's set. */
class LoopVoice implements Loop {
  /** How far to each side a wide loop's two plays are. */
  private static readonly WIDE = 0.7;
  /** How little a setting may change and not be sent again: each frame's would pile up. */
  private static readonly STILL = { gain: 0.002, cutoff: 0.01, pan: 0.01 };

  private readonly context: BaseAudioContext;
  private readonly was = { gain: Number.NaN, cutoff: Number.NaN, pan: Number.NaN };
  private readonly level: GainNode;
  private readonly muffle: BiquadFilterNode;
  private readonly side: StereoPannerNode;

  constructor(
    { context, into }: SoundInto,
    buffer: AudioBuffer,
    { from, length }: { readonly from: number; readonly length: number },
    wide: boolean,
    offset: number,
  ) {
    this.context = context;
    this.level = context.createGain();
    this.level.gain.value = 0;
    this.muffle = context.createBiquadFilter();
    this.muffle.type = "lowpass";
    this.side = context.createStereoPanner();
    this.level.connect(this.muffle).connect(this.side).connect(into);
    const sides = wide ? [-LoopVoice.WIDE, LoopVoice.WIDE] : [0];
    for (const [index, pan] of sides.entries()) {
      const source = context.createBufferSource();
      source.buffer = buffer;
      source.loop = true;
      source.loopStart = from;
      source.loopEnd = from + length;
      const apart = context.createStereoPanner();
      apart.pan.value = pan;
      source.connect(apart).connect(this.level);
      const into = (offset + index / sides.length) % 1;
      source.start(context.currentTime, from + into * length);
    }
  }

  set(gain: number, cutoff: number, pan: number, smoothing: number): void {
    if (![gain, cutoff, pan, smoothing].every(Number.isFinite)) {
      return;
    }
    const level = Math.max(gain, 0);
    const bright = Math.min(Math.max(cutoff, 40), 20000);
    const side = Math.min(Math.max(pan, -1), 1);
    const { was } = this;
    const { STILL } = LoopVoice;
    if (
      Math.abs(level - was.gain) < STILL.gain &&
      Math.abs(bright - was.cutoff) < STILL.cutoff * was.cutoff &&
      Math.abs(side - was.pan) < STILL.pan
    ) {
      return;
    }
    was.gain = level;
    was.cutoff = bright;
    was.pan = side;
    const now = this.context.currentTime;
    const time = Math.max(smoothing, 0.01);
    this.level.gain.setTargetAtTime(level, now, time);
    this.muffle.frequency.setTargetAtTime(bright, now, time);
    this.side.pan.setTargetAtTime(side, now, time);
  }
}
