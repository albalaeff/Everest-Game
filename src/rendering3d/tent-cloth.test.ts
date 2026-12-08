import { DataTexture } from "three";
import type { BufferAttribute } from "three";
import { describe, expect, it } from "vitest";

import { KnowledgeBase } from "../content/knowledge-base";
import { KNOWLEDGE_FILES } from "../content/knowledge-files";
import { Mountain } from "../content/mountain";
import { TentCloth } from "./tent-cloth";
import { TentForm } from "./tent-form";
import { instanceOf } from "./testing/instances";

const { sizes } = new Mountain(new KnowledgeBase(KNOWLEDGE_FILES)).tents;
const form = new TentForm(sizes);
const cloth = new TentCloth(form);
const FINE = { along: 56, across: 48 };

/** Each point of a sheet, where it is and where it is on the tent. */
const points = (
  sheet: ReturnType<TentCloth["inner"]>,
): { x: number; y: number; z: number; along: number; share: number }[] => {
  const position = sheet.getAttribute("position") as BufferAttribute;
  const on = sheet.getAttribute("aOn") as BufferAttribute;
  return Array.from({ length: position.count }, (_, index) => ({
    x: position.getX(index),
    y: position.getY(index),
    z: position.getZ(index),
    along: on.getX(index),
    share: on.getY(index),
  }));
};

describe("a tent's cloth in 3D (#314)", () => {
  it("brings the inner tent's end walls down to its floor, with no gap under them", () => {
    const { from, to } = form.room;
    const sheet = points(cloth.inner(FINE, false));
    for (const end of [from, to]) {
      const row = sheet.filter(({ along }) => Math.abs(along - end) < 1e-6);
      expect(row.length).toBe(FINE.across + 1);
      expect(Math.max(...row.map(({ y }) => y))).toBeCloseTo(0, 9);
    }
    // Its steps crowd toward the ends, where the end walls stand up steeply: the first is a few
    // millimetres, so the wall stands as it is, and the next rows climb it.
    const alongs = [...new Set(sheet.map(({ along }) => along))].sort((a, b) => a - b);
    expect((alongs[1] ?? 0) - from).toBeLessThan(0.01);
    expect((alongs[1] ?? 0) - from).toBeGreaterThan(0);
    const firstHigh = Math.max(
      ...sheet.filter(({ along }) => along === alongs[1]).map(({ y }) => y),
    );
    expect(firstHigh).toBeGreaterThan(0.1);
  });

  it("leaves the inner door's hole where its door is, and the door's sheet fills it", () => {
    const door = cloth.innerDoorPatch();
    expect(door.along).toBe(form.room.from);
    const walls = points(cloth.inner(FINE, true));
    const doorSheet = points(cloth.innerDoor({ along: 18, across: 20 }));
    // The door's edge is on the walls' edge round the hole: no slit to see the vestibule through.
    const edge = doorSheet.filter(({ share }) => Math.abs(Math.abs(share) - door.shareTo) < 1e-6);
    for (const point of edge) {
      const nearest = Math.min(
        ...walls.map(({ x, y, z }) => Math.hypot(x - point.x, y - point.y, z - point.z)),
      );
      expect(nearest).toBeLessThan(0.06);
    }
  });

  it("lets the fly shiver on the gust between its poles, not on them nor at its stakes", () => {
    const fly = cloth.fly({ along: 72, across: 44 }, false);
    const position = fly.getAttribute("position") as BufferAttribute;
    const slack = fly.getAttribute("aSlack") as BufferAttribute;
    const nearPole = (index: number): number =>
      Math.min(
        ...cloth.poles
          .flat()
          .map((on) =>
            Math.hypot(
              on.x - position.getX(index),
              on.y - position.getY(index),
              on.z - position.getZ(index),
            ),
          ),
      );
    let most = 0;
    for (let index = 0; index < position.count; index += 1) {
      const free = slack.getX(index);
      most = Math.max(most, free);
      // Staked at the foot, held on a pole: still.
      if (position.getY(index) < 0.01 || nearPole(index) < 0.025) {
        expect(free).toBeLessThan(0.05);
      }
      expect(free).toBeGreaterThanOrEqual(0);
      expect(free).toBeLessThanOrEqual(1);
    }
    // Well between the poles, all of it.
    expect(most).toBeGreaterThan(0.9);
  });

  it("bakes the poles' shadows on the inner tent dark on a pole's line and clear between", () => {
    const shade = cloth.poleShade();
    const texture = instanceOf(shade.texture, DataTexture);
    const { data, width, height } = texture.image as {
      data: Uint8Array;
      width: number;
      height: number;
    };
    const at = (along: number, share: number): number => {
      const row = Math.round(((along - shade.from) / shade.length) * height - 0.5);
      const column = Math.round(((share + 1) / 2) * width - 0.5);
      return (data[4 * (row * width + column)] ?? 0) / 255;
    };
    // The middle hoop runs across the room's middle, over its crest.
    const middle = form.room.from + form.length / 2;
    expect(at(middle, 0)).toBeGreaterThan(0.9);
    // Half a metre off it, toward the door, there's none.
    expect(at(middle - 0.5, 0.05)).toBe(0);
    expect(shade.dark).toBeGreaterThan(0.2);
    expect(shade.dark).toBeLessThan(0.6);
  });
});
