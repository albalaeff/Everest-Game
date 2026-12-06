import type { ActionSink, PlayerAction } from "../input/player-action";
import type { SeenClimber, SlopePoint, SlopeView } from "../input/slope-view";
import type { ClimberId, Hand, Tool, Walk } from "../simulation";

/**
 * The slope as the controls see it in first person: the camera's, but nobody on it faces a way
 * along it, so a push to a side is a step that way (`FirstPersonSink`), never the old picture's
 * turn to face the viewer first (#235).
 */
export class FirstPersonSlope implements SlopeView {
  constructor(private readonly slope: SlopeView) {}

  get climber(): SeenClimber {
    // The way they face, and whether to the viewer, left out.
    // eslint-disable-next-line @typescript-eslint/no-unused-vars
    const { facing, towardViewer, ...seen } = this.slope.climber;
    return seen;
  }

  at(screenX: number, screenY: number): SlopePoint {
    return this.slope.at(screenX, screenY);
  }

  ahead(tool: Tool["tool"]): SlopePoint {
    return this.slope.ahead(tool);
  }
}

/** What works a push out into a walk where the climber stands: `RouteSteering` does. */
export interface Steering {
  direction(climber: ClimberId, forward: boolean, lookWay: 1 | -1): Walk["direction"];
}

/** Where the player stands across the glacier, as the physics has them, and the glacier's
 * ground around them as the picture has it (`PlayerFooting`). */
export interface Footing {
  /** Held on the route's line: on a ladder, a face, the rope or in the air. */
  readonly onLine: boolean;
  /** Off the trail, where the route's walls and ladders aren't theirs. */
  readonly offTrail: boolean;
  /** Whether a step along the route `way` is clear where they stand across it. */
  clearAlong(way: 1 | -1): boolean;
  /** How far to the right of the trail's middle a walk across it `way` goes before something's
   * in the way, a few metres on at the most. */
  reach(way: 1 | -1): number;
}

/** What the sink reads of the 3D picture: which way along the route the player's body faces,
 * the head it turns, where it's turned, the way the route heads where they stand, and where
 * they stand across it. */
export interface FirstPersonView {
  readonly way: 1 | -1;
  readonly look: { readonly yaw: number; turn(left: number, up: number): void };
  /** The way the route heads up where the player stands, as a yaw. */
  readonly heading: number;
  readonly footing: Footing;
  /** The tool the player's hand goes to where they look, and the point of the slope it's put
   * at: the ice axe at the ice in front of them, the crampons at their feet; none where they look
   * at nothing in reach. A swing of `hand`'s goes in as far to the side as they look (#344). */
  aim(hand?: Hand): Pick<Tool, "tool" | "x" | "y"> | null;
}

/**
 * The player's actions in first person, between the controls and the game (#311): W, A, S and D
 * walk where the climber looks and to the sides, the mouse looks. A push is split where the
 * climber stands: what goes along the route is the walk the game hears (`Steering`), sent again
 * each time that changes while the push is held, on the ground, onto a ladder, up it; what goes
 * across it is the walk across the glacier the game hears (`Across`, #338), off the trail and
 * back, as far as the picture's ground finds the way clear: the physics walks both, so every
 * player in a room sees the climber where they stand, and a save keeps it. Its share is sent
 * again when the way they look turns it, and how far it goes when the ground ahead of them
 * changes. Off the trail a tower, a crevasse or a step too steep for the feet stops them, and so
 * do the route's walls and ladders, which are the trail's. On a ladder, a face or the rope,
 * forward is up it and back is down, as ever. A turn to face the viewer has nobody to face, and
 * does nothing. A tool goes where they look: the ice axe into the ice in front of them, the
 * crampons at their feet, with the hand the mouse's button named (#344). Everything else goes on
 * as it is.
 */
export class FirstPersonSink implements ActionSink {
  /** How much of a push must go along the route for the climber to walk it: less, and they
   * walk across it alone. */
  private static readonly ALONG = 0.5;
  /** The steps a walk's share across goes in, and the least share that walks across at all: a
   * look a hair off the route walks along it. */
  private static readonly SHARES = 16;
  private static readonly LEAST = 0.1;
  /** How much further the way across is clear, in metres, before it's sent again; any nearer, it
   * is at once. */
  private static readonly FURTHER = 1;
  private static readonly NEARER = 0.05;

