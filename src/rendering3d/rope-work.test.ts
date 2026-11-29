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

/** `seconds` of frames at 60 a second, each as `moment` has it. */
function run(work: RopeWork, moment: Partial<RopeMoment>, seconds: number): void {
  for (let frame = 0; frame < Math.round(seconds * 60); frame += 1) {
    work.advance({ ...STILL, ...moment });
  }
}

describe("RopeWork", () => {
  it("keeps both devices on the harness and the hands free off the rope", () => {
    const work = new RopeWork();
    run(work, {}, 1);
    expect(work.jumar).toBe("harness");
    expect(work.carabiner).toBe("harness");
    expect(work.both.map((hand) => hand.job)).toEqual(["free", "free"]);
  });

  it("clips the jumar on with the right hand and the carabiner with the left, in hand till on", () => {
    const work = new RopeWork();
    run(work, { clipping: "first" }, 0.3);
    expect(work.both[1].job).toBe("clip");
    expect(work.jumar).toBe("hand");
    expect(work.both[1].progress).toBeGreaterThan(0.6);
    run(work, { first: true, clipping: "second" }, 0.2);
    expect(work.jumar).toBe("rope");
    expect(work.both[1].job).toBe("free");
    expect(work.both[0].job).toBe("clip");
    expect(work.carabiner).toBe("hand");
    run(work, { first: true, second: true }, 0.5);
    expect(work.carabiner).toBe("rope");
    expect(work.both[0].out).toBe(0);
  });

  it("takes an unclipped device back to the harness by hand, over the unclip's seconds", () => {
    const work = new RopeWork();
    run(work, { first: true, second: true }, 0.5);
    run(work, { first: true, second: false }, 0.1);
    expect(work.both[0].job).toBe("unclip");
    expect(work.carabiner).toBe("rope");
    run(work, { first: true }, 0.25);
    expect(work.carabiner).toBe("hand");
    run(work, { first: true }, 0.5);
    expect(work.carabiner).toBe("harness");
    expect(work.both[0].job).toBe("free");
  });

  it("slides the jumar in the right hand while it's held on the rope", () => {
    const work = new RopeWork();
    run(work, { first: true, second: true, jumarHeld: true }, 0.5);
    expect(work.both[1].job).toBe("jumar");
    expect(work.jumar).toBe("hand");
    expect(work.both[1].out).toBe(1);
  });

  it("brakes with the right hand below the figure-8 and holds the rope above with the left", () => {
    const work = new RopeWork();
    run(work, { first: true, second: true, lowering: true }, 0.5);
    expect(work.both.map((hand) => hand.job)).toEqual(["above", "brake"]);
    // The jumar is off the rope, which it can't run down; the carabiner stays on as the backup.
    expect(work.jumar).toBe("harness");
    expect(work.carabiner).toBe("rope");
  });

  it("feels a rope's tug once, when it first holds them back, and lets it die away", () => {
    const work = new RopeWork();
    run(work, { first: true }, 0.2);
    work.advance({ ...STILL, first: true, heldBack: true });
    expect(work.tug).toBe(1);
    run(work, { first: true, heldBack: true }, 0.5);
    expect(work.tug).toBeLessThan(0.05);
  });

  it("does nothing with hands a climber can't use", () => {
    const work = new RopeWork();
    run(work, { first: true, jumarHeld: true, able: false }, 0.5);
    expect(work.both.map((hand) => hand.job)).toEqual(["free", "free"]);
  });
});
