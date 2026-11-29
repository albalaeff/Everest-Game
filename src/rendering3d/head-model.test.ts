import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import { Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { ClimberRig } from "./climber-rig";
import { HeadModel } from "./head-model";

/** A head's mesh, as the game fetches it. */
function mesh(name: string): ArrayBuffer {
  const file = readFileSync(fileURLToPath(new URL(`./heads/${name}.bin`, import.meta.url)));
  return file.buffer.slice(file.byteOffset, file.byteOffset + file.byteLength);
}

describe("a climber's head, cut from an avatar", () => {
  const rest = ClimberRig.rest();
  const head = rest.places[ClimberRig.BONES.head] ?? new Vector3();

  for (const name of [HeadModel.PEMBA, HeadModel.CLIMBER]) {
    it(`sits on the skeleton's head bone, its face forward: ${name}`, () => {
      const geometry = HeadModel.parse(mesh(name));
      const position = geometry.getAttribute("position");
      expect(position.count).toBeGreaterThan(1000);
      expect((geometry.getIndex()?.count ?? 0) / 3).toBeGreaterThan(2500);
      let front = Infinity;
      let back = -Infinity;
      let top = -Infinity;
      for (let point = 0; point < position.count; point += 1) {
        const at = new Vector3().fromBufferAttribute(position, point);
        expect(at.distanceTo(head)).toBeLessThan(0.3);
        front = Math.min(front, at.z);
        back = Math.max(back, at.z);
        top = Math.max(top, at.y);
      }
      // The nose a little over ten centimetres in front of the bone, the crown a head's height up.
      expect(front).toBeLessThan(head.z - 0.11);
      expect(back).toBeGreaterThan(head.z + 0.08);
      expect(top).toBeGreaterThan(head.y + 0.19);
      expect(top).toBeLessThan(head.y + 0.26);
      const fit = HeadModel.FITS[name];
      expect(fit?.eyes[2]).toBeLessThan(-0.07);
      expect(geometry.getAttribute("tangent").count).toBe(position.count);
    });

    it(`moves with the head, the neck and the chest, the shares summing to one: ${name}`, () => {
      const geometry = HeadModel.parse(mesh(name));
      const bones = geometry.getAttribute("skinIndex");
      const shares = geometry.getAttribute("skinWeight");
      const { head: onHead, neck, chest } = ClimberRig.BONES;
      let onlyHead = 0;
      for (let point = 0; point < bones.count; point += 1) {
        let sum = 0;
        for (let slot = 0; slot < 4; slot += 1) {
          sum += shares.getComponent(point, slot);
          if (shares.getComponent(point, slot) > 0) {
            expect([onHead, neck, chest]).toContain(bones.getComponent(point, slot));
          }
        }
        expect(sum).toBeCloseTo(1, 2);
        if (bones.getComponent(point, 0) === onHead && shares.getComponent(point, 0) > 0.99) {
          onlyHead += 1;
        }
      }
      expect(onlyHead).toBeGreaterThan(bones.count / 2);
    });
  }
});