  /** The push held: forward (1) or back (−1), and to the right (1) or the left (−1). */
  private forward: 1 | 0 | -1 = 0;
  private strafe: 1 | 0 | -1 = 0;
  private sent: Walk["direction"] = "stop";
  /** The walk across last sent: its share, and how far it goes. */
  private sentShare = 0;
  private sentTo = 0;

  constructor(
    private readonly next: ActionSink,
    private readonly steering: Steering,
    private readonly climber: ClimberId,
    private readonly view: FirstPersonView,
  ) {}

  send(action: PlayerAction): void {
    if (action.kind === "turn" && action.climber === this.climber) {
      // The old picture's push back the way they came: through their own eyes, nobody to face.
      return;
    }
    if (action.kind === "tool" && action.climber === this.climber) {
      // A click swings the tool where the climber looks, wherever on the old picture it fell,
      // with the hand its button named (#344); looking at nothing in reach, it swings nothing.
      const aim = this.view.aim(action.hand);
      if (aim !== null) {
        this.next.send({ ...action, ...aim });
      }
      return;
    }
    if (action.kind !== "walk" || action.climber !== this.climber) {
      this.next.send(action);
      return;
    }
    const { direction } = action;
    this.forward = direction.startsWith("up") ? 1 : direction.startsWith("down") ? -1 : 0;
    this.strafe = direction.endsWith("right") ? 1 : direction.endsWith("left") ? -1 : 0;
    this.update();
  }

  /** A frame: the walk along the route the push held takes, and the walk across it, as the
   * ground the climber has come to has it, each sent if it isn't the one sent last. */
  update(): void {
    const { direction, share } = this.split();
    if (direction !== this.sent) {
      this.sent = direction;
      this.next.send({ kind: "walk", climber: this.climber, direction });
    }
    this.across(share);
  }

  /** The walk across the glacier at `share` of the walk, sent where it changed: as far as the
   * way is clear, sent again once it's clear further, or at once where it's nearer. */
  private across(share: number): void {
    if (share === 0) {
      if (this.sentShare !== 0) {
        this.sentShare = 0;
        this.next.send({ kind: "across", climber: this.climber, share: 0, to: 0 });
      }
      return;
    }
    const way = share > 0 ? 1 : -1;
    const to = this.view.footing.reach(way);
    const gained = (to - this.sentTo) * way;
    const fresh =
      share !== this.sentShare ||
      gained < -FirstPersonSink.NEARER ||
      gained > FirstPersonSink.FURTHER;
    if (fresh) {
      this.sentShare = share;
      this.sentTo = to;
      this.next.send({ kind: "across", climber: this.climber, share, to });
    }
  }

  /** The push held, split into the walk along the route and the share of it across. */
  private split(): { readonly direction: Walk["direction"]; readonly share: number } {
    const { forward, strafe, view } = this;
    const { footing } = view;
    if (forward === 0 && strafe === 0) {
      return { direction: "stop", share: 0 };
    }
    if (footing.onLine) {
      // On a ladder, a face or the rope: forward is up it, back down, as the route goes.
      return {
        direction:
          forward === 0 ? "stop" : this.steering.direction(this.climber, forward > 0, view.way),
        share: 0,
      };
    }
    // The way the push goes, as a yaw: the look's, turned to the right by a push to the right.
    const going = view.look.yaw - Math.atan2(strafe, forward);
    const along = Math.cos(going - view.heading);
    const right = FirstPersonSink.share(-Math.sin(going - view.heading));
    if (Math.abs(along) < FirstPersonSink.ALONG) {
      return { direction: "stop", share: Math.sign(right) };
    }
    const way = along > 0 ? 1 : -1;
    const walk = this.steering.direction(this.climber, true, way);
    const level = walk === "left" || walk === "right";
    if ((footing.offTrail && !level) || !footing.clearAlong(way)) {
      // Something's in the way along the route: they slide along it, across.
      return { direction: "stop", share: right };
    }
    return { direction: walk, share: right };
  }

  /** A share of the walk across, in its steps: none for a hair's. */
  private static share(right: number): number {
    const { SHARES, LEAST } = FirstPersonSink;
    return Math.abs(right) < LEAST ? 0 : Math.round(right * SHARES) / SHARES;
  }
}
