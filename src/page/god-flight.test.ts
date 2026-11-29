import { describe, expect, it } from "vitest";

import godTexts from "../../content/god.json";
import { Texts } from "../interface/texts";
import { FreeFlight } from "../rendering3d/free-flight";
import { GodFlight } from "./god-flight";
import type { FlightEvent } from "./god-flight";
import type { GodTextName } from "./god-panel";

type Listener = (event: FlightEvent) => void;

/** The page's window as the flight and the climb listen on it: listeners asked to capture hear an
 * event first, and one that stops it keeps it from those after. */
class FakePage {
  private readonly listeners: { type: string; listener: Listener; capture: boolean }[] = [];
  /** The keys the climb heard, down. */
  readonly climbHeard: string[] = [];

  constructor() {
    this.addEventListener("keydown", (event) => {
      this.climbHeard.push(event.code ?? "");
    });
  }

  addEventListener(type: string, listener: Listener, options?: { capture?: boolean }): void {
    this.listeners.push({ type, listener, capture: options?.capture === true });
  }

  key(type: "keydown" | "keyup", code: string, target: unknown = null): boolean {
    return this.fire(type, { code, target });
  }

  /** Fires an event, and says whether something kept it from the browser. */
  fire(type: string, details: Partial<FlightEvent>): boolean {
    const kept = { stopped: false, prevented: false };
    const event: FlightEvent = {
      target: null,
      repeat: false,
      ctrlKey: false,
      altKey: false,
      metaKey: false,
      ...details,
      stopImmediatePropagation: () => {
        kept.stopped = true;
      },
      preventDefault: () => {
        kept.prevented = true;
      },
    };
    const ordered = [
      ...this.listeners.filter((one) => one.capture),
      ...this.listeners.filter((one) => !one.capture),
    ];
    for (const { type: heard, listener } of ordered) {
      if (heard === type && !kept.stopped) {
        listener(event);
      }
    }
    return kept.prevented;
  }
}

/** The head's turn, as `FirstPersonLook` keeps it. */
class FakeLook {
  yaw = 0;
  pitch = 0;

  face(yaw: number, pitch = this.pitch): void {
    this.yaw = yaw;
    this.pitch = pitch;
  }
}

/** The 3D picture as the flight sees it: flat ground at 100 m, and the route's metres along it
 * the camera's distance up the valley. */
class FakePicture {
  readonly flight = new FreeFlight(() => 100);
  readonly look = new FakeLook();
  readonly eyes = { x: 0, y: 101.6, z: -40 };
  readonly overs: number[][] = [];

  fly(on: boolean): void {
    if (on) {
      this.flight.start(this.eyes);
    } else {
      this.flight.stop();
    }
  }

  flyOver(along: number, up: number, back: number): void {
    this.overs.push([along, up, back]);
    this.flight.place({ x: 0, y: 100 + up, z: back - along });
  }

  get flightAlong(): number {
    return -this.flight.at.z;
  }
}

/** The god mode's places and its teleport, which says where it put the player. */
class FakeGod {
  readonly places = [
    { id: "camp:camp-1", kind: "camp" as const, name: "camp-1", along: 700 },
    { id: "ladder:big-crevasse", kind: "ladder" as const, name: "big-crevasse", along: 318.75 },
  ];
  readonly teleported: number[] = [];

  teleport(where: string | number): number {
    const along = typeof where === "number" ? where : 0;
    this.teleported.push(along);
    return along;
  }
}

/** The picture's surface, which holds the canvas and nothing else. */
const CANVAS = { canvas: true };
const slope = { contains: (node: unknown) => node === CANVAS };

function flight(): {
  readonly page: FakePage;
  readonly picture: FakePicture;
  readonly god: FakeGod;
  readonly line: { hidden: boolean; textContent: string };
  readonly fly: GodFlight;
} {
  const page = new FakePage();
  const picture = new FakePicture();
  const god = new FakeGod();
  const line = { hidden: true, textContent: "" };
  const texts = new Texts<GodTextName>(godTexts.en);
  const fly = new GodFlight(page, line, texts, god, picture, slope);
  return { page, picture, god, line, fly };
}

