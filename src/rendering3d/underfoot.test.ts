import { describe, expect, it } from "vitest";

import { IcefallForTests } from "./testing/icefall";
import { Underfoot } from "./underfoot";

const { physics, shape, trail } = new IcefallForTests();

const underfoot = (): Underfoot => new Underfoot(physics.terrain, physics.ice, shape, trail);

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

describe("How far a boot sinks into the snow", () => {
  it("is a centimetre on the trail's packed middle in the cold of the night", () => {
    const ground = underfoot();
    ground.soften(0, 0);

    expect(ground.sink(40, 0)).toBeCloseTo(0.01, 3);
  });

  it("is deeper in snow nobody has trodden than down the trail's middle", () => {
    const ground = underfoot();
    ground.soften(0.5, 0);

    expect(ground.sink(40, 2)).toBeGreaterThan(ground.sink(40, 0) * 2);
    expect(ground.sink(40, -2)).toBeCloseTo(ground.sink(40, 2), 6);
  });

  it("is deeper as the sun softens the snow, to the ankle off the trail at its softest", () => {
    const ground = underfoot();
    ground.soften(0, 0);
    const frozen = ground.sink(40, 2);
    ground.soften(1, 0);
    const soft = ground.sink(40, 2);

    expect(soft).toBeGreaterThan(frozen * 4);
    expect(soft).toBeCloseTo(0.2, 3);
    expect(ground.sink(40, 0)).toBeLessThan(0.06);
  });

  it("is as deep in falling snow as at the warmest hour, whichever is softer", () => {
    const ground = underfoot();
    ground.soften(0.1, 1);

    expect(ground.softness).toBe(1);
    ground.soften(0.4, 0.2);
    expect(ground.softness).toBe(0.4);
    ground.soften(3, -1);
    expect(ground.softness).toBe(1);
  });

  it("is none on bare ice or the moraine's stones", () => {
    const ground = underfoot();
    ground.soften(1, 1);
    const [ice] = physics.ice;

    expect(ground.sink(5, 0)).toBe(0);
    expect(ice).toBeDefined();
    expect(ground.sink(((ice?.from ?? 0) + (ice?.to ?? 0)) / 2, 0)).toBe(0);
  });
});
