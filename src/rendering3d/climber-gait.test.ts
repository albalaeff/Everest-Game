import { describe, expect, it } from "vitest";

import { ClimberGait } from "./climber-gait";
import type { GaitFrame, GaitMode, Stance } from "./climber-gait";

const FLAT = (): number => 0;
const FRAME = 1 / 60;

/** Walks a gait `metres` forward in frames of `step` metres each, and gives every stance with
 * how far the body had gone by then. */
function walk(
  gait: ClimberGait,
  metres: number,
  step: number,
  mode: GaitMode = "ground",
  ground: (ahead: number) => number = FLAT,
  sink?: (ahead: number) => number,
): { readonly gone: number; readonly stance: Stance }[] {
  const frames: { gone: number; stance: Stance }[] = [];
  for (let gone = step; gone <= metres + 1e-9; gone += step) {
    const stance = gait.step({ metres: step, seconds: FRAME, mode, ground, sink: sink ?? FLAT });
    frames.push({ gone, stance });
  }
  return frames;
}

/** The boots a gait puts down over `metres`, walked in frames of `step` metres each, in order:
 * 0 the left and 1 the right. */
function landings(gait: ClimberGait, metres: number, step: number, mode: GaitMode = "ground") {
  const feet: (0 | 1)[] = [];
  for (let gone = 0; gone < Math.abs(metres) - 1e-9; gone += Math.abs(step)) {
    gait.step({ metres: step, seconds: FRAME, mode, ground: FLAT });
    feet.push(...gait.landed);
  }
  return feet;
}

