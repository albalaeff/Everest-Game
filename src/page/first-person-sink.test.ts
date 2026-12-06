import { describe, expect, it } from "vitest";

import type { PlayerAction } from "../input/player-action";
import type { Hand, Tool, Walk } from "../simulation";
import { FirstPersonSink, FirstPersonSlope } from "./first-person-sink";

/** What the game was sent, in order. */
class Heard {
  readonly actions: PlayerAction[] = [];

  send(action: PlayerAction): void {
    this.actions.push(action);
  }

  get walks(): readonly string[] {
    return this.actions.flatMap((action) => (action.kind === "walk" ? [action.direction] : []));
  }
}

/** A steering that says what it's set to, for a push up the route, and the opposite for one
 * down it. */
class SetSteering {
  ahead: Walk["direction"] = "right";
  back: Walk["direction"] = "left";

  direction(_climber: string, forward: boolean, lookWay: 1 | -1): Walk["direction"] {
    return forward === lookWay > 0 ? this.ahead : this.back;
  }
}

/** A footing that keeps the metres it was stepped across, and says what it's set to. */
class SetFooting {
  onLine = false;
  offTrail = false;
  speed = 0.5;
  clear = true;
  readonly steps: number[] = [];

  clearAlong(): boolean {
    return this.clear;
  }

  step(metres: number): void {
    this.steps.push(metres);
  }

  /** How far across it was stepped, all told. */
  get across(): number {
    return this.steps.reduce((sum, metres) => sum + metres, 0);
  }
}

/** A sink between the controls and a game that keeps what it hears, a steering and a footing
 * to set, and a look to turn: the route heads up the valley, where a yaw of 0 looks. */
function sink(): {
  readonly first: FirstPersonSink;
  readonly heard: Heard;
  readonly steering: SetSteering;
  readonly footing: SetFooting;
  readonly look: { yaw: number; turn(left: number, up: number): void };
  /** Where the climber looks from now on: at the ice, or at nothing in reach. */
  readonly aimAt: (aimed: Pick<Tool, "tool" | "x" | "y"> | null) => void;
  /** The hand each aim was for, none for a tool swung by no hand's button. */
  readonly aimedWith: (Hand | undefined)[];
} {
  const heard = new Heard();
  const steering = new SetSteering();
  const footing = new SetFooting();
  const aimedWith: (Hand | undefined)[] = [];
  let aimed: Pick<Tool, "tool" | "x" | "y"> | null = { tool: "ice-axe", x: 12.3, y: 5.5 };
  const look = {
    yaw: 0,
    turn(left: number): void {
      this.yaw += left;
    },
  };
  const view = {
    way: 1 as const,
    look,
    heading: 0,
    footing,
    aim: (hand?: Hand) => {
      aimedWith.push(hand);
      return aimed;
    },
  };
  return {
    first: new FirstPersonSink(heard, steering, "player", view),
    heard,
    steering,
    footing,
    look,
    aimAt: (next): void => {
      aimed = next;
    },
    aimedWith,
  };
}

const walk = (direction: Walk["direction"]): PlayerAction => ({
  kind: "walk",
  climber: "player",
  direction,
});

