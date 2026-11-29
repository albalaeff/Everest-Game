import type { PlayerInput } from "./player-input";

/** What the pointer source reads of a Pointer Event. */
export type PointerPress = Pick<
  PointerEvent,
  "pointerId" | "pointerType" | "clientX" | "clientY" | "button" | "timeStamp"
>;

type PointerEventName = "pointerdown" | "pointermove" | "pointerup" | "pointercancel";

/** Where the pointers come from: `#slope`, on the page. */
export interface PointerEvents {
  addEventListener(type: PointerEventName, listener: (event: PointerPress) => void): void;
}

/** The mouse on the picture: a click of its left button uses a tool, where the climber looks
 * (the game is played on a PC, with a mouse and the keys, #337). */
export class PointerSource {
  constructor(
    surface: PointerEvents,
    private readonly player: PlayerInput,
  ) {
    surface.addEventListener("pointerdown", (event) => {
      this.down(event);
    });
  }

  private down(event: PointerPress): void {
    if (event.button === 0) {
      this.player.useTool(event.clientX, event.clientY);
    }
  }
}
