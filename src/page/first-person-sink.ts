import type { ActionSink, PlayerAction } from "../input/player-action";
import type { ClimberId, Hand, Tool, Walk } from "../simulation";

/** What works a push out into a walk where the climber stands: `RouteSteering` does. */
export interface Steering {
  direction(climber: ClimberId, forward: boolean, lookWay: 1 | -1): Walk["direction"];
}

/** What the sink reads of the 3D picture: which way along the route the player's body faces,
 * and the head it turns. */
export interface FirstPersonView {
  readonly way: 1 | -1;
  readonly look: { turn(left: number, up: number): void };
  /** The tool the player's hand goes to where they look, and the point of the slope it's put
   * at: the ice axe at the ice in front of them, the crampons at their feet; none where they look
   * at nothing in reach. A swing of `hand`'s goes in as far to the side as they look (#344). */
  aim(hand?: Hand): Pick<Tool, "tool" | "x" | "y"> | null;
}

/**
 * The player's actions in first person, between the controls and the game (#311). The controls
 * push one of eight ways, as the slope seen from the side wants them; through the climber's own
 * eyes a push up is forward, the way they look along the route, a push down is back, and a push
 * to a side turns their head, so the keys alone, or a phone's stick, both walk and look. The
 * game hears the walk the push comes to where the climber stands (`Steering`), again each
 * time that changes while the push is held: on the ground, onto a ladder, up it. A turn to face
 * the viewer has nobody to face, and turns the head instead. A tool goes where they look: the
 * ice axe into the ice in front of them, the crampons at their feet, with the hand the
 * mouse's button named (#344). Everything else goes on as it is.
 */
export class FirstPersonSink implements ActionSink {
  /** Radians a second a held push to a side turns the head. */
  private static readonly TURN = 1.7;

  private push: "forward" | "back" | null = null;
  private turning: 1 | 0 | -1 = 0;
  private sent: Walk["direction"] = "stop";

  constructor(
    private readonly next: ActionSink,
    private readonly steering: Steering,
    private readonly climber: ClimberId,
    private readonly facing: () => 1 | -1,
    private readonly view: FirstPersonView,
  ) {}

  send(action: PlayerAction): void {
    if (action.kind === "turn" && action.climber === this.climber) {
      // The push went back the way they came, across the old picture: to the left facing up
      // the route, and to the right facing down it.
      this.turning = this.facing() > 0 ? 1 : -1;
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
    this.push = direction.startsWith("up")
      ? "forward"
      : direction.startsWith("down")
        ? "back"
        : null;
    this.turning = direction.endsWith("left") ? 1 : direction.endsWith("right") ? -1 : 0;
    this.update(0);
  }

  /** A frame, `seconds` after the last: the head turns while a push to a side is held, and the
   * walk follows the ground the climber has come to. */
  update(seconds: number): void {
    if (this.turning !== 0 && seconds > 0) {
      this.view.look.turn(this.turning * FirstPersonSink.TURN * seconds, 0);
    }
    const direction =
      this.push === null
        ? "stop"
        : this.steering.direction(this.climber, this.push === "forward", this.view.way);
    if (direction !== this.sent) {
      this.sent = direction;
      this.next.send({ kind: "walk", climber: this.climber, direction });
    }
  }
}
