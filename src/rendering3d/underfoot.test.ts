import { describe, expect, it } from "vitest";

import { KnowledgeBase } from "../content/knowledge-base";
import { KNOWLEDGE_FILES } from "../content/knowledge-files";
import { SlopeFacts } from "../content/slope-facts";
import { Snowpack } from "../physics";
import { IcefallForTests } from "./testing/icefall";
import { Underfoot } from "./underfoot";

const { physics, shape, trail } = new IcefallForTests();
const { snowpack: settings } = new SlopeFacts(new KnowledgeBase(KNOWLEDGE_FILES)).settings;

/** The Icefall under the picture, its snow as soft as `now` says, from 0 frozen to 1 at its
 * softest. */
const underfoot = (now = 0): Underfoot => {
  const snowpack = new Snowpack(settings, { now }, [...physics.ice, ...physics.stones]);
  return new Underfoot({ terrain: physics.terrain, ice: physics.ice, snowpack }, shape, trail);
};

describe("What a boot comes down on", () => {
  it("is the moraine's stones below the ice, and the glacier's snow above them", () => {
    const ground = underfoot();

    expect(ground.footing(5, 0)).toBe("rock");
    expect(ground.footing(40, 0)).toBe("snow");
    expect(ground.footing(250, 0)).toBe("snow");
  });

  it("is bare ice wherever the physics has the route on it", () => {
    const ground = underfoot();

    for (const { from, to } of physics.ice) {
      expect(ground.footing((from + to) / 2, 0)).toBe("ice");
    }
  });
});

describe("How far a boot sinks into the snow (#357)", () => {
  it("is as far as the physics' snow takes it, on the trail and off it, frozen and soft", () => {
    for (const now of [0, 0.5, 1]) {
      const ground = underfoot(now);
      const snowpack = new Snowpack(settings, { now }, physics.ice);
      for (const side of [0, 0.6, 2, -2]) {
        expect(ground.sink(40, side)).toBe(snowpack.sink(40, side));
      }
    }
  });

  it("is a centimetre on the trail's packed middle in the cold of the night, a fifth of a metre off it at its softest", () => {
    expect(underfoot(0).sink(40, 0)).toBeCloseTo(0.01, 3);
    expect(underfoot(1).sink(40, 2)).toBeCloseTo(0.2, 3);
    expect(underfoot(1).sink(40, 0)).toBeLessThan(0.06);
  });

  it("is none on bare ice or the moraine's stones", () => {
    const ground = underfoot(1);
    const [ice] = physics.ice;

    expect(ground.sink(5, 0)).toBe(0);
    expect(ice).toBeDefined();
    expect(ground.sink(((ice?.from ?? 0) + (ice?.to ?? 0)) / 2, 0)).toBe(0);
  });

  it("is in snow as soft as the physics has it, by the mountain's hour and weather", () => {
    expect(underfoot(0.4).softness).toBe(0.4);
    expect(new Underfoot(physics, shape, trail).softness).toBe(physics.snowpack.softness);
  });
});
