import { describe, expect, it } from "vitest";

import { SeededRandom } from "../simulation";
import { BreathSound } from "./breath-sound";
import { FakePlayer } from "./testing/fakes";

function breath(): { sound: BreathSound; player: FakePlayer } {
  const player = new FakePlayer();
  return { sound: new BreathSound(player, SeededRandom.fromSeed(4)), player };
}

describe("The player's own breath (#371)", () => {
  it("breathes in and out between their ears", () => {
    const { sound, player } = breath();

    sound.breathe({ out: false, hard: 0.2, masked: false });
    sound.breathe({ out: true, hard: 0.2, masked: false });

    expect(player.kinds).toEqual(["breath-in", "breath-out"]);
    expect(player.plays.map(({ mix }) => mix.pan)).toEqual([0, 0]);
  });

  it("is quiet at rest and loud gasping", () => {
    const { sound, player } = breath();

    sound.breathe({ out: true, hard: 0, masked: false });
    sound.breathe({ out: true, hard: 1, masked: false });

    const [rest, gasp] = player.of("breath-out");
    expect(rest?.gain ?? 1).toBeLessThan(0.1);
    expect(gasp?.gain ?? 0).toBeGreaterThan((rest?.gain ?? 1) * 4);
  });

  it("is muffled through an oxygen mask", () => {
    const { sound, player } = breath();

    sound.breathe({ out: true, hard: 0.5, masked: false });
    sound.breathe({ out: true, hard: 0.5, masked: true });

    const [open, masked] = player.of("breath-out");
    expect(masked?.cutoff ?? 20000).toBeLessThan((open?.cutoff ?? 0) / 3);
  });
});
