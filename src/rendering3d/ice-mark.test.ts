import { Mesh, MeshBasicMaterial, Quaternion, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { IceMark } from "./ice-mark";
import { instancesOf } from "./testing/instances";

/** The rings on the ice now. */
const seen = (mark: IceMark): Mesh[] =>
  instancesOf(mark.group.children, Mesh).filter((mesh) => mesh.visible);

describe("IceMark: the training's mark where the next pick would go (#344)", () => {
  it("shows one ring, for how the pick would bite, on the ice and facing out of it", () => {
    const mark = new IceMark(new MeshBasicMaterial());
    const out = new Vector3(0, 0.2, 1).normalize();
    mark.show(new Vector3(1, 2, -3), out, "poor");
    const [ring] = seen(mark);
    const facing = new Vector3(0, 0, 1).applyQuaternion(ring?.quaternion ?? new Quaternion());

    expect(seen(mark)).toHaveLength(1);
    expect(mark.bite).toBe("poor");
    expect(ring?.position.distanceTo(new Vector3(1, 2, -3))).toBeLessThan(0.02);
    expect(facing.dot(out)).toBeCloseTo(1, 6);
  });

  it("changes colour with the bite, and is gone where no pick would go", () => {
    const mark = new IceMark(new MeshBasicMaterial());
    const out = new Vector3(0, 0, 1);
    mark.show(new Vector3(), out, "sound");
    const sound = seen(mark)[0];
    mark.show(new Vector3(), out, "out");
    const away = seen(mark)[0];
    mark.show(null, out, "sound");

    expect(away).not.toBe(sound);
    expect(seen(mark)).toHaveLength(0);
    expect(mark.bite).toBeNull();
  });
});
