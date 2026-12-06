import { describe, expect, it } from "vitest";

import { SimulationClock } from "../simulation";
import type { ClimberId, GameAction } from "../simulation";
import type { Gear } from "./climber";
import { Slope } from "./slope";
import type { SlopeLayout } from "./slope-physics";
import { Climb } from "./testing/climb";
import { TestMountain } from "./testing/test-mountain";

const { walk, clip, unclip } = Climb;
const CALM = TestMountain.CALM;

/** The steps in `seconds`. */
const steps = (seconds: number): number => Math.round(seconds * SimulationClock.STEPS_PER_SECOND);

/** A walk across the glacier, its `share` of the walk, as far as `to` (#338). */
const across = (climber: ClimberId, share: number, to: number): GameAction => ({
  kind: "across",
  climber,
  share,
  to,
});
const haul = (climber: ClimberId, held: boolean): GameAction => ({ kind: "haul", climber, held });
const swing = (climber: ClimberId, x: number, y: number): GameAction => ({
  kind: "tool",
  climber,
  tool: "ice-axe",
  x,
  y,
});

/** Anna alone on `TestMountain.FLAT`, `along` it, a fixed rope along it from 5 m to 60 if asked. */
const onTheFlat = (along: number, { roped = false } = {}): SlopeLayout =>
  TestMountain.FLAT.layout(
    [{ id: "anna", along }],
    roped ? [{ id: "fixed", from: 5, to: 60, length: 56 }] : [],
  );

/** Anna on the flat before `TestMountain.WALL`'s wall, 10 m high at 20 m along the ground, with a
 * ladder up it and two tools in her pack. */
const atTheWall = (along: number, ladder: boolean): SlopeLayout =>
  TestMountain.WALL.layout(
    [{ id: "anna", along, gear: { jumar: true, tools: 2 } }],
    [],
    ladder ? [{ id: "ladder", from: 20, to: 30 }] : [],
  );

/** The jumar and the axe, and the kits a rescuer carries. */
const RESCUER: Gear = { jumar: true, tools: 1, firstAid: true, rescueKit: true };

/**
 * Free movement in the shared simulation (#338): a climber's place across the glacier is the
 * physics', as their place along the ground is, so every player in a room sees them there, and a
 * save keeps it. The player's game says how far the glacier is clear; the physics walks them
 * there at their own pace, and keeps the route's ladders, faces, ropes and tents on the trail.
 */
describe("Walking across the glacier (#338)", () => {
  it("walks across at the pace of the level, as far as the glacier is clear, and stays there", () => {
    const climb = new Climb(CALM, onTheFlat(10));
    climb.play(steps(1), [across("anna", 1, 3)]);
    const afterASecond = climb.physics.climber("anna");
    climb.play(steps(5));
    const there = climb.physics.climber("anna");

    expect(afterASecond).toMatchObject({ x: 10, onTrail: true, across: 1, moving: true });
    expect(afterASecond.side).toBeCloseTo(1, 9);
    expect(there).toMatchObject({ x: 10, side: 3, onTrail: false, across: 0, moving: false });
  });

  it("goes the way a walk along and one across make together, sharing the pace between them", () => {
    const climb = new Climb(CALM, onTheFlat(10));
    climb.play(steps(1), [walk("anna", "right"), across("anna", 0.6, 50)]);
    const anna = climb.physics.climber("anna");

    expect(anna.x).toBeCloseTo(10.8, 9);
    expect(anna.side).toBeCloseTo(0.6, 9);
  });

  it("stops at a share of nought, at a turn to face out of the slope, and once let go", () => {
    const stopped = new Climb(CALM, onTheFlat(10));
    const turned = new Climb(CALM, onTheFlat(10));
    stopped.play(steps(1), [across("anna", -1, -5)]);
    turned.play(steps(1), [across("anna", -1, -5)]);
    stopped.play(steps(2), [across("anna", 0, 0)]);
    turned.play(steps(2), [{ kind: "turn", climber: "anna", toward: "viewer" }]);

    for (const climb of [stopped, turned]) {
      const anna = climb.physics.climber("anna");
      expect(anna).toMatchObject({ across: 0, moving: false });
      expect(anna.side).toBeCloseTo(-1, 9);
    }
  });

  it("goes no further than the valley's walls", () => {
    const climb = new Climb(CALM, onTheFlat(10));
    climb.play(steps(Slope.VALLEY + 10), [across("anna", 1, 1000)]);

    expect(climb.physics.climber("anna").side).toBe(Slope.VALLEY);
  });

  it("is held within a cowstail's reach of the rope it's clipped to, and goes on unclipped", () => {
    const climb = new Climb(CALM, onTheFlat(10, { roped: true }));
    climb.play(1, [clip("anna", "second")]);
    climb.play(steps(5), [across("anna", 1, 5)]);
    const right = climb.physics.climber("anna");
    climb.play(steps(5), [across("anna", -1, -5)]);
    const left = climb.physics.climber("anna");
    climb.play(steps(6), [unclip("anna", "second"), across("anna", -1, -5)]);
    const free = climb.physics.climber("anna");
    climb.play(1, [clip("anna", "second")]);

    const { cowstail } = CALM;
    expect(right.side).toBeCloseTo(Slope.ROPE_SIDE + cowstail, 9);
    expect(right).toMatchObject({ heldBack: "cowstail", second: "fixed" });
    expect(left.side).toBeCloseTo(Slope.ROPE_SIDE - cowstail, 9);
    expect(free).toMatchObject({ side: -5, second: null, heldBack: null });
    // Out of a cowstail's reach of it, no rope takes a clip.
    expect(climb.physics.climber("anna").second).toBeNull();
    expect(climb.physics.ropeWithin("anna")).toBeNull();
  });

  it("keeps where they stand across the glacier, and their walk across it, through a save", () => {
    const climb = new Climb(CALM, onTheFlat(10));
    climb.play(steps(1), [across("anna", 1, 4)]);
    const resumed = new Climb(CALM, climb.expedition.save());
    climb.play(steps(1));
    resumed.play(steps(1));

    expect(resumed.physics.climber("anna")).toEqual(climb.physics.climber("anna"));
    expect(climb.physics.climber("anna").side).toBeCloseTo(2, 9);
  });
});