describe("GodFlight", () => {
  it("takes off from the eyes on V, says how it flies over the picture, and comes back on V (#330)", () => {
    const { page, picture, line, fly } = flight();

    page.key("keydown", "KeyV");

    expect(fly.flying).toBe(true);
    expect(picture.flight.at.toArray()).toEqual([0, 101.6, -40]);
    expect(line.hidden).toBe(false);
    expect(line.textContent).toBe(godTexts.en.flying);

    page.key("keydown", "KeyV");

    expect(fly.flying).toBe(false);
    expect(line.hidden).toBe(true);
  });

  it("flies with W, S, A, D, Space and C while they're held, faster with Shift, and the climb hears none of them", () => {
    const { page, picture, fly } = flight();
    page.key("keydown", "KeyV");

    expect(page.key("keydown", "KeyW")).toBe(true);
    fly.update(1);

    expect(picture.flight.at.z).toBeCloseTo(-40 - FreeFlight.SPEED);

    page.key("keyup", "KeyW");
    page.key("keydown", "Space");
    page.key("keydown", "ShiftLeft");
    fly.update(0.5);

    expect(picture.flight.at.y).toBeCloseTo(101.6 + (FreeFlight.SPEED * FreeFlight.FAST) / 2);

    page.key("keyup", "Space");
    page.key("keyup", "ShiftLeft");
    page.key("keydown", "KeyD");
    page.key("keydown", "KeyC");
    page.key("keydown", "KeyA");
    page.key("keydown", "KeyS");
    fly.update(1);

    expect(picture.flight.at.z).toBeCloseTo(-40);
    expect(picture.flight.at.x).toBeCloseTo(0);
    expect(page.climbHeard).toEqual([]);
  });

  it("leaves the keys to the climb while it isn't flying, and those it doesn't fly with while it is", () => {
    const { page } = flight();

    page.key("keydown", "KeyW");
    page.key("keydown", "KeyV");
    page.key("keydown", "KeyI");

    expect(page.climbHeard).toEqual(["KeyW", "KeyI"]);
  });

  it("doesn't take off while a field of the panel is being typed in", () => {
    const { page, fly } = flight();

    page.key("keydown", "KeyV", { tagName: "INPUT" });

    expect(fly.flying).toBe(false);
  });

  it("keeps a press on the picture from the climb while flying, so a click looks and doesn't swing the axe", () => {
    const { page } = flight();
    let swung = 0;
    page.addEventListener("pointerdown", () => {
      swung += 1;
    });

    page.fire("pointerdown", { target: CANVAS });
    page.key("keydown", "KeyV");
    page.fire("pointerdown", { target: CANVAS });
    page.fire("pointerdown", { target: { button: true } });

    expect(swung).toBe(2);
  });

  it("lands on L: the player on the route under the camera, and the eyes theirs again", () => {
    const { page, picture, god, fly } = flight();
    page.key("keydown", "KeyV");
    picture.flight.place({ x: 3, y: 160, z: -420 });

    page.key("keydown", "KeyL");

    expect(god.teleported).toEqual([420]);
    expect(fly.flying).toBe(false);
  });

  it("gives a script a place's sky, a point's, a move, where it is, and the landing", () => {
    const { picture, god, fly } = flight();

    expect(fly.over("ladder:big-crevasse")).toBe(318.75);
    expect(picture.overs).toEqual([[318.75, GodFlight.OVER.up, GodFlight.OVER.back]]);
    expect(fly.flying).toBe(true);

    fly.over(500, 60, 10);

    expect(picture.overs.at(-1)).toEqual([500, 60, 10]);

    fly.to(5, 300, -900, 1, -0.5);

    expect(picture.flight.at.toArray()).toEqual([5, 300, -900]);
    expect([picture.look.yaw, picture.look.pitch]).toEqual([1, -0.5]);

    fly.move(10);

    expect(fly.where.x).toBeCloseTo(5 - 10 * Math.sin(1) * Math.cos(-0.5));
    expect(fly.where.along).toBeCloseTo(900 + 10 * Math.cos(1) * Math.cos(-0.5));
    expect(fly.where.yaw).toBe(1);

    expect(fly.land()).toBeCloseTo(fly.where.along);
    expect(god.teleported).toHaveLength(1);
    expect(fly.flying).toBe(false);

    expect(() => fly.over("camp:nowhere")).toThrow(RangeError);
  });

  it("goes back to the eyes for a script, from where it is", () => {
    const { fly } = flight();

    fly.on();

    expect(fly.flying).toBe(true);

    fly.off();

    expect(fly.flying).toBe(false);
  });
});
