import { describe, expect, it } from "vitest";

import type { Strike, Warning } from "../simulation";
import { HazardsHeard } from "./hazards-heard";

/** A serac over `zone` that began to go on step 100, breaks off on 140 and is down on 160. */
const SERAC: Warning = { zone: "popcorn", kind: "serac", began: 100, breaks: 140, comes: 160 };

function strike(zone: string, step: number, kind: Strike["kind"] = "serac"): Strike {
  return { zone, kind, step, timeOfDay: 40000, climbers: [], killed: [] };
}

describe("The route's hazards as they're heard to go (#371)", () => {
  it("hears a warning once as it begins, and its fall as the serac breaks off", () => {
    const hazards = new HazardsHeard();
    hazards.hear({ warnings: [], strikes: [] }, 1);

    expect(hazards.hear({ warnings: [SERAC], strikes: [] }, 1)).toEqual([
      { zone: "popcorn", kind: "serac", phase: "warning" },
    ]);
    const heard = [];
    for (let frame = 0; frame < 30; frame += 1) {
      heard.push(...hazards.hear({ warnings: [SERAC], strikes: [] }, 2));
    }
    expect(heard).toEqual([{ zone: "popcorn", kind: "serac", phase: "falling" }]);
    expect(hazards.hear({ warnings: [], strikes: [strike("popcorn", 160)] }, 2)).toEqual([]);
  });

  it("hears a fall with nothing breaking off first as it comes down, and once", () => {
    const hazards = new HazardsHeard();
    const slab: Warning = { zone: "shoulder", kind: "avalanche", began: 10, comes: 50 };
    hazards.hear({ warnings: [], strikes: [] }, 1);

    hazards.hear({ warnings: [slab], strikes: [] }, 1);
    expect(hazards.hear({ warnings: [slab], strikes: [] }, 60)).toEqual([]);
    expect(
      hazards.hear({ warnings: [], strikes: [strike("shoulder", 50, "avalanche")] }, 1),
    ).toEqual([{ zone: "shoulder", kind: "avalanche", phase: "falling" }]);
  });

  it("hears one come down with no warning at once, and nothing that came down before", () => {
    const hazards = new HazardsHeard();

    expect(hazards.hear({ warnings: [], strikes: [strike("old", 5)] }, 1)).toEqual([]);
    expect(
      hazards.hear(
        { warnings: [], strikes: [strike("old", 5), strike("bridge", 90, "crevasse")] },
        1,
      ),
    ).toEqual([{ zone: "bridge", kind: "crevasse", phase: "falling" }]);
  });
});