describe("Off the trail (#338)", () => {
  it("takes no ladder: they're on the trail's middle, which takes whoever steps on from beside it onto it", () => {
    const off = new Climb(CALM, atTheWall(15, true));
    const beside = new Climb(CALM, atTheWall(15, true));
    off.play(steps(3), [across("anna", 1, 3)]);
    beside.play(steps(1), [across("anna", 1, 1)]);
    off.play(steps(8), [walk("anna", "right")]);
    beside.play(steps(6), [walk("anna", "right")]);
    beside.play(steps(1), [walk("anna", "up")]);

    expect(off.physics.climber("anna")).toMatchObject({ x: 20, y: 0, ladder: null, side: 3 });
    expect(beside.physics.climber("anna")).toMatchObject({ ladder: "ladder", side: 0 });
  });

  it("stops at an edge, where on the trail a step would go off it", () => {
    const off = new Climb(CALM, TestMountain.CREVASSE.layout([{ id: "anna", along: 15 }]));
    const on = new Climb(CALM, TestMountain.CREVASSE.layout([{ id: "anna", along: 15 }]));
    off.play(steps(3), [across("anna", -1, -3)]);
    off.play(steps(8), [walk("anna", "right")]);
    on.play(steps(8), [walk("anna", "right")]);

    expect(off.physics.climber("anna")).toMatchObject({ x: 20, y: 0, falling: false, falls: [] });
    expect(on.physics.climber("anna").falls).toHaveLength(1);
  });

  it("swings no tool at a face of ice: the route's faces are on the trail", () => {
    const off = new Climb(CALM, atTheWall(18, false));
    off.play(steps(2), [across("anna", 1, 2)]);
    off.play(steps(5), [walk("anna", "right")]);
    off.play(1, [swing("anna", 20, 2)]);

    expect(off.physics.climber("anna")).toMatchObject({ x: 20, onIce: false, picks: [] });
  });
});

describe("A casualty across the glacier (#338)", () => {
  /** Anna down with a broken leg, 4 m off the trail; Boris on its middle, level with her, with a
   * rescuer's kits, holding the haul. */
  const downOffTheTrail = (): Climb => {
    const climb = new Climb(
      CALM,
      TestMountain.FLAT.layout([
        { id: "anna", along: 20 },
        { id: "boris", along: 19.5, gear: RESCUER },
      ]),
    );
    climb.play(steps(4), [across("anna", 1, 4)]);
    climb.physics.injure("anna", { part: "leg", kind: "fracture" }, 1);
    climb.play(steps(2), [haul("boris", true)]);
    return climb;
  };

  it("is treated only by a rescuer who comes across to where they lie", () => {
    const climb = downOffTheTrail();
    const fromTheTrail = climb.physics.climber("boris");
    climb.play(steps(3.5), [haul("boris", false), across("boris", 1, 3.5)]);
    climb.play(steps(3.2), [haul("boris", true)]);

    expect(fromTheTrail.helping).toBeNull();
    expect(climb.physics.climber("anna").injuries).toMatchObject([{ splinted: true }]);
  });

  it("goes where the rescuer goes on their back, across the glacier too, and is set down there", () => {
    const climb = downOffTheTrail();
    climb.play(steps(3.5), [haul("boris", false), across("boris", 1, 3.5)]);
    climb.play(steps(4.3), [haul("boris", true)]);
    const lifted = climb.physics.climber("anna");
    // At the carry's half of Boris's stride: 3.5 m in 7 s.
    climb.play(steps(7.5), [haul("boris", false), across("boris", -1, 0)]);
    const carried = climb.physics.climber("anna");
    climb.play(steps(1.1), [haul("boris", true)]);
    climb.play(1, [haul("boris", false)]);

    expect(lifted).toMatchObject({ carriedBy: "boris", side: 3.5, onTrail: false });
    expect(carried).toMatchObject({ carriedBy: "boris", side: 0, onTrail: true });
    expect(climb.physics.climber("anna")).toMatchObject({ carriedBy: null, down: true, side: 0 });
  });
});
