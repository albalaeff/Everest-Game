import { describe, expect, it } from "vitest";

import type { AirHeard } from "./air";
import { CampSounds } from "./camp-sounds";
import { FakePlayer } from "./testing/fakes";

/** A breezy day outside, no tent near. */
function air(overrides: Partial<AirHeard> = {}): AirHeard {
  return {
    wind: 0.3,
    blowing: 0,
    inside: 0,
    stove: false,
    tent: null,
    warmth: 0.5,
    asleep: false,
    ...overrides,
  };
}

describe("The camps (#371)", () => {
  it("hears nothing of the tents far from them", () => {
    const player = new FakePlayer();

    new CampSounds(player).listen(air());

    expect(player.loops.size).toBe(0);
  });

  it("hears a tent's cloth shake in the wind from where it stands, louder coming up to it", () => {
    const player = new FakePlayer();
    const camp = new CampSounds(player);

    camp.listen(air({ tent: { distance: 12, pan: -0.8 } }));
    const far = player.loops.get("tent")?.setting ?? { gain: 0, cutoff: 0, pan: 0 };
    camp.listen(air({ tent: { distance: 2, pan: -0.8 } }));
    const near = player.loops.get("tent");

    expect(far.gain).toBeGreaterThan(0);
    expect(near?.gain ?? 0).toBeGreaterThan(far.gain * 3);
    expect(near?.pan).toBe(-0.8);
    expect(far.cutoff).toBeLessThan(near?.cutoff ?? 0);
  });

  it("is all round them sat in it, the louder the harder it blows, and the stove roars by them", () => {
    const player = new FakePlayer();
    const camp = new CampSounds(player);

    camp.listen(air({ inside: 1, wind: 0.1, tent: { distance: 0.5, pan: 0.4 } }));
    const calm = player.loops.get("tent")?.gain ?? 0;
    camp.listen(air({ inside: 1, wind: 0.8, stove: true, tent: { distance: 0.5, pan: 0.4 } }));

    expect(player.loops.get("tent")?.gain ?? 0).toBeGreaterThan(calm * 4);
    expect(player.loops.get("tent")?.pan).toBe(0);
    expect(player.loops.get("stove")?.gain).toBeGreaterThan(0.2);
  });

  it("puts the stove out when it's done, and hears the tent quieter asleep", () => {
    const player = new FakePlayer();
    const camp = new CampSounds(player);

    camp.listen(air({ inside: 1, stove: true }));
    const awake = player.loops.get("tent")?.gain ?? 0;
    camp.listen(air({ inside: 1, asleep: true }));

    expect(player.loops.get("stove")?.gain).toBe(0);
    expect(player.loops.get("tent")?.gain ?? 1).toBeLessThan(awake);
  });
});
