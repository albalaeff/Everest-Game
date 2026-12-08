import {
  DataTexture,
  Group,
  Matrix4,
  Mesh,
  MeshBasicMaterial,
  PlaneGeometry,
  Quaternion,
  Vector3,
} from "three";
import type { InstancedMesh } from "three";
import { describe, expect, it } from "vitest";

import type { Blade } from "./climber-tools";
import { IceStrikes, StrikeKick } from "./ice-strikes";
import { SceneLight } from "./scene-light";

/** A face of ice leaning back a little from the climber, who faces it looking along `-z`, its
 * surface through the origin; and the way out of it. */
const OUT = new Vector3(0, 0.3, 1).normalize();
/** The way a pick's blade comes down into it, 40° below level, and the way through its flat,
 * square across the face. */
const DOWN_INTO = new Vector3(0, -Math.sin(0.7), -Math.cos(0.7));
const ACROSS = new Vector3(1, 0, 0);

function strikes(kick: StrikeKick | null = null): {
  readonly strikes: IceStrikes;
  readonly scars: InstancedMesh;
  readonly chips: InstancedMesh;
} {
  const ice = new Group();
  const face = new Mesh(new PlaneGeometry(4, 4), new MeshBasicMaterial());
  face.quaternion.setFromUnitVectors(new Vector3(0, 0, 1), OUT);
  ice.add(face);
  ice.updateMatrixWorld(true);
  const made = new IceStrikes(
    new SceneLight(),
    new DataTexture(),
    ice,
    new MeshBasicMaterial(),
    kick,
  );
  const [scars, chips] = made.group.children as InstancedMesh[];
  if (scars === undefined || chips === undefined) {
    throw new Error("No scars or chips drawn");
  }
  return { strikes: made, scars, chips };
}

/** Where an instance is drawn, how it's turned and how big it is. */
function placed(
  mesh: InstancedMesh,
  index: number,
): {
  at: Vector3;
  turn: Quaternion;
  size: Vector3;
} {
  const at = new Vector3();
  const turn = new Quaternion();
  const size = new Vector3();
  const matrix = new Matrix4();
  mesh.getMatrixAt(index, matrix);
  matrix.decompose(at, turn, size);
  return { at, turn, size };
}

/** A pick's blade that went into the face at `x` across it, its point 2.5 cm on along it, in
 * the ice, and a point of it 3 cm back out of it. */
const bladeAt = (x = 0, flat = ACROSS): Blade => ({
  from: new Vector3(x, 0, 0).addScaledVector(DOWN_INTO, -0.03),
  point: new Vector3(x, 0, 0).addScaledVector(DOWN_INTO, 0.025),
  flat,
});