describe("a climber's steps, made from how far they've gone", () => {
  it("stands with the feet under the hips, the ankles at an ankle's height", () => {
    const gait = new ClimberGait();
    const stance = gait.step({ metres: 0, seconds: FRAME, mode: "ground", ground: FLAT });
    for (const ankle of stance.ankles) {
      expect(ankle.z).toBeCloseTo(0, 9);
      expect(ankle.y).toBeCloseTo(ClimberGait.ANKLE, 9);
    }
    expect(stance.ankles[0].x).toBeLessThan(0);
    expect(stance.ankles[1].x).toBeGreaterThan(0);
    expect(stance.hips.y).toBeCloseTo(ClimberGait.HIPS, 2);
  });

  it("keeps a planted foot where it was put while the body goes on over it", () => {
    const gait = new ClimberGait();
    // Into full stride first: a walk starts over a few steps.
    walk(gait, 3, 0.01);
    const frames = walk(gait, 2, 0.01);
    for (const foot of [0, 1] as const) {
      let planted: number | null = null;
      let checked = 0;
      for (const { gone, stance } of frames) {
        const onTheGround = stance.ankles[foot].y <= ClimberGait.ANKLE + 1e-6;
        // The foot's place on the ground: the body's, and the foot ahead of it (−z is forward).
        const place = gone - stance.ankles[foot].z;
        if (!onTheGround) {
          planted = null;
        } else if (planted === null) {
          planted = place;
        } else {
          expect(place).toBeCloseTo(planted, 2);
          checked += 1;
        }
      }
      expect(checked).toBeGreaterThan(50);
    }
  });

  it("puts one foot down as it lifts the other, a step of half a metre apart", () => {
    const gait = new ClimberGait();
    walk(gait, 3, 0.01);
    const frames = walk(gait, 4, 0.01);
    let lifted = 0;
    for (const { stance } of frames) {
      const up = stance.ankles.filter(({ y }) => y > ClimberGait.ANKLE + 1e-6).length;
      expect(up).toBeLessThanOrEqual(1);
      lifted += up;
    }
    expect(lifted).toBeGreaterThan(frames.length * 0.8);
    const reach = Math.max(...frames.map(({ stance }) => Math.abs(stance.ankles[0].z)));
    expect(reach).toBeCloseTo(0.25, 1);
  });

  it("rides highest over the planted foot and lowest as the weight passes from foot to foot", () => {
    const gait = new ClimberGait();
    walk(gait, 3, 0.01);
    const frames = walk(gait, 2, 0.01).map(({ stance }) => stance);
    const spread = (stance: Stance): number => Math.abs(stance.ankles[0].z - stance.ankles[1].z);
    const wide = frames.reduce((best, stance) => (spread(stance) > spread(best) ? stance : best));
    const under = frames.reduce((best, stance) =>
      Math.min(...stance.ankles.map(({ z }) => Math.abs(z))) <
      Math.min(...best.ankles.map(({ z }) => Math.abs(z)))
        ? stance
        : best,
    );
    expect(wide.hips.y).toBeLessThan(under.hips.y - 0.03);
    // Low enough for both feet to be reached by legs 0.86 m long from hips 4 cm below them.
    const hipJoint = wide.hips.y - 0.04;
    for (const ankle of wide.ankles) {
      expect(Math.hypot(hipJoint - ankle.y, ankle.z)).toBeLessThan(0.86 * 0.995);
    }
  });

  it("stops with the walk: the feet come back under the hips", () => {
    const gait = new ClimberGait();
    walk(gait, 2.13, 0.01);
    let stance = gait.step({ metres: 0, seconds: FRAME, mode: "ground", ground: FLAT });
    for (let frame = 0; frame < 120; frame += 1) {
      stance = gait.step({ metres: 0, seconds: FRAME, mode: "ground", ground: FLAT });
    }
    expect(stance.pace).toBeLessThan(0.01);
    for (const ankle of stance.ankles) {
      expect(Math.abs(ankle.z)).toBeLessThan(0.01);
    }
  });

  it("puts each foot on the ground it comes down on, up a slope", () => {
    const gait = new ClimberGait();
    const slope = (ahead: number): number => 0.3 * ahead;
    walk(gait, 3, 0.01, "ground", slope);
    for (const { stance } of walk(gait, 2, 0.01, "ground", slope)) {
      for (const ankle of stance.ankles) {
        // On the slope's line, or lifted over it.
        expect(ankle.y).toBeGreaterThanOrEqual(ClimberGait.ANKLE + 0.3 * -ankle.z - 1e-6);
      }
      expect(stance.lean).toBeGreaterThan(0.1);
    }
  });

  it("crosses a ladder hunched, a hand out to each line", () => {
    const gait = new ClimberGait();
    const [last] = walk(gait, 3, 0.01, "across").slice(-1);
    const upright = new ClimberGait();
    const [walking] = walk(upright, 3, 0.01).slice(-1);
    expect(last?.stance.lean ?? 0).toBeGreaterThan((walking?.stance.lean ?? 0) + 0.05);
    expect(last?.stance.wrists[0].x ?? 0).toBeLessThan(-0.35);
    expect(last?.stance.wrists[1].x ?? 0).toBeGreaterThan(0.35);
  });

  it("climbs a ladder against a wall with the hands above the head and the feet a rung apart", () => {
    const gait = new ClimberGait();
    const frames = walk(gait, 3, 0.01, "upright");
    const apart = Math.max(
      ...frames.map(({ stance }) => Math.abs(stance.ankles[0].y - stance.ankles[1].y)),
    );
    expect(apart).toBeGreaterThan(0.2);
    expect(apart).toBeLessThan(0.3);
    for (const { stance } of frames) {
      for (const wrist of stance.wrists) {
        expect(wrist.y).toBeGreaterThan(1.3);
        expect(wrist.z).toBeLessThan(-0.3);
      }
    }
  });

  it("climbs a face of ice on the front points: each boot pulled back off the ice and kicked in higher in turn (#344)", () => {
    const gait = new ClimberGait();
    const frames = walk(gait, 3, 0.005, "ice");
    const apart = Math.max(
      ...frames.map(({ stance }) => Math.abs(stance.ankles[0].y - stance.ankles[1].y)),
    );
    const backs = frames.map(({ stance }) => Math.max(stance.ankles[0].z, stance.ankles[1].z));
    // A planted boot stays where it was kicked in while the body goes up over it: the left in
    // the first half of the stride, the right in the second.
    const planted = frames.slice(-60, -50).map(({ gone, stance }) => {
      const foot = stance.phase < 0.5 ? 0 : 1;
      return { gone, foot, at: stance.ankles[foot].y + gone };
    });

    expect(apart).toBeGreaterThan(0.15);
    expect(apart).toBeLessThan(0.3);
    // In the ice, the front points a boot's length in front of the ankle; pulled back to kick.
    expect(Math.min(...backs)).toBeLessThan(-0.1);
    expect(Math.max(...backs)).toBeGreaterThan(Math.min(...backs) + 0.05);
    const [first] = planted;
    for (const { foot, at } of planted) {
      if (first !== undefined && foot === first.foot) {
        expect(at).toBeCloseTo(first.at, 2);
      }
    }
  });

  it("hangs back from the tools on the ice, the hips in to it, and sinks a little onto each boot kicked in", () => {
    const gait = new ClimberGait();
    const frames = walk(gait, 2, 0.005, "ice");
    const hips = frames.slice(-120).map(({ stance }) => stance.hips.y);

    expect(frames.at(-1)?.stance.lean ?? 1).toBeLessThan(0);
    expect(Math.max(...hips) - Math.min(...hips)).toBeGreaterThan(0.01);
    expect(Math.max(...hips) - Math.min(...hips)).toBeLessThan(0.06);
  });

  it("hangs back low on straight arms from the tools at rest, and stands up to the ice, the hips in and the trunk upright, as far as it's told: to swing or to step up (#372)", () => {
    const hanging = ClimberGait.onIce(0);
    const halfway = ClimberGait.onIce(0.5);
    const up = ClimberGait.onIce(1);
    const told = new ClimberGait().step({
      metres: 0,
      seconds: FRAME,
      mode: "ice",
      ground: FLAT,
      standing: 1,
    });

    expect(hanging.hips.y).toBeLessThan(up.hips.y - 0.15);
    expect(hanging.hips.z).toBeGreaterThan(up.hips.z + 0.1);
    expect(hanging.lean).toBeLessThan(up.lean);
    expect(hanging.knees).toBeGreaterThan(up.knees);
    expect(halfway.hips.y).toBeGreaterThan(hanging.hips.y);
    expect(halfway.hips.y).toBeLessThan(up.hips.y);
    expect(ClimberGait.onIce(2)).toEqual(up);
    expect(told.hips.y).toBeCloseTo(up.hips.y, 6);
    expect(told.lean).toBeCloseTo(up.lean, 6);
  });

  it("stands up on the ice over a moment, not in a frame, sinks back onto the tools slower, and comes onto the ice from standing (#372)", () => {
    const gait = new ClimberGait();
    const on = (standing: number, seconds: number): Stance => {
      let stance = gait.step({ metres: 0, seconds: FRAME, mode: "ice", ground: FLAT, standing });
      for (let time = FRAME; time < seconds - 1e-9; time += FRAME) {
        stance = gait.step({ metres: 0, seconds: FRAME, mode: "ice", ground: FLAT, standing });
      }
      return stance;
    };
    const hanging = ClimberGait.onIce(0);
    const up = ClimberGait.onIce(1);

    // Onto the ice from standing: still up on the front points, then hanging back.
    expect(on(0, FRAME).hips.y).toBeGreaterThan(up.hips.y - 0.01);
    expect(on(0, 0.2).hips.y).toBeGreaterThan(hanging.hips.y + 0.02);
    expect(on(0, 1).hips.y).toBeCloseTo(hanging.hips.y, 6);
    // Told to stand: not there in a frame, there in a third of a second.
    const first = on(1, FRAME);
    expect(first.hips.y).toBeLessThan(hanging.hips.y + 0.02);
    expect(on(1, 0.3).hips.y).toBeCloseTo(up.hips.y, 6);
    // Told to hang back: slower down than up.
    expect(on(0, 0.3).hips.y).toBeGreaterThan(hanging.hips.y + 0.02);
  });

  it("goes onto the ice from how they stood, and off it onto their feet, the hips and the trunk over a moment, not in a frame (#372)", () => {
    const gait = new ClimberGait();
    const frames = (mode: GaitMode, count: number): Stance[] =>
      Array.from({ length: count }, () =>
        gait.step({ metres: 0, seconds: FRAME, mode, ground: FLAT, standing: 0 }),
      );
    const stood = frames("ground", 30).at(-1);
    const onto = frames("ice", 60);
    const off = frames("ground", 30);
    const hanging = ClimberGait.onIce(0);
    const moves = (stances: readonly Stance[], from: Stance | undefined): number =>
      Math.max(
        ...stances.map((stance, frame) => {
          const before = stances[frame - 1] ?? from ?? stance;
          return Math.hypot(
            stance.hips.y - before.hips.y,
            stance.hips.z - before.hips.z,
            (stance.lean - before.lean) * 0.5,
          );
        }),
      );

    // Onto the ice: about how they stood the first frame, hanging back a second later.
    expect(Math.abs((onto[0]?.hips.y ?? 0) - (stood?.hips.y ?? 1))).toBeLessThan(0.01);
    expect(Math.abs((onto[0]?.lean ?? 0) - (stood?.lean ?? 1))).toBeLessThan(0.02);
    expect(onto.at(-1)?.hips.y).toBeCloseTo(hanging.hips.y, 6);
    expect(onto.at(-1)?.lean).toBeCloseTo(hanging.lean, 6);
    // Off it: about how they hung the first frame, standing half a second later.
    expect(Math.abs((off[0]?.hips.y ?? 0) - hanging.hips.y)).toBeLessThan(0.01);
    expect(off.at(-1)?.hips.y).toBeCloseTo(stood?.hips.y ?? 0, 6);
    // Never more than a few centimetres in a frame either way: as fast as a body moves.
    expect(moves(onto, stood)).toBeLessThan(0.03);
    expect(moves(off, onto.at(-1))).toBeLessThan(0.03);
  });

  it("gives a hand to what it holds, and swings the other", () => {
    const gait = new ClimberGait();
    const hold = { x: 0.4, y: 1.1, z: -0.4 };
    const stance = gait.step({
      metres: 0.01,
      seconds: FRAME,
      mode: "ground",
      ground: FLAT,
      holds: [null, hold],
    });
    expect(stance.wrists[1]).toEqual(hold);
    expect(stance.wrists[0].x).toBeLessThan(0);
  });

  it("takes a hand the share of the way to what it reaches for, or lets go of, keeping its elbow's way", () => {
    const step = (holds: NonNullable<GaitFrame["holds"]> = [null, null]): Stance =>
      new ClimberGait().step({ metres: 0, seconds: FRAME, mode: "ground", ground: FLAT, holds });
    const free = step().wrists[1];
    const elbow = { x: 0.2, y: -0.9, z: 0.4 };
    const reaching = step([null, { x: 0.4, y: 1.6, z: 0.1, elbow, share: 0.25 }]).wrists[1];

    expect(reaching.x).toBeCloseTo(free.x + (0.4 - free.x) * 0.25, 9);
    expect(reaching.y).toBeCloseTo(free.y + (1.6 - free.y) * 0.25, 9);
    expect(reaching.elbow).toEqual(elbow);
    expect(step([null, { x: 0.4, y: 1.6, z: 0.1, share: 0 }]).wrists[1]).toEqual(free);
  });
});

