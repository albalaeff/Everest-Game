import { Echo } from "./echo";

/** Where a sound is played: the context it's made in, what it goes into to be heard, and what
 * of it goes into the Icefall's echo (#371). */
export interface SoundInto {
  readonly context: BaseAudioContext;
  readonly into: AudioNode;
  readonly echo: AudioNode;
}

/**
 * The game's sound out (#352): one Web Audio context for everything the game sounds, through one
 * gain and a limiter to the speakers, so a serac coming down near the player never clips, and
 * the Icefall's echo beside it (`Echo`, #371). Browsers start sound only once the player has
 * pressed a key, clicked or touched the screen, phones above all (spec.md → Phone and PC →
 * Sound), so it's made on the first of those, or at once where the page has had one already;
 * until then nothing sounds. It falls quiet while the tab is hidden, and where the browser has no
 * Web Audio, it stays silent.
 */
export class SoundOut {
  /** How loud everything is, through the one gain; how loud the echo of what goes into it. */
  private static readonly VOLUME = 1;
  private static readonly ECHO = 0.6;
  /** The limiter: from how loud, in dB, it holds a sound down, and how hard, how fast and for
   * how long. */
  private static readonly LIMIT = {
    threshold: -10,
    knee: 8,
    ratio: 12,
    attack: 0.003,
    release: 0.25,
  };

  private sound: SoundInto | null = null;
  private context: AudioContext | null = null;

  constructor(private readonly window: Window) {
    const wake = (): void => {
      this.wake();
    };
    for (const gesture of ["pointerdown", "keydown", "touchend"]) {
      window.addEventListener(gesture, wake, { capture: true, passive: true });
    }
    window.document.addEventListener("visibilitychange", () => {
      if (window.document.visibilityState === "hidden") {
        void this.context?.suspend();
      } else {
        this.wake();
      }
    });
  }

  /** Where to play a sound now: none until the player has pressed, clicked or touched. */
  get out(): SoundInto | null {
    // Older browsers don't say whether the page has had a press yet: they wait for the next.
    const { userActivation } = this.window.navigator as Partial<Pick<Navigator, "userActivation">>;
    if (this.sound === null && userActivation?.hasBeenActive) {
      this.wake();
    }
    return this.sound;
  }

  /** Makes the context, the first time, or wakes it again where the browser has suspended it. */
  private wake(): void {
    if (this.window.document.visibilityState === "hidden") {
      return;
    }
    if (this.context !== null) {
      if (this.context.state === "suspended") {
        void this.context.resume();
      }
      return;
    }
    const { AudioContext: Context } = this.window as Window & {
      readonly AudioContext?: typeof AudioContext;
    };
    if (Context === undefined) {
      return;
    }
    try {
      const context = new Context();
      const gain = context.createGain();
      gain.gain.value = SoundOut.VOLUME;
      const limit = context.createDynamicsCompressor();
      const { threshold, knee, ratio, attack, release } = SoundOut.LIMIT;
      limit.threshold.value = threshold;
      limit.knee.value = knee;
      limit.ratio.value = ratio;
      limit.attack.value = attack;
      limit.release.value = release;
      gain.connect(limit).connect(context.destination);
      const echo = context.createConvolver();
      echo.normalize = false;
      echo.buffer = new Echo(context.sampleRate).buffer(context);
      const back = context.createGain();
      back.gain.value = SoundOut.ECHO;
      echo.connect(back).connect(gain);
      this.context = context;
      this.sound = { context, into: gain, echo };
    } catch {
      // No sound on this device: the game goes on without it.
    }
  }
}