describe("IceStrikes: what a pick does to the ice (#344)", () => {
  it("lays a scar on the face where the pick's blade went in, just over it, facing out of it, its slot up the face as the blade cut it", () => {
    const { strikes: ice, scars } = strikes();
    ice.struck(bladeAt(), false, false);
    const { at, turn } = placed(scars, 0);
    const facing = new Vector3(0, 0, 1).applyQuaternion(turn);
    const up = new Vector3(0, 1, 0).applyQuaternion(turn);

    expect(scars.count).toBe(1);
    // Where the blade crosses the face, not where its point is, lower down in the ice.
    expect(at.distanceTo(OUT.clone().multiplyScalar(0.003))).toBeLessThan(1e-4);
    expect(facing.dot(OUT)).toBeCloseTo(1, 6);
    // Its slot up the face, as the blade cut it, turned a little its own way at most.
    expect(up.dot(new Vector3(0, 1, -0.3).normalize())).toBeGreaterThan(0.99);
  });

  it("lays the slot along the way the blade's flat cut the ice: across it, a blade on its side", () => {
    const { strikes: ice, scars } = strikes();
    ice.struck(bladeAt(0, new Vector3(0, 1, 0)), false, false);
    const up = new Vector3(0, 1, 0).applyQuaternion(placed(scars, 0).turn);

    expect(Math.abs(up.x)).toBeGreaterThan(0.99);
  });

  it("scars brittle ice that breaks off in a plate twice as wide, from the poor strikes' half of the texture", () => {
    const { strikes: ice, scars } = strikes();
    ice.struck(bladeAt(-0.5), false, false);
    ice.struck(bladeAt(0.5), true, false);
    const cells = scars.geometry.getAttribute("aCell");

    expect(placed(scars, 1).size.x / placed(scars, 0).size.x).toBeGreaterThan(1.4);
    expect(cells.getY(0)).toBe(1);
    expect(cells.getY(1)).toBe(0);
  });

  it("finds the face along the blade, and the blade's point itself where there's no face", () => {
    const { strikes: ice, scars } = strikes();
    const level: Blade = {
      from: new Vector3(0, 5, 0.03),
      point: new Vector3(0, 5, 0),
      flat: ACROSS,
    };
    ice.struck(level, false, false);
    const { at, turn } = placed(scars, 0);

    expect(at.distanceTo(new Vector3(0, 5, 0.003))).toBeLessThan(1e-6);
    expect(new Vector3(0, 0, 1).applyQuaternion(turn).z).toBeCloseTo(1, 6);
  });

  it("knocks crumbs off the scar as a pick comes out", () => {
    const { strikes: ice, chips } = strikes();
    ice.pulled(bladeAt());
    ice.update(0.02, 800);
    const flying = Array.from({ length: chips.count }, (_, index) => placed(chips, index)).filter(
      ({ size }) => size.x > 0,
    );

    expect(flying.length).toBeGreaterThanOrEqual(3);
    expect(flying.every(({ at }) => at.length() < 0.1)).toBe(true);
  });

  it("throws chips out of the ice that fall and are gone within a second or so", () => {
    const { strikes: ice, chips } = strikes();
    ice.struck(bladeAt(), false, false);
    ice.update(0.1, 800);
    const flying = Array.from({ length: chips.count }, (_, index) => placed(chips, index)).filter(
      ({ size }) => size.x > 0,
    );
    for (let frame = 0; frame < 90; frame += 1) {
      ice.update(1 / 60, 800);
    }
    const left = Array.from({ length: chips.count }, (_, index) => placed(chips, index)).filter(
      ({ size }) => size.x > 0,
    );

    expect(flying.length).toBeGreaterThanOrEqual(8);
    expect(flying.every(({ at }) => at.dot(OUT) > 0)).toBe(true);
    expect(left).toHaveLength(0);
  });

  it("keeps so many scars, the oldest scarred over again, and lets them fade in a few minutes", () => {
    const { strikes: ice, scars } = strikes();
    for (let strike = 0; strike < 40; strike += 1) {
      ice.struck(bladeAt(strike * 0.05 - 1), strike % 3 === 0, false);
      ice.update(0.5, 800);
    }
    const many = ice.count;
    ice.update(200, 800);

    expect(many).toBe(32);
    expect(scars.count).toBe(32);
    expect(ice.count).toBe(0);
  });

  it("jolts the player's eyes at their own strikes only", () => {
    const kick = new StrikeKick();
    const { strikes: ice } = strikes(kick);
    ice.struck(bladeAt(), false, false);
    kick.advance(0.03);
    const others = kick.pitch;
    ice.struck(bladeAt(), false, true);
    kick.advance(0.03);

    expect(Math.abs(others)).toBe(0);
    expect(Math.abs(kick.pitch)).toBeGreaterThan(0);
  });
});

describe("StrikeKick: the player's eyes jolted by their own pick", () => {
  /** The most the eyes are nodded through a strike's jolt, and where they are half a second on. */
  function jolt(kick: StrikeKick, poor: boolean): { most: number; after: number } {
    kick.strike(poor);
    let most = 0;
    for (let frame = 0; frame < 30; frame += 1) {
      kick.advance(1 / 60);
      most = Math.max(most, Math.abs(kick.pitch));
    }
    return { most, after: Math.abs(kick.pitch) + Math.abs(kick.roll) };
  }

  it("nods the eyes towards the ice, a degree or two, and lets them settle back within half a second (#372)", () => {
    const { most, after } = jolt(new StrikeKick(), false);

    expect(most).toBeGreaterThan(0.015);
    expect(most).toBeLessThan(0.04);
    expect(after).toBe(0);
  });

  it("throws the eyes a centimetre or so at the ice with the blow, and back (#372)", () => {
    const kick = new StrikeKick();
    kick.strike(false);
    kick.advance(0.02);
    const thrown = kick.push;
    kick.advance(0.5);

    expect(thrown).toBeGreaterThan(0.005);
    expect(thrown).toBeLessThan(0.02);
    expect(kick.push).toBe(0);
  });

  it("keeps the eyes still with motion reduced", () => {
    const kick = new StrikeKick(true);
    kick.strike(true);
    kick.advance(0.03);

    expect([kick.pitch, kick.roll, kick.push].map(Math.abs)).toEqual([0, 0, 0]);
  });

  it("jolts harder where brittle ice shatters", () => {
    expect(jolt(new StrikeKick(), true).most).toBeGreaterThan(
      jolt(new StrikeKick(), false).most * 1.3,
    );
  });

  it("tips the eyes one way, then the other, strike by strike, as the hands take turns", () => {
    const kick = new StrikeKick();
    kick.strike(false);
    kick.advance(0.02);
    const first = Math.sign(kick.roll);
    kick.strike(false);
    kick.advance(0.02);

    expect(first).not.toBe(0);
    expect(Math.sign(kick.roll)).toBe(-first);
  });
});
