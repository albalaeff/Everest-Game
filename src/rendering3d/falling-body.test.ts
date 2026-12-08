import { Object3D, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { ClimberRig } from "./climber-rig";
import { FallingBody, FallTies } from "./falling-body";
import type { FallAnchor, FallBar, FallFrame, FallGround, FallStart } from "./falling-body";

/** Level ground `height` high, gripping as `grip` says. */
class Flat implements FallGround {
  constructor(
    private readonly height: number,
    private readonly grip_ = 0.35,
  ) {}

  depth(at: Vector3, out: Vector3): number {
    out.set(0, 1, 0);
    return at.y - this.height;
  }

  grip(): number {
    return this.grip_;
  }
}

/** Ground that falls away `angle` from level towards +z, through the origin. */
class Tilted implements FallGround {
  private readonly normal: Vector3;

  constructor(
    angle: number,
    private readonly grip_: number,
  ) {
    this.normal = new Vector3(0, Math.cos(angle), Math.sin(angle));
  }

  depth(at: Vector3, out: Vector3): number {
    out.copy(this.normal);
    return at.dot(this.normal);
  }

  grip(): number {
    return this.grip_;
  }
}

/** A ladder laid level along z at `height`, `long` metres, its middle at the origin: two rails and
 * a rung every 28 cm, as `RouteKit` lays one. */
function ladder(height: number, long: number): FallBar[] {
  const bars: FallBar[] = [];
  for (const side of [-1, 1]) {
    bars.push({
      from: new Vector3(side * 0.18, height, -long / 2 - 0.25),
      to: new Vector3(side * 0.18, height, long / 2 + 0.25),
      radius: 0.035,
    });
  }
  for (let rung = 0.14; rung < long; rung += 0.28) {
    bars.push({
      from: new Vector3(-0.18, height, rung - long / 2),
      to: new Vector3(0.18, height, rung - long / 2),
      radius: 0.014,
    });
  }
  return bars;
}

/** The body's points as the skeleton stands at rest, its soles `feet` high, at `x`, `z`, facing
 * −z, or as `turn` turns it about its feet. */
function standing(feet: number, turn: Object3D | null = null): Vector3[] {
  const rig = ClimberRig.rest();
  return FallingBody.POINTS.map(({ bone, at }) => {
    const point = rig.from(bone, at[0], at[1], at[2], new Vector3());
    if (turn !== null) {
      turn.updateMatrixWorld(true);
      point.applyMatrix4(turn.matrixWorld);
    }
    point.y += feet;
    return point;
  });
}

/** The body lying on its back along z, `above` its back. */
function lying(above: number): Vector3[] {
  const turn = new Object3D();
  turn.rotation.set(-Math.PI / 2, 0, 0);
  return standing(above + 0.35, turn);
}

const still: FallStart = { speed: new Vector3(), feet: new Vector3(), head: new Vector3() };

/** Frames of a fall at 60 a second, `seconds` long, each looked at by `each`. */
function fall(
  body: FallingBody,
  seconds: number,
  frame: Omit<FallFrame, "seconds">,
  each: (time: number) => void = () => undefined,
): void {
  for (let time = 0; time < seconds; time += 1 / 60) {
    body.step({ ...frame, seconds: 1 / 60 });
    each(time);
  }
}

/** Every point of the body, in the world. */
function points(body: FallingBody): Vector3[] {
  return FallingBody.POINTS.map((_, index) => body.point(index, new Vector3()));
}

const { AT } = FallingBody;
const between = (body: FallingBody, a: number, b: number): number =>
  body.point(a, new Vector3()).distanceTo(body.point(b, new Vector3()));

/** The nearest two points of segments, by sampling: enough to test a body is clear of a bar. */
function gap(a: Vector3, b: Vector3, c: Vector3, d: Vector3): number {
  let nearest = Infinity;
  for (let i = 0; i <= 20; i += 1) {
    const p = a.clone().lerp(b, i / 20);
    for (let j = 0; j <= 40; j += 1) {
      nearest = Math.min(nearest, p.distanceTo(c.clone().lerp(d, j / 40)));
    }
  }
  return nearest;
}

describe("FallingBody", () => {
  it("keeps its bones their lengths as it tumbles", () => {
    const body = new FallingBody();
    body.start(standing(3), {
      speed: new Vector3(0, 0, -1),
      feet: new Vector3(0, 0, -3),
      head: new Vector3(1, 0, 2),
    });
    const lengths = [
      [AT.hips[0], AT.knees[0], ClimberRig.THIGH],
      [AT.knees[1], AT.ankles[1], ClimberRig.SHIN],
      [AT.shoulders[0], AT.elbows[0], ClimberRig.UPPER_ARM],
      [AT.elbows[1], AT.wrists[1], ClimberRig.FOREARM],
    ] as const;
    let worst = 0;
    fall(
      body,
      3,
      { ground: new Flat(0), bars: [], anchors: [], leash: null, effort: "flail", strength: 0.3 },
      () => {
        for (const [a, b, length] of lengths) {
          worst = Math.max(worst, Math.abs(between(body, a, b) - length));
        }
      },
    );
    expect(worst).toBeLessThan(0.01);
  });

  it("comes to rest lying on the ground, nothing of it in the ground", () => {
    const body = new FallingBody();
    body.start(standing(0.02), { ...still, feet: new Vector3(0, 0, -2.5) });
    const ground = new Flat(0);
    fall(body, 5, { ground, bars: [], anchors: [], leash: null, effort: "limp", strength: 0.04 });
    expect(body.atRest).toBe(true);
    // Lying, not standing: the hips low, and no point far into the ground.
    expect(body.point(AT.hips[0], new Vector3()).y).toBeLessThan(0.45);
    for (const [index, point] of points(body).entries()) {
      expect(point.y).toBeGreaterThan((FallingBody.POINTS[index]?.radius ?? 0) - 0.02);
    }
  });

  it("falls off a ladder past its rungs and rails, not through them", () => {
    const body = new FallingBody();
    const bars = ladder(0, 4);
    // Stood on the ladder's rungs, the boots' soles on them, and slipped off its side.
    body.start(standing(0.03), {
      speed: new Vector3(),
      feet: new Vector3(1.8, 0, 0),
      head: new Vector3(0.3, 0, 0),
    });
    let deepest = 0;
    fall(
      body,
      2,
      { ground: new Flat(-8), bars, anchors: [], leash: null, effort: "flail", strength: 0.3 },
      () => {
        for (const [a, b, radius] of [
          [AT.hips[0], AT.knees[0], 0.08],
          [AT.knees[0], AT.ankles[0], 0.06],
          [AT.hips[1], AT.knees[1], 0.08],
          [AT.knees[1], AT.ankles[1], 0.06],
          [AT.hips[0], AT.hips[1], 0.11],
        ] as const) {
          const from = body.point(a, new Vector3());
          const to = body.point(b, new Vector3());
          for (const bar of bars) {
            deepest = Math.max(deepest, radius + bar.radius - gap(from, to, bar.from, bar.to));
          }
        }
      },
    );
    expect(deepest).toBeLessThan(0.02);
    // Fallen beside the ladder, down below it.
    expect(body.point(AT.hips[0], new Vector3()).y).toBeLessThan(-2);
  });

  it("lands on a ladder's rungs it falls onto, along it", () => {
    const body = new FallingBody();
    body.start(lying(1), still);
    fall(body, 2, {
      ground: new Flat(-8),
      bars: ladder(0, 4),
      anchors: [],
      leash: null,
      effort: "limp",
      strength: 0.1,
    });
    const middle = body.middle(new Vector3());
    expect(middle.y).toBeGreaterThan(0);
    expect(middle.y).toBeLessThan(0.5);
  });

  it("is caught by its cowstail and hangs from it, under the anchor", () => {
    const body = new FallingBody();
    const anchor: FallAnchor = { at: new Vector3(0.4, 2, 0), reach: 0.6 };
    body.start(standing(0.9), { ...still, feet: new Vector3(0, 0, -1) });
    fall(body, 5, {
      ground: new Flat(-20),
      bars: [],
      anchors: [anchor],
      leash: null,
      effort: "hang",
      strength: 0.7,
    });
    const belay = body.point(AT.belay, new Vector3());
    expect(belay.distanceTo(anchor.at)).toBeLessThan(0.63);
    expect(belay.distanceTo(anchor.at)).toBeGreaterThan(0.55);
    // Hanging under it, the weight's middle below the belay loop, still.
    expect(Math.hypot(belay.x - anchor.at.x, belay.z - anchor.at.z)).toBeLessThan(0.15);
    expect(body.middle(new Vector3()).y).toBeLessThan(belay.y);
    expect(body.speed).toBeLessThan(0.2);
  });

  it("hangs upright under its rope, holding on to it, even caught head down", () => {
    const body = new FallingBody();
    const anchor: FallAnchor = { at: new Vector3(0, 2.2, 0), reach: 0.6 };
    // Upside down, the belay loop already at the cowstail's reach under the anchor.
    const turn = new Object3D();
    turn.rotation.set(Math.PI, 0, 0);
    body.start(standing(2.6 + 0.9, turn), still);
    const frame = {
      ground: new Flat(-20),
      bars: [],
      anchors: [anchor],
      leash: null,
      effort: "hang",
      strength: 0.6,
    } as const;
    fall(body, 6, { ...frame, grip: 1 });
    const head = body.point(AT.head, new Vector3());
    const hips = body.point(AT.hips[0], new Vector3());
    expect(head.y - hips.y).toBeGreaterThan(0.35);
    for (const wrist of AT.wrists) {
      expect(body.point(wrist, new Vector3()).distanceTo(anchor.at)).toBeLessThan(0.12);
    }
    expect(body.point(AT.belay, new Vector3()).distanceTo(anchor.at)).toBeLessThan(0.63);
    expect(body.speed).toBeLessThan(0.2);
  });

  it("is pulled after a device put somewhere else at once, not thrown there", () => {
    const ties = new FallTies();
    const device = { at: new Vector3(0, 2, 0), reach: 0.6 };
    expect(ties.follow([device, null], 1 / 60)[0]?.at.y).toBe(2);
    device.at.set(0, -1, 0);
    const moved = ties.follow([device, null], 1 / 60)[0]?.at.y ?? 0;
    expect(2 - moved).toBeCloseTo(FallTies.SPEED / 60, 6);
    for (let frame = 0; frame < 60; frame += 1) {
      ties.follow([device, null], 1 / 60);
    }
    expect(ties.follow([device, null], 1 / 60)[0]?.at.y).toBeCloseTo(-1, 6);
    // A device that leaves its rope, and comes back on it somewhere else, is tied to there.
    expect(ties.follow([null, null], 1 / 60)).toHaveLength(0);
    device.at.set(5, 0, 0);
    expect(ties.follow([null, device], 1 / 60)[0]?.at.x).toBe(5);
    // A fall that begins with the rope further off than the cowstail reaches is tied to where the
    // cowstail reaches towards it, and pulled after it from there.
    ties.loose(new Vector3(5, 2, 0));
    expect(
      ties.follow([null, device], 1 / 60)[0]?.at.distanceTo(new Vector3(5, 1.4, 0)),
    ).toBeLessThan(1e-9);
  });

  it("bends a knee only forward, however it tumbles", () => {
    const body = new FallingBody();
    body.start(standing(4), {
      speed: new Vector3(),
      feet: new Vector3(2, 0, -2),
      head: new Vector3(-1, 0, 2),
    });
    let worst = 0;
    fall(
      body,
      3,
      { ground: new Flat(0), bars: [], anchors: [], leash: null, effort: "limp", strength: 0 },
      () => {
        const across = body
          .point(AT.hips[1], new Vector3())
          .sub(body.point(AT.hips[0], new Vector3()))
          .normalize();
        for (const side of [0, 1] as const) {
          const hip = body.point(AT.hips[side], new Vector3());
          const knee = body.point(AT.knees[side], new Vector3());
          const ankle = body.point(AT.ankles[side], new Vector3());
          // The knee's hinge, (knee − hip) × (ankle − knee), never points to the body's right: the
          // knee stays in front of the plane through the hip and the ankle along the hips' line.
          const plane = ankle.clone().sub(hip).cross(across);
          if (plane.length() < 0.05) {
            continue;
          }
          worst = Math.max(worst, knee.sub(hip).dot(plane.normalize()));
        }
      },
    );
    expect(worst).toBeLessThan(0.035);
  });

  it("slides down a steep slope, and stays on a gentle one", () => {
    const slide = (angle: number): number => {
      const body = new FallingBody();
      const turn = new Object3D();
      turn.rotation.set(-Math.PI / 2 + angle, 0, 0);
      body.start(standing(0.3, turn), still);
      const ground = new Tilted(angle, 0.35);
      const from = body.middle(new Vector3());
      fall(body, 2, { ground, bars: [], anchors: [], leash: null, effort: "limp", strength: 0.1 });
      return body.middle(new Vector3()).distanceTo(from);
    };
    expect(slide(0.1)).toBeLessThan(0.3);
    expect(slide(0.7)).toBeGreaterThan(2);
  });

  it("stays within its leash of where the physics has the climber", () => {
    const body = new FallingBody();
    body.start(standing(0.02), still);
    const leash = { at: new Vector3(3, 0.5, 0), reach: 1 };
    fall(body, 3, {
      ground: new Flat(0),
      bars: [],
      anchors: [],
      leash,
      effort: "limp",
      strength: 0.1,
    });
    expect(body.middle(new Vector3()).distanceTo(leash.at)).toBeLessThan(1.1);
  });

  it("poses the skeleton where its points are", () => {
    const body = new FallingBody();
    body.start(standing(3), {
      speed: new Vector3(),
      feet: new Vector3(1, 0, -2),
      head: new Vector3(0, 0, 1),
    });
    fall(body, 0.6, {
      ground: new Flat(0),
      bars: [],
      anchors: [],
      leash: null,
      effort: "flail",
      strength: 0.3,
    });
    const root = new Object3D();
    const { stance, look } = body.place(root);
    root.updateMatrixWorld(true);
    const rig = new ClimberRig();
    rig.pose(stance, { ...ClimberRig.STILL, look });
    const world = (bone: number, at: readonly [number, number, number]): Vector3 =>
      root.localToWorld(rig.from(bone, at[0], at[1], at[2], new Vector3()));
    const off = (index: number): number => {
      const { bone, at } = FallingBody.POINTS[index] ?? { bone: 0, at: [0, 0, 0] as const };
      return world(bone, at).distanceTo(body.point(index, new Vector3()));
    };
    expect(off(AT.hips[0])).toBeLessThan(0.02);
    expect(off(AT.belay)).toBeLessThan(0.02);
    expect(off(AT.neck)).toBeLessThan(0.06);
    expect(off(AT.ankles[0])).toBeLessThan(0.03);
    expect(off(AT.ankles[1])).toBeLessThan(0.03);
    expect(off(AT.wrists[0])).toBeLessThan(0.07);
    expect(off(AT.wrists[1])).toBeLessThan(0.07);
    expect(off(AT.head)).toBeLessThan(0.12);
  });

  it("falls the same way twice", () => {
    const run = (): Vector3[] => {
      const body = new FallingBody();
      body.start(standing(2), {
        speed: new Vector3(0.5, 0, 0),
        feet: new Vector3(0, 0, -2),
        head: new Vector3(),
      });
      fall(body, 2, {
        ground: new Flat(0),
        bars: ladder(1, 3),
        anchors: [],
        leash: null,
        effort: "flail",
        strength: 0.3,
      });
      return points(body);
    };
    expect(run()).toEqual(run());
  });
});