describe("a climber's boots in the snow (#352)", () => {
  const DEEP = (): number => 0.15;

  it("sinks a boot on the ground into soft snow, and the body with it", () => {
    const hard = new ClimberGait();
    const soft = new ClimberGait();
    walk(hard, 3, 0.01);
    walk(soft, 3, 0.01, "ground", FLAT, DEEP);
    const onHard = walk(hard, 2, 0.01);
    const onSoft = walk(soft, 2, 0.01, "ground", FLAT, DEEP);
    let planted = 0;
    for (const [index, { stance }] of onSoft.entries()) {
      const firm = onHard[index]?.stance;
      expect(firm).toBeDefined();
      expect(stance.hips.y).toBeCloseTo((firm?.hips.y ?? 0) - 0.15, 6);
      for (const foot of [0, 1] as const) {
        if ((firm?.ankles[foot].y ?? 0) <= ClimberGait.ANKLE + 1e-6) {
          expect(stance.ankles[foot].y).toBeCloseTo(ClimberGait.ANKLE - 0.15, 6);
          planted += 1;
        }
      }
    }
    expect(planted).toBeGreaterThan(100);
  });

  it("pulls a boot up out of deep snow and over it as high as over the hard trail", () => {
    const hard = new ClimberGait();
    const soft = new ClimberGait();
    walk(hard, 3, 0.01);
    walk(soft, 3, 0.01, "ground", FLAT, DEEP);
    const highest = (frames: { readonly stance: Stance }[]): number =>
      Math.max(...frames.map(({ stance }) => Math.max(stance.ankles[0].y, stance.ankles[1].y)));
    const overHard = highest(walk(hard, 2, 0.01));
    const overSoft = highest(walk(soft, 2, 0.01, "ground", FLAT, DEEP));

    expect(overHard).toBeGreaterThan(ClimberGait.ANKLE + 0.1);
    expect(overSoft).toBeCloseTo(overHard, 3);
  });

  it("puts a boot down every half metre walked, the left and the right in turn", () => {
    const feet = landings(new ClimberGait(), 10.25, 0.01);

    expect(feet).toHaveLength(20);
    for (const [index, foot] of feet.entries()) {
      expect(foot).toBe(index % 2 === 0 ? 1 : 0);
    }
  });

  it("puts the boots down walking back the way they came too", () => {
    const feet = landings(new ClimberGait(), 10.25, -0.01);

    expect(feet.length).toBeGreaterThanOrEqual(20);
    expect(feet.length).toBeLessThanOrEqual(21);
    for (const [index, foot] of feet.entries()) {
      expect(foot).not.toBe(feet[index - 1]);
    }
  });

  it("puts a boot on each rung over a crevasse, up a wall, and into the ice", () => {
    expect(landings(new ClimberGait(), 5.65, 0.01, "across")).toHaveLength(10);
    expect(landings(new ClimberGait(), 2.9, 0.005, "upright")).toHaveLength(10);
    expect(landings(new ClimberGait(), 2.3, 0.005, "ice")).toHaveLength(10);
  });

  it("puts both boots down in a long frame that walks a whole stride", () => {
    const gait = new ClimberGait();
    gait.step({ metres: 0.1, seconds: FRAME, mode: "ground", ground: FLAT });
    gait.step({ metres: 1, seconds: 0.8, mode: "ground", ground: FLAT });

    expect([...gait.landed].sort()).toEqual([0, 1]);
  });

  it("puts no boot down standing still, hanging on the rope or lying", () => {
    const gait = new ClimberGait();
    for (let frame = 0; frame < 120; frame += 1) {
      gait.step({ metres: 0, seconds: FRAME, mode: "ground", ground: FLAT });
      expect(gait.landed).toHaveLength(0);
    }
    expect(landings(gait, 3, 0.01, "hanging")).toHaveLength(0);
    expect(landings(gait, 3, 0.01, "down")).toHaveLength(0);
  });
});
