import type { Loop, Mix, Player } from "../voices";
import type { LoopKind, TakeKind } from "../takes";

/** A loop that keeps how it was last set. */
export class FakeLoop implements Loop {
  gain = 0;
  cutoff = 0;
  pan = 0;
  smoothing = 0;
  /** How many times it's been set. */
  sets = 0;

  /** How it's set now, kept apart from it. */
  get setting(): { readonly gain: number; readonly cutoff: number; readonly pan: number } {
    return { gain: this.gain, cutoff: this.cutoff, pan: this.pan };
  }

  set(gain: number, cutoff: number, pan: number, smoothing: number): void {
    this.gain = gain;
    this.cutoff = cutoff;
    this.pan = pan;
    this.smoothing = smoothing;
    this.sets += 1;
  }
}

/** Plays nothing, and keeps what it was asked to play, as the sounds would hear it: sound on, or
 * not yet. */
export class FakePlayer implements Player {
  readonly plays: { readonly kind: TakeKind; readonly mix: Mix }[] = [];
  readonly loops = new Map<LoopKind, FakeLoop>();
  /** Whether the loops asked for were wide. */
  readonly wide = new Map<LoopKind, boolean>();

  constructor(private readonly on = true) {}

  play(kind: TakeKind, mix: Mix): boolean {
    if (!this.on) {
      return false;
    }
    this.plays.push({ kind, mix });
    return true;
  }

  loop(kind: LoopKind, wide: boolean): Loop | null {
    if (!this.on) {
      return null;
    }
    const playing = this.loops.get(kind) ?? new FakeLoop();
    this.loops.set(kind, playing);
    this.wide.set(kind, wide);
    return playing;
  }

  /** The kinds played, in order. */
  get kinds(): readonly TakeKind[] {
    return this.plays.map(({ kind }) => kind);
  }

  /** The plays of one kind. */
  of(kind: TakeKind): readonly Mix[] {
    return this.plays.filter((play) => play.kind === kind).map(({ mix }) => mix);
  }

  /** Forgets what was played. */
  clear(): void {
    this.plays.length = 0;
  }
}

/** A setting of a fake node: its value, and the value it was last sent towards. */
export class FakeParam {
  value = 0;
  target: number | null = null;

  setTargetAtTime(value: number): void {
    this.target = value;
  }
}

/** A node of the fake context: what it's connected to, how it was started, and its settings. */
export class FakeNode {
  readonly to: FakeNode[] = [];
  readonly started: number[][] = [];
  readonly gain = new FakeParam();
  readonly frequency = new FakeParam();
  readonly pan = new FakeParam();
  readonly playbackRate = new FakeParam();
  type = "";
  buffer: unknown = null;
  loop = false;
  loopStart = 0;
  loopEnd = 0;

  constructor(readonly kind: string) {}

  connect(next: FakeNode): FakeNode {
    this.to.push(next);
    return next;
  }

  start(...args: number[]): void {
    this.started.push(args);
  }
}

/** A Web Audio context that remembers every node it made. */
export class FakeContext {
  readonly nodes: FakeNode[] = [];
  readonly currentTime = 10;

  createGain(): FakeNode {
    return this.node("gain");
  }

  createBiquadFilter(): FakeNode {
    return this.node("filter");
  }

  createStereoPanner(): FakeNode {
    return this.node("pan");
  }

  createBufferSource(): FakeNode {
    return this.node("source");
  }

  /** The sources started. */
  get sources(): readonly FakeNode[] {
    return this.nodes.filter(({ kind }) => kind === "source");
  }

  /** Everything a node leads to, itself not included. */
  downstream(node: FakeNode): FakeNode[] {
    return node.to.flatMap((next) => [next, ...this.downstream(next)]);
  }

  private node(kind: string): FakeNode {
    const node = new FakeNode(kind);
    this.nodes.push(node);
    return node;
  }
}
