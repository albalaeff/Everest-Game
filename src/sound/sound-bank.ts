import type { SpriteName } from "./takes";

/** Fetches a file's bytes: the page's `fetch`, and in the tests a fake. */
export type Fetcher = (url: string) => Promise<ArrayBuffer>;

/**
 * The recordings (#371): the six sprites of takes `public/sounds/` holds (`takes.ts`), fetched
 * once the 3D picture is open, one after another, what's heard most first, and each decoded the
 * first time sound is on, so nothing waits for them: a sound whose sprite hasn't come yet isn't
 * played, and one that doesn't come, or won't decode, stays silent while the climb goes on.
 */
export class SoundBank {
  /** The order the sprites are fetched in: the boots and the wind are heard at once. */
  private static readonly ORDER: readonly SpriteName[] = [
    "steps",
    "air",
    "gear",
    "breath",
    "glacier",
    "camp",
  ];

  private readonly fetched = new Map<SpriteName, ArrayBuffer>();
  private readonly decoding = new Set<SpriteName>();
  private readonly decoded = new Map<SpriteName, AudioBuffer>();
  private started = false;

  constructor(
    /** Where the site is served from: the page's base, ending in a slash. */
    private readonly base: string,
    private readonly fetcher: Fetcher,
  ) {}

  /** Starts fetching the sprites, once. */
  load(): void {
    if (this.started) {
      return;
    }
    this.started = true;
    void this.fetchAll();
  }

  /** How many sprites are ready to play. */
  get ready(): number {
    return this.decoded.size;
  }

  /** A sprite as `context` plays it, once it's fetched and decoded; none until then. */
  sprite(name: SpriteName): AudioBuffer | null {
    return this.decoded.get(name) ?? null;
  }

  /** Decodes in `context` each sprite fetched and not decoded yet. */
  decode(context: BaseAudioContext): void {
    for (const [name, bytes] of this.fetched) {
      if (this.decoding.has(name)) {
        continue;
      }
      this.decoding.add(name);
      context.decodeAudioData(bytes).then(
        (buffer) => {
          this.decoded.set(name, buffer);
        },
        () => {
          // A sprite that won't decode on this device stays silent.
        },
      );
    }
  }

  private async fetchAll(): Promise<void> {
    for (const name of SoundBank.ORDER) {
      try {
        this.fetched.set(name, await this.fetcher(`${this.base}sounds/${name}.mp3`));
      } catch {
        // One that doesn't come stays silent: the climb goes on without it.
      }
    }
  }
}
