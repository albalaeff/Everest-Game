import { KeyboardSource } from "../input/keyboard-source";
import type { Texts } from "../interface/texts";
import type { FreeFlight } from "../rendering3d/free-flight";
import type { GodHooks } from "./god-mode";
import type { GodTextName } from "./god-panel";

/** A key's event or a press's, as the flight reads it. */
export interface FlightEvent {
  readonly code?: string;
  readonly target: unknown;
  readonly repeat?: boolean;
  readonly ctrlKey?: boolean;
  readonly altKey?: boolean;
  readonly metaKey?: boolean;
  stopImmediatePropagation(): void;
  preventDefault(): void;
}

/** Where the flight listens: `window`, before the climb's own listeners hear a thing. */
export interface FlightPage {
  addEventListener(
    type: string,
    listener: (event: FlightEvent) => void,
    options: { capture: boolean },
  ): void;
}

/** What the flight needs of the 3D picture: `IcefallScene` has it. */
export interface FlyingView {
  readonly flight: Pick<FreeFlight, "flying" | "at" | "move" | "nudge" | "place">;
  readonly look: {
    readonly yaw: number;
    readonly pitch: number;
    face(yaw: number, pitch?: number): void;
  };
  /** Takes off from the climber's eyes, or comes back to them. */
  fly(on: boolean): void;
  /** Flies over the route `along` metres along the ground: `back` metres behind it down the
   * route and `up` over it, looking at it. */
  flyOver(along: number, up: number, back: number): void;
  /** How far along the ground the route is nearest under the camera, in metres. */
  readonly flightAlong: number;
}

/** Where the flying camera is in the world, the way it looks, and the metres along the ground
 * the route is nearest under it. */
export interface FlyWhere {
  readonly x: number;
  readonly y: number;
  readonly z: number;
  readonly yaw: number;
  readonly pitch: number;
  readonly along: number;
}

/** What the flight gives a script, on `window.everest.fly` (#330). */
export interface FlyHooks {
  readonly flying: boolean;
  readonly where: FlyWhere;
  on(): void;
  off(): void;
  over(where: string | number, up?: number, back?: number): number;
  to(x: number, y: number, z: number, yaw?: number, pitch?: number): void;
  move(ahead: number, right?: number, up?: number): void;
  land(): number;
}

/**
 * The god mode's flight in 3D (#330), a tester's, with `?3d&god`: `V` takes the camera off the
 * climber's eyes and back; while it flies, `W` and `S` fly where it looks, `A` and `D` to the
 * sides, `Space` up and `C` down, `Shift` five times faster, and `L` puts the player down on the
 * route under it, through the god mode's teleport. It hears the keys before the climb does and
 * keeps those it flies with from it, and a press on the picture too, which then only takes hold
 * of the mouse to look; the others go on to the climb. A line over the picture says how it flies.
 * A script has the same on `window.everest.fly`.
 */
export class GodFlight implements FlyHooks {
  /** How far over a place and behind it a script's flight to it looks from, in metres. */
  static readonly OVER = { up: 25, back: 35 };
  private static readonly TAKE_OFF = "KeyV";
  private static readonly LAND = "KeyL";
  private static readonly KEYS = {
    ahead: ["KeyW"],
    back: ["KeyS"],
    left: ["KeyA"],
    right: ["KeyD"],
    up: ["Space"],
    down: ["KeyC"],
    fast: ["ShiftLeft", "ShiftRight"],
  };
  private static readonly FLYING_KEYS = new Set(Object.values(GodFlight.KEYS).flat());

  private readonly held = new Set<string>();

  constructor(
    page: FlightPage,
    /** The line over the picture that says how it flies. */
    private readonly line: Pick<HTMLElement, "hidden" | "textContent">,
    texts: Texts<GodTextName>,
    private readonly god: Pick<GodHooks, "places" | "teleport">,
    private readonly view: FlyingView,
    /** The picture's surface: a press on it, flying, goes no further. */
    slope: { contains(node: unknown): boolean },
  ) {
    line.textContent = texts.say("flying");
    page.addEventListener(
      "keydown",
      (event) => {
        this.down(event);
      },
      { capture: true },
    );
    page.addEventListener(
      "keyup",
      (event) => {
        this.held.delete(event.code ?? "");
      },
      { capture: true },
    );
    page.addEventListener(
      "pointerdown",
      (event) => {
        if (this.flying && slope.contains(event.target)) {
          event.stopImmediatePropagation();
        }
      },
      { capture: true },
    );
  }

