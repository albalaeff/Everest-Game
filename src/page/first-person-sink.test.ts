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

  /** The walks across the glacier it was sent: each one's share, and how far it goes. */
  get acrosses(): readonly { readonly share: number; readonly to: number }[] {
    return this.actions.flatMap((action) =>
      action.kind === "across" ? [{ share: action.share, to: action.to }] : [],
    );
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

/** A footing that says what it's set to: whether the way along is clear, and how far the way
 * across is to the right and to the left. */
class SetFooting {
  onLine = false;
  offTrail = false;
  clear = true;
  right = 4;
  left = -4;

  clearAlong(): boolean {
    return this.clear;
  }

  reach(way: 1 | -1): number {
    return way > 0 ? this.right : this.left;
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
    first.update();
    first.update();
    steering.ahead = "up-right";
    first.update();
    first.update();
    expect(heard.walks).toEqual(["right", "up-right"]);
  });

  it("walks across on a push to a side, as far as the way is clear, and nowhere along", () => {
    const { first, heard } = sink();
    first.send(walk("right"));
    first.update();
    first.update();
    first.send(walk("left"));
    first.update();
    first.send(walk("stop"));
    first.update();
    expect(heard.acrosses).toEqual([
      { share: 1, to: 4 },
      { share: -1, to: -4 },
      { share: 0, to: 0 },
    ]);
    expect(heard.walks).toEqual([]);
  });

  it("walks where they look: looking aside, a push forward walks across the trail", () => {
    const { first, heard, look } = sink();
    look.yaw = -Math.PI / 2;
    first.send(walk("up"));
    first.update();
    expect(heard.walks).toEqual([]);
    expect(heard.acrosses).toEqual([{ share: 1, to: 4 }]);
  });

  it("walks along and across at once, on the way they look, when they look between", () => {
    const { first, heard, look } = sink();
    look.yaw = -Math.PI / 6;
    first.send(walk("up"));
    first.update();
    expect(heard.walks).toEqual(["right"]);
    // The share of the walk across is the sine of the way's angle with the route.
    expect(heard.acrosses).toEqual([{ share: 0.5, to: 4 }]);
  });

  it("walks along the route alone, looking a hair off it, and sends a turn of the look in steps", () => {
    const { first, heard, look } = sink();
    look.yaw = -0.05;
    first.send(walk("up"));
    look.yaw = -Math.PI / 6;
    first.update();
    look.yaw = -Math.PI / 6 - 0.01;
    first.update();
    look.yaw = -Math.PI / 4;
    first.update();
    expect(heard.walks).toEqual(["right"]);
    expect(heard.acrosses).toEqual([
      { share: 0.5, to: 4 },
      { share: 11 / 16, to: 4 },
    ]);
  });

  it("sends the walk across again once the way is clear further, and at once where it's nearer", () => {
    const { first, heard, footing } = sink();
    first.send(walk("right"));
    footing.right = 4.5;
    first.update();
    footing.right = 5.25;
    first.update();
    footing.right = 5.125;
    first.update();
    expect(heard.acrosses).toEqual([
      { share: 1, to: 4 },
      { share: 1, to: 5.25 },
      { share: 1, to: 5.125 },
    ]);
  });

  it("stops along the route where something's in the way, and slides along it across", () => {
    const { first, heard, footing, look } = sink();
    footing.clear = false;
    look.yaw = -Math.PI / 4;
    first.send(walk("up"));
    first.update();
    expect(heard.walks).toEqual([]);
    expect(heard.acrosses).toEqual([{ share: 11 / 16, to: 4 }]);
  });

  it("off the trail, leaves the route's walls and ladders to it", () => {
    const { first, heard, footing, steering } = sink();
    footing.offTrail = true;
    steering.ahead = "up-right";
    first.send(walk("up"));
    first.update();
    expect(heard.walks).toEqual([]);
    footing.offTrail = false;
    first.update();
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
    expect(heard.acrosses).toEqual([]);
  });

  it("does nothing on the old picture's turn to face the viewer", () => {
    const { first, heard, look } = sink();
    first.send({ kind: "turn", climber: "player", toward: "viewer" });
    first.update();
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
