/** Where a sound is played: the context it's made in, and what it goes into to be heard. */
export interface SoundInto {
  readonly context: BaseAudioContext;
  readonly into: AudioNode;
}

/**
 * The game's sound out (#352): one Web Audio context for everything the game sounds, through one
 * gain to the speakers. Browsers start sound only once the player has pressed a key, clicked or
 * touched the screen, phones above all (spec.md → Phone and PC → Sound), so it's made on the
 * first of those, or at once where the page has had one already; until then nothing sounds. It
 * falls quiet while the tab is hidden, and where the browser has no Web Audio, it stays silent.
 */
export class SoundOut {
  /** How loud everything is, through the one gain. */
  private static readonly VOLUME = 0.8;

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
      gain.connect(context.destination);
      this.context = context;
      this.sound = { context, into: gain };
    } catch {
      // No sound on this device: the game goes on without it.
    }
  }
}