  get flying(): boolean {
    return this.view.flight.flying;
  }

  get where(): FlyWhere {
    const { flight, look } = this.view;
    const { x, y, z } = flight.at;
    return { x, y, z, yaw: look.yaw, pitch: look.pitch, along: this.view.flightAlong };
  }

  /** Each frame, `seconds` after the last: it flies as the keys held have it. */
  update(seconds: number): void {
    if (this.flying) {
      const { KEYS } = GodFlight;
      const { look } = this.view;
      this.view.flight.move(seconds, look.yaw, look.pitch, {
        forward: this.axis(KEYS.ahead, KEYS.back),
        right: this.axis(KEYS.right, KEYS.left),
        up: this.axis(KEYS.up, KEYS.down),
        fast: KEYS.fast.some((key) => this.held.has(key)),
      });
    }
    this.show();
  }

  /** Takes off from the eyes, where they are. */
  on(): void {
    if (!this.flying) {
      this.view.fly(true);
    }
    this.show();
  }

  /** Back to the eyes, the player where they were. */
  off(): void {
    this.view.fly(false);
    this.show();
  }

  /** Flies over a place of the god mode's list, or metres along the ground, `up` over it and
   * `back` behind it down the route, looking at it: where along the ground it looks. */
  over(where: string | number, up = GodFlight.OVER.up, back = GodFlight.OVER.back): number {
    const along =
      typeof where === "number" ? where : this.god.places.find(({ id }) => id === where)?.along;
    if (along === undefined) {
      throw new RangeError(`The god mode knows no place ${String(where)}`);
    }
    this.view.flyOver(along, up, back);
    this.show();
    return along;
  }

  /** Flies to a point of the world, in its metres, looking `yaw` and `pitch`, as the head turns. */
  to(
    x: number,
    y: number,
    z: number,
    yaw = this.view.look.yaw,
    pitch = this.view.look.pitch,
  ): void {
    this.on();
    this.view.flight.place({ x, y, z });
    this.view.look.face(yaw, pitch);
  }

  /** Moves by so many metres: `ahead` the way it looks, to the `right` and straight `up`. */
  move(ahead: number, right = 0, up = 0): void {
    const { look } = this.view;
    this.view.flight.nudge(ahead, right, up, look.yaw, look.pitch);
  }

  /** Puts the player down on the route under the camera, and the eyes are theirs again: where
   * along the ground they stand. */
  land(): number {
    const along = this.god.teleport(this.view.flightAlong);
    this.off();
    return along;
  }

  private down(event: FlightEvent): void {
    const code = event.code ?? "";
    if (
      event.ctrlKey === true ||
      event.altKey === true ||
      event.metaKey === true ||
      KeyboardSource.isTyping(event.target as EventTarget | null)
    ) {
      return;
    }
    const land = this.flying && code === GodFlight.LAND;
    if (code === GodFlight.TAKE_OFF || land) {
      this.keep(event);
      if (event.repeat !== true) {
        if (land) {
          this.land();
        } else if (this.flying) {
          this.off();
        } else {
          this.on();
        }
      }
    } else if (this.flying && GodFlight.FLYING_KEYS.has(code)) {
      this.keep(event);
      this.held.add(code);
    }
  }

  /** A key the flight takes: the climb and the browser hear nothing of it. */
  private keep(event: FlightEvent): void {
    event.preventDefault();
    event.stopImmediatePropagation();
  }

  /** −1, 0 or 1: whether a key of `plus` is held, less whether one of `minus` is. */
  private axis(plus: readonly string[], minus: readonly string[]): number {
    const held = (keys: readonly string[]): number =>
      keys.some((key) => this.held.has(key)) ? 1 : 0;
    return held(plus) - held(minus);
  }

  private show(): void {
    const hidden = !this.flying;
    if (this.line.hidden !== hidden) {
      this.line.hidden = hidden;
    }
  }
}
