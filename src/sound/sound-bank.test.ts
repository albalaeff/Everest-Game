import { describe, expect, it } from "vitest";

import { SoundBank } from "./sound-bank";

/** A context that decodes any bytes but the steps', into a buffer named for them. */
function context(): BaseAudioContext {
  return {
    decodeAudioData: (bytes: ArrayBuffer) =>
      bytes.byteLength === 1
        ? Promise.reject(new Error("not audio"))
        : Promise.resolve({ duration: bytes.byteLength } as AudioBuffer),
  } as unknown as BaseAudioContext;
}

/** Lets the promises waiting run. */
async function settle(): Promise<void> {
  for (let turn = 0; turn < 20; turn += 1) {
    await Promise.resolve();
  }
}

describe("The recordings (#371)", () => {
  it("fetches the sprites from the site, one after another, the boots and the wind first", async () => {
    const asked: string[] = [];
    const bank = new SoundBank("/everest/", (url) => {
      asked.push(url);
      return Promise.resolve(new ArrayBuffer(8));
    });

    bank.load();
    bank.load();
    await settle();

    expect(asked).toEqual([
      "/everest/sounds/steps.mp3",
      "/everest/sounds/air.mp3",
      "/everest/sounds/gear.mp3",
      "/everest/sounds/breath.mp3",
      "/everest/sounds/glacier.mp3",
      "/everest/sounds/camp.mp3",
    ]);
  });

  it("plays none until it's fetched and decoded, and goes on without one that fails", async () => {
    const bank = new SoundBank("/", (url) =>
      url.includes("air")
        ? Promise.reject(new Error("offline"))
        : Promise.resolve(new ArrayBuffer(url.includes("steps") ? 1 : 16)),
    );

    expect(bank.sprite("gear")).toBeNull();
    bank.load();
    await settle();
    expect(bank.sprite("gear")).toBeNull();
    bank.decode(context());
    await settle();

    expect(bank.sprite("gear")?.duration).toBe(16);
    expect(bank.sprite("air")).toBeNull();
    expect(bank.sprite("steps")).toBeNull();
    expect(bank.ready).toBe(4);
  });
});
