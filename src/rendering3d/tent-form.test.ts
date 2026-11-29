import { describe, expect, it } from "vitest";

import { KnowledgeBase } from "../content/knowledge-base";
import { KNOWLEDGE_FILES } from "../content/knowledge-files";
import { Mountain } from "../content/mountain";
import { TentForm } from "./tent-form";

const { sizes } = new Mountain(new KnowledgeBase(KNOWLEDGE_FILES)).tents;
const form = new TentForm(sizes);

describe("an expedition dome in 3D (#314)", () => {
  it("is the knowledge base's tent: its floor, its peak inside and its vestibules", () => {
    expect(form.length).toBeCloseTo(2.64, 6);
    expect(form.width).toBeCloseTo(2.16, 6);
    expect(form.innerCrest((form.room.from + form.room.to) / 2)).toBeCloseTo(1.23, 6);
    // The floor, 4.5 m², and the vestibules' 1 m² in front and half that behind.
    const vestibules = 1 + 0.5;
    const floor = 2.64 * 2.16;
    expect(form.covered).toBeGreaterThan(floor + vestibules * 0.9);
    expect(form.covered).toBeLessThan(floor + vestibules * 1.3 + 0.4);
  });

  it("is the 2D picture's tent along its middle line, from stake to stake", () => {
    expect(form.crest(0)).toBe(0);
    expect(form.crest(form.span)).toBe(0);
    expect(form.tall).toBeGreaterThan(sizes.height);
    expect(form.tall).toBeLessThan(sizes.height + 0.1);
    expect(form.fly({ along: form.span / 2, share: 0 }).y).toBeCloseTo(form.crest(form.span / 2));
  });

  it("comes down to the ground all round, and stands over the inner tent everywhere", () => {
    for (let along = 0.05; along < form.span; along += 0.05) {
      expect(form.fly({ along, share: 1 }).y).toBeCloseTo(0, 6);
      expect(form.fly({ along, share: -1 }).y).toBeCloseTo(0, 6);
      for (let share = -0.98; share <= 0.98; share += 0.07) {
        const inner = form.inner({ along, share });
        expect(form.flyOver(inner.x, inner.z)).toBeGreaterThanOrEqual(inner.y);
      }
    }
  });

  it("leaves room to sit up in the middle of the room, and none at its walls", () => {
    const middle = (form.room.from + form.room.to) / 2;
    expect(form.innerOver(0, -middle)).toBeGreaterThan(1.1);
    expect(form.innerOver(form.width / 2 - 0.01, -middle)).toBeLessThan(0.25);
    expect(form.innerOver(0, -(form.room.from - 0.1))).toBe(0);
  });

  it("has its normals pointing out of the tent, up on the crest and out at the foot", () => {
    const middle = (form.room.from + form.room.to) / 2;
    expect(form.flyNormal({ along: middle, share: 0 }).y).toBeGreaterThan(0.95);
    expect(form.flyNormal({ along: middle, share: 0.97 }).x).toBeGreaterThan(0.6);
    expect(form.flyNormal({ along: middle, share: -0.97 }).x).toBeLessThan(-0.6);
    expect(form.flyNormal({ along: 0.05, share: 0 }).z).toBeGreaterThan(0.3);
  });
});
