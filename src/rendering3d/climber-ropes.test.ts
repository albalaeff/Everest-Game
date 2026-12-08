import { Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { ClimberRig } from "./climber-rig";
import { ClimberRopes } from "./climber-ropes";

describe("ClimberRopes", () => {
  it("bends the body down for a rope lying low: the hips lower and back, the trunk forward, a free hand going down with its shoulder", () => {
    const stance = ClimberRig.REST;
    const { drop, back, lean } = ClimberRopes.STOOP;
    const bent = ClimberRopes.stooped(stance, 1, [1, 0]);

    expect(bent.hips.y).toBeCloseTo(stance.hips.y - drop, 9);
    expect(bent.hips.z).toBeCloseTo(stance.hips.z + back, 9);
    expect(bent.lean).toBeCloseTo(stance.lean + lean, 9);
    // The hand on the rope stays where it holds it; the other hangs from its shoulder.
    expect(bent.wrists[0]).toEqual(stance.wrists[0]);
    const shoulder = ClimberRig.shoulder(bent.hips, bent.lean, 1, new Vector3());
    const standing = ClimberRig.shoulder(stance.hips, stance.lean, 1, new Vector3());
    expect(bent.wrists[1].y - stance.wrists[1].y).toBeCloseTo(shoulder.y - standing.y, 6);
    expect(bent.wrists[1].y).toBeLessThan(stance.wrists[1].y - 0.4);
  });

  it("takes a hand on its way to the rope down with its shoulder as much less as it has gone", () => {
    const stance = ClimberRig.REST;
    const loose = ClimberRopes.stooped(stance, 1, [0, 0]);
    const halfway = ClimberRopes.stooped(stance, 1, [0.25, 0]);
    const drop = loose.wrists[0].y - stance.wrists[0].y;

    expect(drop).toBeLessThan(-0.4);
    expect(halfway.wrists[0].y - stance.wrists[0].y).toBeCloseTo(drop * 0.75, 9);
    expect(halfway.wrists[1]).toEqual(loose.wrists[1]);
  });

  it("doesn't bend for a rope within reach standing", () => {
    const stance = ClimberRig.REST;
    expect(ClimberRopes.stooped(stance, 0, [0, 0])).toBe(stance);
  });
});
