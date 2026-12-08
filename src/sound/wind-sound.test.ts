import { describe, expect, it } from "vitest";

import { SeededRandom } from "../simulation";
import type { AirHeard } from "./air";
import { FakePlayer } from "./testing/fakes";
import { WindSound } from "./wind-sound";

/** A clear, still night outside. */
function air(overrides: Partial<AirHeard> = {}): AirHeard {
  return {
    wind: 0.12,
    blowing: 0,
    inside: 0,
    stove: false,
    tent: null,
    warmth: 0,
    asleep: false,
    ...overrides,
  };
}

function wind(): { sound: WindSound; player: FakePlayer } {
  const player = new FakePlayer();
  return { sound: new WindSound(player, SeededRandom.fromSeed(11)), player };
}

describe("The wind (#371)", () => {
  it("breathes over the glacier on a clear night, all round, and nothing of a storm", () => {
    const { sound, player } = wind();

    sound.blow(0.016, air());

    const bed = player.loops.get("wind");
    expect(bed?.gain).toBeGreaterThan(0.05);
    expect(bed?.gain).toBeLessThan(0.15);
    expect(player.wide.get("wind")).toBe(true);
    expect(player.loops.has("storm")).toBe(false);
    expect(player.loops.has("whistle")).toBe(false);
  });

  it("roars in a gale, a storm's wind and the ridges' whistle over it, and hisses higher", () => {
    const { sound, player } = wind();

    sound.blow(0.016, air());
    const calm = player.loops.get("wind")?.cutoff ?? 0;
    sound.blow(0.016, air({ wind: 0.85 }));

    expect(player.loops.get("wind")?.gain).toBeGreaterThan(0.45);
    expect(player.loops.get("storm")?.gain).toBeGreaterThan(0.5);
    expect(player.loops.get("whistle")?.gain).toBeGreaterThan(0.1);
    expect(player.loops.get("wind")?.cutoff).toBeGreaterThan(calm * 3);
  });

  it("is muffled by a tent's walls, sat in it: quieter, and its hiss gone", () => {
    const { sound, player } = wind();

    sound.blow(0.016, air({ wind: 0.85 }));
    const outside = player.loops.get("storm")?.setting ?? { gain: 0, cutoff: 0, pan: 0 };
    sound.blow(0.016, air({ wind: 0.85, inside: 1 }));
    const inside = player.loops.get("storm");

    expect(inside?.gain ?? 1).toBeLessThan(outside.gain * 0.5);
    expect(inside?.cutoff ?? 20000).toBeLessThan(1500);
  });

  it("is heard gusting in a wind, and never in a calm", () => {
    const calm = wind();
    const gale = wind();

    for (let frame = 0; frame < 60 * 60; frame += 1) {
      calm.sound.blow(1 / 60, air());
      gale.sound.blow(1 / 60, air({ wind: 0.78 }));
    }

    expect(calm.player.of("gust")).toHaveLength(0);
    expect(gale.player.of("gust").length).toBeGreaterThan(0);
    expect(gale.player.of("gust").length).toBeLessThan(6);
  });

  it("is heard coming, once, as a gust on its way to jolt the climbers rises", () => {
    const { sound, player } = wind();

    for (const blowing of [0, 0.1, 0.2, 0.5, 0.9, 0.6, 0.3]) {
      sound.blow(0.016, air({ blowing }));
    }

    expect(player.of("gust")).toHaveLength(1);
    expect(player.of("gust")[0]?.gain).toBeGreaterThan(0.6);
  });
});
