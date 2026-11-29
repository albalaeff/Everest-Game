import { Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { ClimberFigure } from "./climber-figure";
import { KitMaterial } from "./kit-material";
import { SceneLight } from "./scene-light";
import { TentKit } from "./tent-kit";
import type { PitchedTent } from "./tent-pitch";
import { TentWay } from "./tent-way";
import type { Passing, Standing } from "./tent-way";
import { IcefallForTests } from "./testing/icefall";

const icefall = new IcefallForTests();
const { form } = icefall;
const tent: PitchedTent = icefall.pitch.tents[1] ?? (icefall.pitch.tents[0] as PitchedTent);
const standing: Standing = {
  at: tent.trail,
  heading: icefall.trail.heading(-tent.trail.z),
  yaw: icefall.trail.heading(-tent.trail.z),
  pitch: -0.1,
};
const figure = new ClimberFigure(ClimberFigure.PLAYER, new KitMaterial(new SceneLight(), 0.07, 10));

/** The way in or out, frame by frame at 60 a second, from its first frame to its last. */
const frames = (way: TentWay, sheltered: boolean, seconds: number): Passing[] =>
  Array.from({ length: Math.ceil(seconds * 60) + 2 }, () =>
    way.advance(1 / 60, sheltered, sheltered ? tent : null, standing, false),
  );

/** Where the eyes are, in the tent's own frame, for a frame's body and look. */
const eyes = (passing: Passing): Vector3 => {
  const body = passing.body;
  if (body === null) {
    throw new RangeError("No body to see from");
  }
  figure.place(body.at.x, body.at.y, body.at.z, body.heading, 0);
  figure.root.updateMatrixWorld(true);
  figure.pose(body.stance);
  const look = passing.look ?? { yaw: body.heading, pitch: -0.2 };
  const world = figure.eyes(look.yaw - body.heading, look.pitch, new Vector3());
  const dx = world.x - tent.at.x;
  const dz = world.z - tent.at.z;
  const cos = Math.cos(tent.heading);
  const sin = Math.sin(tent.heading);
  // Across to the tent's right, up, and in along it.
  return new Vector3(dx * cos - dz * sin, world.y - tent.at.y, -(dx * sin + dz * cos));
};

describe("the way into a tent and out of it in first person (#314)", () => {
  it("takes the 3D picture's time in, and sits on the seat facing the door", () => {
    const way = new TentWay();
    way.advance(0, false, null, standing, false);
    const going = frames(way, true, TentWay.SECONDS.in);
    expect(going.slice(0, -3).every(({ passage }) => passage === "going-in")).toBe(true);
    const sat = going.at(-1);
    expect(sat?.passage).toBe("inside");
    const seat = TentWay.world(tent, TentKit.SEAT.along, TentKit.SEAT.across);
    expect(sat?.body?.at.x).toBeCloseTo(seat.x, 6);
    expect(sat?.body?.at.z).toBeCloseTo(seat.z, 6);
    expect(sat?.body?.heading).toBeCloseTo(tent.heading + Math.PI, 6);
  });

  it("keeps the eyes inside the tent and under its roof once they're through the door", () => {
    const way = new TentWay();
    way.advance(0, false, null, standing, false);
    for (const passing of frames(way, true, TentWay.SECONDS.in)) {
      const at = eyes(passing);
      if (passing.inside > 0.9) {
        expect(at.z).toBeGreaterThan(form.room.from - 0.6);
        const roof = Math.max(form.innerOver(at.x, -at.z), form.flyOver(at.x, -at.z));
        expect(at.y).toBeLessThan(roof - 0.05);
        expect(at.y).toBeGreaterThan(0.45);
      }
    }
  });

  it("sees from a seated man's height, sat on the mats", () => {
    const way = new TentWay();
    way.advance(0, true, tent, standing, false);
    const at = eyes(way.advance(1 / 60, true, tent, standing, false));
    expect(at.y).toBeGreaterThan(0.82);
    expect(at.y).toBeLessThan(0.98);
    expect(Math.abs(at.z - TentKit.SEAT.along)).toBeLessThan(0.2);
  });

  it("shuffles up to the door to the stove while it burns, the door open, and back after", () => {
    const way = new TentWay();
    way.advance(0, true, tent, standing, false);
    const settle = (stove: boolean): Passing => {
      let last = way.advance(1 / 60, true, tent, standing, stove);
      for (let frame = 0; frame < 120; frame += 1) {
        last = way.advance(1 / 60, true, tent, standing, stove);
      }
      return last;
    };
    const cooking = settle(true);
    const cook = TentWay.world(tent, TentKit.COOK.along, TentKit.COOK.across);
    expect(cooking.open).toBe(1);
    expect(cooking.body?.at.x).toBeCloseTo(cook.x, 6);
    expect(cooking.body?.at.z).toBeCloseTo(cook.z, 6);
    // Their hands over the stove: in reach of it, sat on the mats in the room.
    expect(TentKit.COOK.along - TentKit.STOVE.along).toBeLessThan(0.65);
    expect(TentKit.COOK.along).toBeGreaterThan(form.room.from + 0.4);
    const resting = settle(false);
    const seat = TentWay.world(tent, TentKit.SEAT.along, TentKit.SEAT.across);
    expect(resting.open).toBe(0);
    expect(resting.body?.at.x).toBeCloseTo(seat.x, 6);
    expect(resting.body?.at.z).toBeCloseTo(seat.z, 6);
  });

  it("sits back in the room, where the eyes see the door, the floor and the walls", () => {
    // A metre and more from the front wall, under the roof's full height.
    expect(TentKit.SEAT.along - form.room.from).toBeGreaterThan(1);
    expect(form.innerCrest(TentKit.SEAT.along)).toBeGreaterThan(form.height * 0.97);
  });

  it("comes out from where it sat, at the stove too", () => {
    const way = new TentWay();
    way.advance(0, true, tent, standing, true);
    for (let frame = 0; frame < 120; frame += 1) {
      way.advance(1 / 60, true, tent, standing, true);
    }
    const first = way.advance(1 / 60, false, null, standing, false);
    const cook = TentWay.world(tent, TentKit.COOK.along, TentKit.COOK.across);
    expect(first.body?.at.x).toBeCloseTo(cook.x, 2);
    expect(first.body?.at.z).toBeCloseTo(cook.z, 2);
  });

  it("comes out the way it went in and stands on the trail where the physics has them", () => {
    const way = new TentWay();
    way.advance(0, true, tent, standing, false);
    const coming = frames(way, false, TentWay.SECONDS.out);
    expect(coming.slice(0, -3).every(({ passage }) => passage === "coming-out")).toBe(true);
    const last = coming.filter(({ body }) => body !== null).at(-1);
    expect(last?.body?.at.x).toBeCloseTo(standing.at.x, 1);
    expect(last?.body?.at.z).toBeCloseTo(standing.at.z, 1);
    expect(coming.at(-1)?.passage).toBe("outside");
  });
});