describe("the player's pushes in first person", () => {
  it("walks forward on a push up, back on a push down, and stops when it's let go", () => {
    const { first, heard } = sink();
    first.send(walk("up"));
    first.send(walk("stop"));
    first.send(walk("down"));
    first.send(walk("stop"));
    expect(heard.walks).toEqual(["right", "stop", "left", "stop"]);
  });

  it("sends the walk again when the ground under a held push changes: onto a ladder, up it", () => {
    const { first, heard, steering } = sink();
    first.send(walk("up"));
    first.update(1 / 60);
    first.update(1 / 60);
    steering.ahead = "up-right";
    first.update(1 / 60);
    first.update(1 / 60);
    expect(heard.walks).toEqual(["right", "up-right"]);
  });

  it("steps to a side on a push to it, as fast as they walk, and walks nowhere along", () => {
    const { first, heard, footing } = sink();
    first.send(walk("right"));
    first.update(0.5);
    first.update(0.5);
    expect(footing.across).toBeCloseTo(0.5, 9);
    first.send(walk("left"));
    first.update(1);
    expect(footing.across).toBeCloseTo(0, 9);
    expect(heard.walks).toEqual([]);
  });

  it("walks where they look: looking aside, a push forward steps across the trail", () => {
    const { first, heard, footing, look } = sink();
    look.yaw = -Math.PI / 2;
    first.send(walk("up"));
    first.update(1);
    expect(heard.walks).toEqual([]);
    expect(footing.across).toBeCloseTo(0.5, 9);
  });

  it("walks along and across at once, on the way they look, when they look between", () => {
    const { first, heard, footing, look } = sink();
    look.yaw = -Math.PI / 6;
    first.send(walk("up"));
    first.update(1);
    expect(heard.walks).toEqual(["right"]);
    // Along at the walk's pace, and across as far as the look's way goes for it.
    expect(footing.across).toBeCloseTo(0.5 * Math.tan(Math.PI / 6), 9);
  });

  it("stops along the route where something's in the way, and slides along it across", () => {
    const { first, heard, footing, look } = sink();
    footing.clear = false;
    look.yaw = -Math.PI / 4;
    first.send(walk("up"));
    first.update(1);
    expect(heard.walks).toEqual([]);
    expect(footing.across).toBeCloseTo(0.5 * Math.sin(Math.PI / 4), 9);
  });

  it("off the trail, leaves the route's walls and ladders to it", () => {
    const { first, heard, footing, steering } = sink();
    footing.offTrail = true;
    steering.ahead = "up-right";
    first.send(walk("up"));
    first.update(0.1);
    expect(heard.walks).toEqual([]);
    footing.offTrail = false;
    first.update(0.1);
    expect(heard.walks).toEqual(["up-right"]);
  });

  it("on a ladder or the rope, walks up it forward and down it back, and never across", () => {
    const { first, heard, footing, look } = sink();
    footing.onLine = true;
    look.yaw = -1;
    first.send(walk("up-right"));
    first.send(walk("down"));
    first.send(walk("right"));
    expect(heard.walks).toEqual(["right", "left", "stop"]);
    expect(footing.across).toBe(0);
  });

  it("does nothing on the old picture's turn to face the viewer", () => {
    const { first, heard, look } = sink();
    first.send({ kind: "turn", climber: "player", toward: "viewer" });
    first.update(0.25);
    expect(heard.actions).toEqual([]);
    expect(look.yaw).toBe(0);
  });

  it("puts a tool where the climber looks, wherever the click fell", () => {
    const { first, heard } = sink();
    first.send({ kind: "tool", climber: "player", tool: "crampons", x: -40, y: 900 });
    expect(heard.actions).toEqual([
      { kind: "tool", climber: "player", tool: "ice-axe", x: 12.3, y: 5.5 },
    ]);
  });

  it("swings it with the hand the mouse's button named, aimed for that hand (#344)", () => {
    const { first, heard, aimedWith } = sink();
    first.send({ kind: "tool", climber: "player", tool: "ice-axe", x: -40, y: 900, hand: "right" });
    first.send({ kind: "tool", climber: "player", tool: "crampons", x: 1, y: 2 });
    expect(heard.actions).toEqual([
      { kind: "tool", climber: "player", tool: "ice-axe", x: 12.3, y: 5.5, hand: "right" },
      { kind: "tool", climber: "player", tool: "ice-axe", x: 12.3, y: 5.5 },
    ]);
    expect(aimedWith).toEqual(["right", undefined]);
  });

  it("swings nothing while the climber looks at nothing in reach", () => {
    const { first, heard, aimAt } = sink();
    aimAt(null);
    first.send({ kind: "tool", climber: "player", tool: "ice-axe", x: 1, y: 2, hand: "left" });
    expect(heard.actions).toEqual([]);
  });

  it("passes everything else on as it is", () => {
    const { first, heard } = sink();
    const clip: PlayerAction = { kind: "clip", climber: "player", cowstail: "first" };
    const panel: PlayerAction = { kind: "panel", panel: "devices" };
    first.send(clip);
    first.send(panel);
    expect(heard.actions).toEqual([clip, panel]);
  });
});

describe("the slope as the controls see it in first person", () => {
  it("has nobody facing a way along it, so a push to a side is never a turn first (#235)", () => {
    const climber = {
      x: 3,
      y: 4,
      first: "rope-1",
      second: null,
      facing: 1 as const,
      towardViewer: false,
      ladder: null,
      sheltered: true,
    };
    const slope = new FirstPersonSlope({
      climber,
      at: (x, y) => ({ x, y }),
      ahead: () => ({ x: 7, y: 8 }),
    });
    expect(slope.climber).toEqual({
      x: 3,
      y: 4,
      first: "rope-1",
      second: null,
      ladder: null,
      sheltered: true,
    });
    expect(slope.at(1, 2)).toEqual({ x: 1, y: 2 });
    expect(slope.ahead("ice-axe")).toEqual({ x: 7, y: 8 });
  });
});
