import { describe, expect, it } from "vitest";

import type { AirHeard } from "./air";
import { ClimbSounds } from "./climb-sounds";
import type { SoundBank } from "./sound-bank";
import type { SoundOut } from "./sound-out";
import { FakeContext } from "./testing/fakes";

/** A bank with every sprite decoded, that counts the contexts it was asked to decode in. */
class FakeBank {
  readonly decodedIn: unknown[] = [];
  loaded = 0;

  load(): void {
    this.loaded += 1;
  }

  sprite(name: string): unknown {
    return { name };
  }

  decode(context: unknown): void {
    this.decodedIn.push(context);
  }
}

/** A windy afternoon outside. */
const AIR: AirHeard = {
  wind: 0.6,
  blowing: 0,
  inside: 0,
  stove: false,
  tent: null,
  warmth: 0.8,
  asleep: false,
};

function climb(on: boolean): { sounds: ClimbSounds; bank: FakeBank; context: FakeContext } {
  const context = new FakeContext();
  const into = context.createGain();
  const echo = context.createGain();
  const sound = { out: on ? { context, into, echo } : null } as unknown as SoundOut;
  const bank = new FakeBank();
  return { sounds: new ClimbSounds(sound, bank as unknown as SoundBank, 352), bank, context };
}

describe("What the player hears of the climb in 3D (#371)", () => {
  it("plays nothing, and decodes nothing, before the player has pressed, clicked or touched", () => {
    const { sounds, bank } = climb(false);

    sounds.heard(0.016, AIR);
    sounds.stepped({
      footing: "snow",
      sink: 0.02,
      softness: 0.3,
      pace: 1,
      own: true,
      distance: 1.6,
      pan: 0.2,
    });

    expect(sounds.played).toEqual({});
    expect(bank.decodedIn).toEqual([]);
  });

  it("decodes the recordings once sound is on, and plays the climb into it", () => {
    const { sounds, bank, context } = climb(true);

    sounds.load();
    sounds.heard(0.016, AIR);
    sounds.stepped({
      footing: "ice",
      sink: 0,
      softness: 0,
      pace: 1,
      own: true,
      distance: 1.6,
      pan: 0.2,
    });
    sounds.struck({ kind: "strike", own: true, distance: 0.8, pan: 0.3 });
    sounds.roped({ kind: "clip", own: true, distance: 0.7, pan: -0.2 });
    sounds.breathed({ out: true, hard: 0.5, masked: false });
    sounds.hazard({ kind: "serac", phase: "warning", own: false, distance: 30, pan: 0 });

    expect(bank.loaded).toBe(1);
    expect(bank.decodedIn).toEqual([context]);
    expect(sounds.played).toMatchObject({
      wind: 1,
      storm: 1,
      ice: 1,
      points: 1,
      strike: 1,
      clip: 1,
      "breath-out": 1,
      crack: 1,
      groan: 1,
    });
  });
});
