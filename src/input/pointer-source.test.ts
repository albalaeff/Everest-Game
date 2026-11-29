import { describe, expect, it } from "vitest";

import { PlayerInput } from "./player-input";
import { PointerSource } from "./pointer-source";
import { FakeSlopeView, FakeSurface, HeardActions } from "./testing/fakes";

const SCREEN = { innerWidth: 640, innerHeight: 360 };

function mouse() {
  const heard = new HeardActions();
  const surface = new FakeSurface();
  const player = new PlayerInput("anna", new FakeSlopeView(SCREEN), heard);
  new PointerSource(surface, player);
  return { heard, surface };
}

describe("PointerSource", () => {
  it("uses the tool at a mouse click", () => {
    const { heard, surface } = mouse();

    surface.click(200, 130);

    expect(heard.actions).toEqual([
      { kind: "tool", climber: "anna", tool: "ice-axe", x: -1.2, y: 0.5 },
    ]);
  });

  it("takes only the left mouse button", () => {
    const { heard, surface } = mouse();

    surface.click(400, 130, 2);

    expect(heard.actions).toEqual([]);
  });
});
