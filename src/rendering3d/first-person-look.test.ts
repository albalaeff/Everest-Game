import { describe, expect, it } from "vitest";

import { FirstPersonLook } from "./first-person-look";
import type { LookDocument, LookHost } from "./first-person-look";

/** A page for the look: an element that keeps its listeners, and a document that holds the
 * pointer once it's asked to. */
class FakePage implements LookHost, LookDocument {
  pointerLockElement: unknown = null;
  asked = 0;
  private readonly listeners = new Map<string, ((event: Event) => void)[]>();

  addEventListener(type: string, listener: (event: Event) => void): void {
    this.listeners.set(type, [...(this.listeners.get(type) ?? []), listener]);
  }

  requestPointerLock(): Promise<void> {
    this.asked += 1;
    this.pointerLockElement = this;
    return Promise.resolve();
  }

  fire(type: string, event: object = {}): void {
    for (const listener of this.listeners.get(type) ?? []) {
      listener(event as Event);
    }
  }
}

describe("which way the climber looks", () => {
  it("turns left and up by what it's told, and keeps the turn", () => {
    const look = new FirstPersonLook();
    look.face(0, 0);
    look.turn(0.4, 0.1);
    look.turn(0.2, -0.3);
    expect(look.aim.yaw).toBeCloseTo(0.6, 12);
    expect(look.aim.pitch).toBeCloseTo(-0.2, 12);
    look.follow(1, null);
    expect(look.yaw).toBeCloseTo(0.6, 9);
    expect(look.pitch).toBeCloseTo(-0.2, 9);
  });

  it("tips no further than down to the boots and up past the towers", () => {
    const look = new FirstPersonLook();
    look.turn(0, -5);
    expect(look.aim.pitch).toBe(FirstPersonLook.DOWN);
    look.turn(0, 9);
    expect(look.aim.pitch).toBe(FirstPersonLook.UP);
    expect(FirstPersonLook.DOWN).toBeLessThan(-1.3);
  });

  it("brings the head round smoothly, and as far in a second however many frames it takes", () => {
    const look = new FirstPersonLook();
    look.face(0, 0);
    look.turn(1, -0.5);
    look.follow(0, null);
    // Not a frame later: the head hasn't moved yet.
    expect(look.yaw).toBe(0);
    look.follow(1 / 60, null);
    // Not all the way in a frame, nor stuck: a jolt of the mouse is spread over a few frames.
    expect(look.yaw).toBeGreaterThan(0.2);
    expect(look.yaw).toBeLessThan(0.5);
    const fast = new FirstPersonLook();
    const slow = new FirstPersonLook();
    for (const one of [fast, slow]) {
      one.face(0, 0);
      one.turn(1, -0.5);
    }
    for (let frame = 0; frame < 144; frame += 1) {
      fast.follow(0.05 / 144, null);
    }
    for (let frame = 0; frame < 30; frame += 1) {
      slow.follow(0.05 / 30, null);
    }
    expect(fast.yaw).toBeCloseTo(slow.yaw, 9);
    expect(fast.pitch).toBeCloseTo(slow.pitch, 9);
    // A quarter of a second after the turn, it's there.
    fast.follow(0.2, null);
    expect(fast.yaw).toBeCloseTo(1, 2);
  });

  it("looks a way at once when it's told to face it", () => {
    const look = new FirstPersonLook();
    look.turn(2, 0);
    look.face(-0.5, 0.2);
    expect([look.yaw, look.pitch]).toEqual([-0.5, 0.2]);
    look.follow(1 / 60, null);
    expect([look.yaw, look.pitch]).toEqual([-0.5, 0.2]);
  });

  it("on its feet, turns the body after it: the head comes round with the body, and no further", () => {
    const look = new FirstPersonLook();
    look.face(0, 0);
    look.turn(Math.PI, 0);
    look.follow(1, 0);
    // Where it's going is kept, for the body to turn to; the head is as far round as it goes.
    expect(look.aim.yaw).toBeCloseTo(Math.PI, 12);
    expect(look.yaw).toBeCloseTo(FirstPersonLook.AROUND, 12);
    // The body turns, and the head comes round with it, the way it was going.
    look.follow(1, 1.5);
    expect(look.yaw).toBeCloseTo(Math.PI, 3);
  });

  it("on a ladder or a face, turns no further round from the body than a neck and shoulders let it, either way", () => {
    const look = new FirstPersonLook();
    look.face(0.3, 0);
    look.turn(Math.PI, 0);
    look.follow(1, 0.3, false);
    expect(look.aim.yaw).toBeCloseTo(0.3 + FirstPersonLook.AROUND, 12);
    look.turn(-2 * Math.PI, 0);
    look.follow(1, 0.3, false);
    expect(look.aim.yaw).toBeCloseTo(0.3 - FirstPersonLook.AROUND, 12);
    // Short of looking behind: the head can't see its own back.
    expect(FirstPersonLook.AROUND).toBeLessThan(Math.PI * 0.65);
    expect(FirstPersonLook.AROUND).toBeGreaterThan(Math.PI / 2);
    // Flying, nothing holds it.
    look.turn(Math.PI, 0);
    look.follow(1, null);
    expect(look.aim.yaw).toBeCloseTo(0.3 - FirstPersonLook.AROUND + Math.PI, 12);
  });

  it("keeps its count of whole turns when it's held, so the head doesn't spin round", () => {
    const look = new FirstPersonLook();
    look.face(4 * Math.PI, 0);
    look.turn(0.2, 0);
    // The body faces the same way, counted a turn short.
    look.follow(1, 2 * Math.PI, false);
    expect(look.aim.yaw).toBeCloseTo(4 * Math.PI + 0.2, 12);
    expect(look.yaw).toBeCloseTo(4 * Math.PI + 0.2, 6);
    // A fast turn, past the limit and further than half round: held at its own side.
    look.turn(3, 0);
    look.follow(1 / 60, 2 * Math.PI, false);
    expect(look.aim.yaw).toBeCloseTo(4 * Math.PI + FirstPersonLook.AROUND, 12);
    expect(look.yaw).toBeGreaterThan(4 * Math.PI);
    expect(look.yaw).toBeLessThan(look.aim.yaw);
  });

  it("asks for the mouse as it moved, and for it as the system moves it where it can't be", async () => {
    const asked: unknown[] = [];
    const page = new FakePage();
    let first = true;
    page.requestPointerLock = (options?: { unadjustedMovement?: boolean }): Promise<void> => {
      asked.push(options);
      if (first) {
        first = false;
        return Promise.reject(new Error("NotSupportedError"));
      }
      page.pointerLockElement = page;
      return Promise.resolve();
    };
    const look = new FirstPersonLook();
    look.listen(page, page);
    page.fire("click");
    await Promise.resolve();
    await Promise.resolve();
    expect(asked).toEqual([{ unadjustedMovement: true }, undefined]);
    expect(page.pointerLockElement).toBe(page);
  });

  it("takes hold of the mouse on a click, and turns the head by it from then on", () => {
    const page = new FakePage();
    const look = new FirstPersonLook();
    look.face(0, 0);
    look.listen(page, page);
    page.fire("pointermove", { movementX: 100, movementY: 0, pointerType: "mouse", buttons: 0 });
    expect(look.yaw).toBe(0);
    page.fire("click");
    expect(page.asked).toBe(1);
    // The mouse to the right looks right, and down looks down.
    page.fire("pointermove", { movementX: 100, movementY: 50, pointerType: "mouse", buttons: 0 });
    expect(look.aim.yaw).toBeLessThan(0);
    expect(look.aim.pitch).toBeLessThan(0);
    page.fire("click");
    expect(page.asked).toBe(1);
  });

  it("is dragged by a finger: the picture follows the finger", () => {
    const page = new FakePage();
    const look = new FirstPersonLook();
    look.face(0, 0);
    look.listen(page, page);
    page.fire("pointerdown", { clientX: 200, clientY: 200, pointerType: "touch" });
    page.fire("pointermove", { clientX: 260, clientY: 180, pointerType: "touch" });
    // The ground dragged to the right and up: the head has turned left and down.
    expect(look.aim.yaw).toBeGreaterThan(0);
    expect(look.aim.pitch).toBeLessThan(0);
    page.fire("pointerup");
    const { yaw } = look.aim;
    page.fire("pointermove", { clientX: 400, clientY: 180, pointerType: "touch" });
    expect(look.aim.yaw).toBe(yaw);
  });
});
