import { Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { ClimberGait } from "./climber-gait";
import type { Reach, Stance } from "./climber-gait";
import { ClimberRig } from "./climber-rig";

const FLAT = (): number => 0;
const FRAME = 1 / 60;

/** The way a bone's turn points a direction given in its own axes. */
function axis(rig: ClimberRig, bone: number, x: number, y: number, z: number): Vector3 {
  const turn = rig.turns[bone];
  if (turn === undefined) {
    throw new RangeError(`No bone ${bone}`);
  }
  return new Vector3(x, y, z).applyQuaternion(turn);
}

function at(rig: ClimberRig, bone: number): Vector3 {
  const place = rig.places[bone];
  if (place === undefined) {
    throw new RangeError(`No bone ${bone}`);
  }
  return place;
}

function near(place: Vector3, reach: Reach, within = 1e-6): void {
  expect(place.distanceTo(new Vector3(reach.x, reach.y, reach.z))).toBeLessThan(within);
}

/** A stance from the gait, `metres` into a walk on flat ground. */
function walking(metres: number): Stance {
  const gait = new ClimberGait();
  let stance = gait.step({ metres: 0, seconds: FRAME, mode: "ground", ground: FLAT });
  for (let gone = 0; gone < metres; gone += 0.01) {
    stance = gait.step({ metres: 0.01, seconds: FRAME, mode: "ground", ground: FLAT });
  }
  return stance;
}

describe("a climber's skeleton, posed from a stance", () => {
  const { BONES } = ClimberRig;

  it("puts the ankles and the wrists where the stance has them, standing and walking", () => {
    for (const stance of [walking(0), walking(1.3), walking(2.05)]) {
      const rig = new ClimberRig();
      rig.pose(stance);
      near(at(rig, BONES.footL), stance.ankles[0]);
      near(at(rig, BONES.footR), stance.ankles[1]);
      near(at(rig, BONES.handL), stance.wrists[0]);
      near(at(rig, BONES.handR), stance.wrists[1]);
      near(at(rig, BONES.pelvis), stance.hips);
    }
  });

  it("stops a reach too long for the bones short, the leg straight", () => {
    const rig = new ClimberRig();
    const stance = walking(0);
    rig.pose({ ...stance, ankles: [{ x: -0.1, y: -1, z: 0 }, stance.ankles[1]] });
    const hip = at(rig, BONES.thighL);
    const leg = ClimberRig.THIGH + ClimberRig.SHIN;
    expect(hip.distanceTo(at(rig, BONES.footL))).toBeCloseTo(leg * 0.995, 4);
    expect(at(rig, BONES.thighL).distanceTo(at(rig, BONES.shinL))).toBeCloseTo(ClimberRig.THIGH, 6);
  });

  it("bends the knees forward and the elbows back, the bones their own length", () => {
    const rig = new ClimberRig();
    const stance = walking(0);
    rig.pose(stance);
    for (const [hip, knee, ankle] of [
      [BONES.thighL, BONES.shinL, BONES.footL],
      [BONES.thighR, BONES.shinR, BONES.footR],
    ] as const) {
      const middle = at(rig, hip).clone().lerp(at(rig, ankle), 0.5);
      expect(at(rig, knee).z).toBeLessThan(middle.z - 0.01);
      expect(at(rig, hip).distanceTo(at(rig, knee))).toBeCloseTo(ClimberRig.THIGH, 6);
      expect(at(rig, knee).distanceTo(at(rig, ankle))).toBeCloseTo(ClimberRig.SHIN, 6);
    }
    // Hands on the rails of a ladder up a wall: the elbows go back and down, not out in front.
    rig.pose({
      ...stance,
      wrists: [
        { x: -0.2, y: 1.2, z: -0.35 },
        { x: 0.2, y: 1.2, z: -0.35 },
      ],
    });
    for (const [shoulder, elbow, wrist] of [
      [BONES.upperArmL, BONES.forearmL, BONES.handL],
      [BONES.upperArmR, BONES.forearmR, BONES.handR],
    ] as const) {
      const middle = at(rig, shoulder).clone().lerp(at(rig, wrist), 0.5);
      expect(at(rig, elbow).z).toBeGreaterThan(middle.z + 0.02);
      expect(at(rig, elbow).y).toBeLessThan(middle.y);
    }
  });

  it("bends the elbow the way a hold wants the forearm to go, the hand still where it holds", () => {
    const rig = new ClimberRig();
    const stance = walking(0);
    const wrist = { x: 0.25, y: 1.3, z: -0.3 };
    rig.pose({ ...stance, wrists: [stance.wrists[0], wrist] });
    const anyway = at(rig, BONES.forearmR).clone();
    // A tool's shaft held at a slant: the forearm going down from the wrist and out to the side.
    rig.pose({
      ...stance,
      wrists: [stance.wrists[0], { ...wrist, elbow: { x: 0.7, y: -0.7, z: 0 } }],
    });
    const elbow = at(rig, BONES.forearmR);

    near(at(rig, BONES.handR), wrist);
    expect(elbow.x).toBeGreaterThan(anyway.x + 0.03);
    expect(elbow.distanceTo(at(rig, BONES.handR))).toBeCloseTo(ClimberRig.FOREARM, 6);
  });

  it("keeps an arm's bones from spinning as the hand goes from the hip to over the head", () => {
    const rig = new ClimberRig();
    const stance = walking(0);
    let last: Vector3 | null = null;
    for (let step = 0; step <= 60; step += 1) {
      const share = step / 60;
      rig.pose({
        ...stance,
        wrists: [stance.wrists[0], { x: 0.25, y: 0.9 + 1.05 * share, z: -0.05 - 0.3 * share }],
      });
      for (const bone of [BONES.upperArmR, BONES.forearmR, BONES.handR]) {
        const length = axis(rig, bone, 1, 0, 0).length();
        expect(length).toBeCloseTo(1, 6);
      }
      const hinge = axis(rig, BONES.forearmR, 1, 0, 0);
      if (last !== null) {
        expect(hinge.dot(last)).toBeGreaterThan(0.95);
      }
      last = hinge;
    }
  });

  it("turns the chest against the hips as they swing with a stride", () => {
    const rig = new ClimberRig();
    rig.pose({ ...walking(0), twist: 0.1 });
    const facing = (bone: number): number => {
      const forward = axis(rig, bone, 0, 0, -1);
      return Math.atan2(-forward.x, -forward.z);
    };
    expect(facing(BONES.pelvis)).toBeGreaterThan(0.05);
    expect(facing(BONES.chest)).toBeLessThan(-0.02);
  });

  it("is in its rest pose, the one it is sculpted in, when posed with the rest stance", () => {
    const rig = new ClimberRig();
    rig.pose(ClimberRig.REST);
    const rest = ClimberRig.rest();
    for (const [bone, place] of rig.places.entries()) {
      expect(place.distanceTo(rest.places[bone] ?? new Vector3(9, 9, 9))).toBeLessThan(1e-9);
      expect(Math.abs(rig.turns[bone]?.dot(rest.turns[bone] ?? rig.turns[bone]) ?? 0)).toBeCloseTo(
        1,
        9,
      );
    }
  });

  it("stands a body 1.78 m tall: the eyes at a standing climber's eye height, in boots", () => {
    const rig = new ClimberRig();
    rig.pose(walking(0));
    const eyes = rig.eyes(0, 0, new Vector3());
    expect(eyes.y).toBeGreaterThan(1.66);
    expect(eyes.y).toBeLessThan(1.73);
    expect(at(rig, BONES.pelvis).y).toBeCloseTo(ClimberGait.HIPS, 2);
  });
});
