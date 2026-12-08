import { describe, expect, it } from "vitest";

import { RopeWork } from "./rope-work";
import type { RopeMoment } from "./rope-work";

const STILL: RopeMoment = {
  seconds: 1 / 60,
  first: false,
  second: false,
  clipping: null,
  jumarHeld: false,
  lowering: false,
  hanging: false,
  hauling: false,
  downhill: false,
  heldBack: false,
  able: true,
};

/** The work through `seconds` of frames of a moment. */
function through(work: RopeWork, seconds: number, moment: Partial<RopeMoment>): void {
  for (let time = 0; time < seconds - 1e-9; time += 1 / 60) {
    work.advance({ ...STILL, ...moment });
  }
}

describe("RopeWork", () => {
  it("takes the jumar off the harness and clips it on with the right hand, to the end", () => {
    const work = new RopeWork();
    through(work, 0.1, {});
    expect(work.jumar).toBe("harness");
    through(work, 0.1, { clipping: "first" });
    expect(work.both[1].job).toBe("clip");
    expect(work.jumar).toBe("harness");
    // The physics' clip is over, the picture's goes on to the end.
    through(work, 0.2, { clipping: "first" });
    through(work, 0.2, { first: true });
    expect(work.both[1].job).toBe("clip");
    expect(work.jumar).toBe("hand");
    through(work, 0.5, { first: true });
    expect(work.jumar).toBe("rope");
    through(work, 0.5, { first: true });
    expect(work.both[1].job).toBe("free");
    expect(work.both[0].job).toBe("free");
  });

  it("opens the carabiner's gate as the rope goes in, and snaps it shut on it", () => {
    const work = new RopeWork();
    const gates: number[] = [];
    let on = -1;
    for (let frame = 0; frame < 100; frame += 1) {
      work.advance({ ...STILL, clipping: frame < 12 ? "second" : null, second: frame >= 12 });
      gates.push(work.gate);
      if (on < 0 && work.carabiner === "rope") {
        on = frame;
      }
    }
    expect(gates[on - 15]).toBe(0);
    expect(gates[on - 1]).toBeGreaterThan(0.85);
    expect(gates[on + 3]).toBe(0);
    expect(Math.max(...gates)).toBeLessThanOrEqual(1);
  });

  it("clips a device on again that's back on a rope without the physics' clip", () => {
    const work = new RopeWork();
    through(work, 0.5, { second: true });
    through(work, 1.5, {});
    expect(work.carabiner).toBe("harness");
    through(work, 0.4, { second: true });
    expect(work.both[0].job).toBe("clip");
    expect(work.carabiner).toBe("hand");
    through(work, 1.3, { second: true });
    expect(work.carabiner).toBe("rope");
  });

  it("takes the carabiner off the rope and back to the harness with the left hand", () => {
    const work = new RopeWork();
    through(work, 0.5, { second: true });
    expect(work.carabiner).toBe("rope");
    through(work, 0.1, {});
    expect(work.both[0].job).toBe("unclip");
    expect(work.carabiner).toBe("rope");
    expect(work.gate).toBe(0);
    through(work, 0.45, {});
    expect(work.carabiner).toBe("hand");
    through(work, 0.5, {});
    expect(work.carabiner).toBe("harness");
    through(work, 0.4, {});
    expect(work.both[0].job).toBe("free");
  });

  it("holds the jumar on the rope in the right hand while it slides it", () => {
    const work = new RopeWork();
    through(work, 0.5, { first: true, second: true, jumarHeld: true });
    expect(work.both[1]).toMatchObject({ job: "jumar", out: 1 });
    expect(work.jumar).toBe("held");
    expect(work.carabiner).toBe("rope");
    through(work, 0.5, { first: true, second: true });
    expect(work.both[1]).toMatchObject({ job: "free", out: 0 });
    expect(work.jumar).toBe("rope");
  });

  it("lowers on the figure-8, the right hand braking and the left on the rope above", () => {
    const work = new RopeWork();
    through(work, 0.5, { first: true, second: true, lowering: true });
    expect(work.both[1].job).toBe("brake");
    expect(work.both[0].job).toBe("above");
    expect(work.eight).toBe(true);
    expect(work.jumar).toBe("harness");
  });

  it("hangs with both hands on the rope above, and hauls hand over hand", () => {
    const work = new RopeWork();
    through(work, 0.5, { first: true, hanging: true });
    expect(work.both.map(({ job }) => job)).toEqual(["above", "above"]);
    const hauler = new RopeWork();
    through(hauler, 0.65, { first: true, hauling: true });
    expect(hauler.both.map(({ job }) => job)).toEqual(["haul", "haul"]);
    expect(hauler.haul).toBeCloseTo(0.65 / (2 * RopeWork.HAUL_SECONDS), 1);
  });

  it("runs a hand down the rope going down, and feels a rope's tug fade", () => {
    const work = new RopeWork();
    through(work, 0.5, { second: true, downhill: true });
    expect(work.both[0].job).toBe("slide");
    through(work, 1 / 60, { second: true, heldBack: true });
    expect(work.tug).toBeCloseTo(1, 6);
    through(work, 0.5, { second: true, heldBack: true });
    expect(work.tug).toBeLessThan(0.05);
  });

  it("is heard as the hand works (#371): the device off the harness, its gate, the snap on the rope", () => {
    const work = new RopeWork();
    const heard: string[] = [];
    for (let frame = 0; frame < 120; frame += 1) {
      work.advance({ ...STILL, clipping: frame < 12 ? "second" : null, second: frame >= 12 });
      heard.push(...work.sounds.map(({ hand, kind }) => `${hand} ${kind}`));
    }
    expect(heard).toEqual(["0 unrack", "0 gate", "0 clip"]);
    heard.length = 0;
    for (let frame = 0; frame < 120; frame += 1) {
      work.advance(STILL);
      heard.push(...work.sounds.map(({ hand, kind }) => `${hand} ${kind}`));
    }
    expect(heard).toEqual(["0 gate", "0 unclip", "0 rack"]);
    work.advance(STILL);
    expect(work.sounds).toEqual([]);
  });

  it("does nothing with the rope with no hands for it", () => {
    const work = new RopeWork();
    through(work, 0.5, { first: true, jumarHeld: true, able: false });
    expect(work.both.map(({ job }) => job)).toEqual(["free", "free"]);
    expect(work.jumar).toBe("rope");
  });
});
