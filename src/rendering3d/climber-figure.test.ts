import { Euler, Quaternion, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { SeededRandom } from "../simulation";
import { ClimberFigure } from "./climber-figure";
import type { HeadLook, HeadReach } from "./climber-figure";
import { ClimberRig } from "./climber-rig";
import { FallingBody } from "./falling-body";
import { FirstPersonLook } from "./first-person-look";
import { KitMaterial } from "./kit-material";
import { SceneLight } from "./scene-light";

/** As far as the player's look turns their head from a body held upright on a ladder. */
const REACH: HeadReach = {
  around: FirstPersonLook.AROUND,
  down: FirstPersonLook.DOWN,
  up: FirstPersonLook.UP,
};
const figure = new ClimberFigure(
  ClimberFigure.PLAYER,
  new KitMaterial(new SceneLight(), 0.07, 10),
  true,
);
const AT = new Vector3(3, 40, -7);

/** The figure at `AT` turned `turn`, its chest leant forward `lean` and twisted `twist` on its
 * hips, as a falling body's can be. */
const posed = (turn: Quaternion, lean = 0, twist = 0): void => {
  figure.placeTurned(AT, turn);
  figure.root.updateMatrixWorld(true);
  figure.pose({ ...ClimberRig.REST, lean, twist });
};

/** A turn about the vertical, then up, then over to the right, as a camera's. */
const turned = (yaw: number, pitch: number, roll = 0): Quaternion =>
  new Quaternion().setFromEuler(new Euler(pitch, yaw, roll, "YXZ"));

/** The way ahead of a look the world's way. */
const ahead = (yaw: number, pitch: number): Vector3 =>
  new Vector3(-Math.sin(yaw) * Math.cos(pitch), Math.sin(pitch), -Math.cos(yaw) * Math.cos(pitch));

/** A turn of every way at random, as even as a turn's four numbers drawn round a sphere. */
const anyTurn = (random: SeededRandom): Quaternion => {
  const [u, v, w] = [random.fraction(), random.fraction(), random.fraction()];
  return new Quaternion(
    Math.sqrt(1 - u) * Math.sin(2 * Math.PI * v),
    Math.sqrt(1 - u) * Math.cos(2 * Math.PI * v),
    Math.sqrt(u) * Math.sin(2 * Math.PI * w),
    Math.sqrt(u) * Math.cos(2 * Math.PI * w),
  );
};

/** The trunk as a falling body has it, in the world: the hips, the seat, the belay loop, the
 * waist, the shoulders, the neck and the pack, each a ball of the body's thickness there. */
const trunk = (): { readonly at: Vector3; readonly radius: number }[] =>
  FallingBody.POINTS.filter((_, index) => index <= FallingBody.AT.pack).map(
    ({ bone, at, radius }) => ({
      at: figure.onBone(bone, at[0], at[1], at[2], new Vector3()),
      radius,
    }),
  );

/** How far the eyes, and their look's first `far` metres, keep out of the trunk, in metres: below
 * nought, inside it. */
const clearOfTheTrunk = (look: HeadLook, far: number): number => {
  const eyes = figure.eyesOnNeck(look, new Vector3());
  const way = ahead(look.yaw, look.pitch);
  let clear = Number.POSITIVE_INFINITY;
  for (const { at, radius } of trunk()) {
    for (let along = 0; along <= far + 1e-9; along += 0.01) {
      clear = Math.min(clear, eyes.clone().addScaledVector(way, along).distanceTo(at) - radius);
    }
  }
  return clear;
};

/** The eyes are well out of the trunk, and see none of it nearer than the picture can draw it
 * whole: nothing of the body nearer than its nearest corners (`IcefallScene`'s camera). */
const SEEN_CLEAR = { eyes: 0.09, near: 0.1 };

/** A number from `low` up to `high`, at random. */
const within = (random: SeededRandom, low: number, high: number): number =>
  low + (high - low) * random.fraction();

describe("the player's eyes on a body that's down (#375)", () => {
  it("look out of an upright body's head as its eyes on its feet do", () => {
    const heading = 0.7;
    posed(turned(heading, 0));
    for (const off of [-1.5, -0.6, 0, 0.4, 1.2]) {
      const look = figure.headLook(heading + off, 0, REACH);
      expect(look.yaw).toBe(heading + off);
      expect(look.pitch).toBe(0);
      expect(look.turn).toBeCloseTo(off, 9);
      expect(look.tip).toBeCloseTo(0, 9);
      const upright = figure.eyes(off, 0, new Vector3());
      // Within a centimetre or so: the head turns on top of its neck, not round its base.
      expect(figure.eyesOnNeck(look, new Vector3()).distanceTo(upright)).toBeLessThan(0.015);
    }
    // Looking down at the ground ahead, or up, a few centimetres higher: the head nods on top
    // of a neck that bends only part of the way.
    for (const off of [-0.6, 0, 0.4]) {
      for (const pitch of [-0.6, 0.5]) {
        const tipped = figure.headLook(heading + off, pitch, REACH);
        expect(tipped.tip).toBeCloseTo(pitch, 9);
        const upright = figure.eyes(off, pitch, new Vector3());
        expect(figure.eyesOnNeck(tipped, new Vector3()).distanceTo(upright)).toBeLessThan(0.06);
      }
    }
  });

  it("never look from inside the trunk, nor back through it, whichever way the body lies and they look", () => {
    const random = SeededRandom.fromSeed(375);
    const worst = { eyes: Number.POSITIVE_INFINITY, near: Number.POSITIVE_INFINITY };
    for (let body = 0; body < 200; body += 1) {
      posed(anyTurn(random), within(random, -0.4, 1), within(random, -0.5, 0.5));
      for (let looks = 0; looks < 12; looks += 1) {
        const yaw = within(random, -Math.PI, Math.PI);
        const pitch = within(random, FirstPersonLook.DOWN, FirstPersonLook.UP);
        const look = figure.headLook(yaw, pitch, REACH);
        expect(Math.abs(look.turn)).toBeLessThanOrEqual(REACH.around + 1e-9);
        expect(look.tip).toBeGreaterThanOrEqual(REACH.down - 1e-9);
        expect(look.tip).toBeLessThanOrEqual(REACH.up + 1e-9);
        // The way they look is the way the head turned on its neck looks.
        const kept = figure.headLook(look.yaw, look.pitch, REACH);
        expect(kept.turn).toBeCloseTo(look.turn, 6);
        expect(kept.tip).toBeCloseTo(look.tip, 6);
        worst.eyes = Math.min(worst.eyes, clearOfTheTrunk(look, 0));
        worst.near = Math.min(worst.near, clearOfTheTrunk(look, SEEN_CLEAR.near));
      }
    }
    expect(worst.eyes).toBeGreaterThan(SEEN_CLEAR.eyes);
    expect(worst.near).toBeGreaterThan(0);
  });

  it("keep a look the neck lets them have, and carry one past it round with the body", () => {
    // Lying on its back, the body looks up at the sky and along the snow as it likes.
    posed(turned(0, Math.PI / 2));
    for (const [yaw, pitch] of [
      [0, 1.2],
      [Math.PI / 2, 0.3],
      [Math.PI, 0.4],
    ] as const) {
      const look = figure.headLook(yaw, pitch, REACH);
      expect([look.yaw, look.pitch]).toEqual([yaw, pitch]);
    }
    // Falling over backwards, a level look ahead is carried up and over with the head, until,
    // upside down, it looks up along the body; and it stays there, the body hanging so.
    let look = { yaw: 0, pitch: 0 };
    for (let over = 0; over <= Math.PI + 1e-9; over += 0.05) {
      posed(turned(0, over));
      const kept = figure.headLook(look.yaw, look.pitch, REACH);
      expect(clearOfTheTrunk(kept, 0)).toBeGreaterThan(SEEN_CLEAR.eyes);
      expect(clearOfTheTrunk(kept, SEEN_CLEAR.near)).toBeGreaterThan(0);
      look = { yaw: kept.yaw, pitch: kept.pitch };
    }
    expect(look.pitch).toBeGreaterThan(1.3);
    const hanging = figure.headLook(look.yaw, look.pitch, REACH);
    expect(hanging.yaw).toBeCloseTo(look.yaw, 9);
    expect(hanging.pitch).toBeCloseTo(look.pitch, 9);
    expect(hanging.tip).toBeCloseTo(REACH.down, 9);
  });

  it("carry a look turned past the neck back the short way, keeping its whole turns", () => {
    posed(turned(0, 0));
    const look = figure.headLook(4 * Math.PI + 2.5, 0, REACH);
    expect(look.yaw).toBeCloseTo(4 * Math.PI + REACH.around, 9);
    expect(look.pitch).toBeCloseTo(0, 9);
  });
});
