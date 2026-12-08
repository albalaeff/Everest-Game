import { describe, expect, it } from "vitest";

import { SeededRandom } from "../simulation";
import { GearSounds } from "./gear-sounds";
import { FakePlayer } from "./testing/fakes";

function gear(): { sounds: GearSounds; player: FakePlayer } {
  const player = new FakePlayer();
  return { sounds: new GearSounds(player, SeededRandom.fromSeed(5)), player };
}

describe("The climbers' gear, heard (#371)", () => {
  it("thuds a pick into the ice, and shatters the ice round one that bites poorly", () => {
    const { sounds, player } = gear();

    sounds.play({ kind: "strike", own: true, distance: 0.8, pan: 0.3 });
    sounds.play({ kind: "poor", own: true, distance: 0.8, pan: -0.3 });
    sounds.play({ kind: "pull", own: true, distance: 0.8, pan: -0.3 });

    expect(player.kinds).toEqual(["strike", "strike-poor", "strike", "pull"]);
    expect(player.of("strike")[0]?.pan).toBe(0.3);
    expect(player.of("strike-poor")[0]?.pan).toBe(-0.3);
  });

  it("clicks the rope work's steel: off the harness, the gate, the snap, the jumar", () => {
    const { sounds, player } = gear();

    for (const kind of ["unrack", "gate", "clip", "unclip", "rack", "jumar"] as const) {
      sounds.play({ kind, own: true, distance: 0.7, pan: -0.2 });
    }

    expect(player.kinds).toEqual(["jingle", "gate", "clip", "unclip", "jingle", "jumar"]);
  });

  it("hears another's pick across the ice, but their carabiner only a rope's length or two off", () => {
    const { sounds, player } = gear();

    expect(sounds.play({ kind: "strike", own: false, distance: 40, pan: 0 })).toBe(true);
    expect(sounds.play({ kind: "clip", own: false, distance: 40, pan: 0 })).toBe(false);
    expect(sounds.play({ kind: "clip", own: false, distance: 10, pan: 0 })).toBe(true);

    const [far] = player.of("strike");
    const [near] = player.of("clip");
    expect(far?.gain ?? 1).toBeLessThan(0.1);
    expect(far?.cutoff ?? 20000).toBeLessThan(2000);
    expect(near?.echo ?? 0).toBeGreaterThan(0.1);
  });

  it("plays each a little louder or quieter, faster or slower than the last", () => {
    const { sounds, player } = gear();

    for (let count = 0; count < 10; count += 1) {
      sounds.play({ kind: "clip", own: true, distance: 0.7, pan: 0 });
    }

    const gains = player.of("clip").map(({ gain }) => gain);
    const rates = player.of("clip").map(({ rate }) => rate);
    expect(new Set(gains).size).toBe(10);
    expect(Math.min(...rates)).toBeGreaterThanOrEqual(0.95);
    expect(Math.max(...rates)).toBeLessThanOrEqual(1.05);
  });
});
