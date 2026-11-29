import type { Tool } from "../../simulation";
import type { Pad } from "../gamepad-source";
import type { KeyPress } from "../keyboard-source";
import type { ActionSink, PlayerAction } from "../player-action";
import type { PointerPress } from "../pointer-source";
import type { ScreenSize, SeenClimber, SlopePoint, SlopeView } from "../slope-view";

/** A plain mapping of the screen onto the slope, a hundred pixels a metre from the screen's
 * middle, with the climber wherever a test puts them, clipped or not. */
export class FakeSlopeView implements SlopeView {
  private static readonly PIXELS_PER_METRE = 100;
  private static readonly TOOL_REACH_METRES = 1;

  climber: SeenClimber = { x: 0, y: 0, first: null, second: null };

  constructor(private readonly screen: ScreenSize) {}

  at(screenX: number, screenY: number): SlopePoint {
    const { innerWidth, innerHeight } = this.screen;
    return {
      x: (screenX - innerWidth / 2) / FakeSlopeView.PIXELS_PER_METRE,
      y: (innerHeight / 2 - screenY) / FakeSlopeView.PIXELS_PER_METRE,
    };
  }

  ahead(tool: Tool["tool"]): SlopePoint {
    const reach = FakeSlopeView.TOOL_REACH_METRES;
    return { x: this.climber.x + reach, y: this.climber.y + (tool === "ice-axe" ? reach : -reach) };
  }
}

/** Keeps what the game would receive. */
export class HeardActions implements ActionSink {
  readonly actions: PlayerAction[] = [];

  send(action: PlayerAction): void {
    this.actions.push(action);
  }
}

/** Stands in for the window or an element: a test fires what the page would. */
export class FakeEvents<Fired> {
  private readonly listeners: { type: string; listener: (event: Fired) => void }[] = [];

  addEventListener(type: string, listener: (event: Fired) => void): void {
    this.listeners.push({ type, listener });
  }

  fire(type: string, event: Fired): void {
    for (const heard of this.listeners) {
      if (heard.type === type) {
        heard.listener(event);
      }
    }
  }
}

/** The keyboard, with keys named by `KeyboardEvent.code`. */
export class FakeKeyboard extends FakeEvents<KeyPress> {
  /** Presses a key, and says whether the page kept it from the browser. */
  down(code: string, details: Partial<KeyPress> = {}): boolean {
    let prevented = false;
    this.fire("keydown", {
      code,
      repeat: false,
      ctrlKey: false,
      altKey: false,
      metaKey: false,
      target: null,
      preventDefault: () => {
        prevented = true;
      },
      ...details,
    });
    return prevented;
  }

  up(code: string): void {
    this.fire("keyup", {
      code,
      repeat: false,
      ctrlKey: false,
      altKey: false,
      metaKey: false,
      target: null,
      preventDefault: () => undefined,
    });
  }

  tap(code: string): void {
    this.down(code);
    this.up(code);
  }
}

/** The surface under the mouse. */
export class FakeSurface extends FakeEvents<PointerPress> {
  click(x: number, y: number, button = 0): void {
    const press = { pointerId: 1, pointerType: "mouse", clientX: x, clientY: y, timeStamp: 0 };
    this.fire("pointerdown", { ...press, button });
    this.fire("pointerup", { ...press, button });
  }
}

/** A gamepad a test holds: the source reads what's pushed on its next poll. */
export class FakePad implements Pad {
  mapping = "standard";
  axes: readonly number[] = [0, 0, 0, 0];
  buttons: readonly { pressed: boolean }[] = [];

  press(...down: readonly number[]): void {
    this.buttons = Array.from({ length: 17 }, (_, index) => ({ pressed: down.includes(index) }));
  }

  push(x: number, y: number): void {
    this.axes = [x, y, 0, 0];
  }
}
