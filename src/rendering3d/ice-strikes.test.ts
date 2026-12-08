import {
  DataTexture,
  Group,
  InstancedMesh,
  Matrix4,
  Mesh,
  MeshBasicMaterial,
  PlaneGeometry,
  Quaternion,
  Vector3,
} from "three";
import { describe, expect, it } from "vitest";

import type { Blade } from "./climber-tools";
import { IceStrikes, StrikeKick } from "./ice-strikes";
import type { IceFall } from "./ice-strikes";
import { SceneLight } from "./scene-light";
import { instanceOf } from "./testing/instances";

/** A face of ice leaning back a little from the climber, who faces it looking along `-z`, its
 * surface through the origin; and the way out of it. */
const LEANING = new Vector3(0, 0.3, 1).normalize();
/** An upright face, and the snow 1.5 m under where a pick goes in. */
const UPRIGHT = new Vector3(0, 0, 1);
const FLOOR = -1.5;
/** The way a pick's blade comes down into it, 40° below level, and the way through its flat,
 * square across the face. */
const DOWN_INTO = new Vector3(0, -Math.sin(0.7), -Math.cos(0.7));
const ACROSS = new Vector3(1, 0, 0);

interface Drawn {
  readonly strikes: IceStrikes;
  readonly picks: InstancedMesh;
  readonly kicks: InstancedMesh;
  readonly chips: InstancedMesh;
  readonly plates: InstancedMesh;
}

/** The strikes on a face facing `out`, 4 m across, with the snow under it if `floor`. */
function strikes(
  { out = LEANING, floor = false }: { readonly out?: Vector3; readonly floor?: boolean } = {},
  kick: StrikeKick | null = null,
): Drawn {
  const ice = new Group();
  const face = new Mesh(new PlaneGeometry(4, 4), new MeshBasicMaterial());
  face.quaternion.setFromUnitVectors(new Vector3(0, 0, 1), out);
  ice.add(face);
  if (floor) {
    const snow = new Mesh(new PlaneGeometry(10, 10), new MeshBasicMaterial());
    snow.rotation.x = -Math.PI / 2;
    snow.position.y = FLOOR;
    ice.add(snow);
  }
  ice.updateMatrixWorld(true);
  const made = new IceStrikes(
    new SceneLight(),
    new DataTexture(),
    ice,
    new MeshBasicMaterial(),
    kick,
  );
  const named = (name: string): InstancedMesh => {
    const mesh = made.group.getObjectByName(name);
    if (mesh === undefined) {
      throw new Error(`No ${name} drawn`);
    }
    return instanceOf(mesh, InstancedMesh);
  };
  return {
    strikes: made,
    picks: named("picks"),
    kicks: named("kicks"),
    chips: named("chips"),
    plates: named("plates"),
  };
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
  // Shrunk to nothing, a piece is hidden: since three r187, `decompose` reads such a matrix as
  // unscaled and unturned.
  if (matrix.determinant() === 0) {
    size.set(0, 0, 0);
  }
  return { at, turn, size };
}

/** The instances of `mesh` drawn at some size. */
function shown(mesh: InstancedMesh): ReturnType<typeof placed>[] {
  return Array.from({ length: mesh.count }, (_, index) => placed(mesh, index)).filter(
    ({ size }) => size.x > 0,
  );
}

/** `seconds` of frames, a sixtieth of a second each. */
function frames(ice: IceStrikes, seconds: number): void {
  for (let frame = 0; frame < Math.round(seconds * 60); frame += 1) {
    ice.update(1 / 60, 800);
  }
}

/** A pick's blade that went into the face at `x` across it, its point 2.5 cm on along it, in
 * the ice, and a point of it 3 cm back out of it. */
const bladeAt = (x = 0, flat = ACROSS): Blade => ({
  from: new Vector3(x, 0, 0).addScaledVector(DOWN_INTO, -0.03),
  point: new Vector3(x, 0, 0).addScaledVector(DOWN_INTO, 0.025),
  flat,
});

describe("IceStrikes: what a pick does to the ice (#344, #372)", () => {
  it("lays a crater on the face where the pick's blade went in, just over it, facing out of it, its slot up the face as the blade cut it", () => {
    const { strikes: ice, picks } = strikes();
    ice.struck(bladeAt(), false, false);
    const { at, turn } = placed(picks, 0);
    const facing = new Vector3(0, 0, 1).applyQuaternion(turn);
    const up = new Vector3(0, 1, 0).applyQuaternion(turn);

    expect(picks.count).toBe(1);
    // Where the blade crosses the face, not where its point is, lower down in the ice.
    expect(at.distanceTo(LEANING.clone().multiplyScalar(0.003))).toBeLessThan(1e-4);
    expect(facing.dot(LEANING)).toBeCloseTo(1, 6);
    // Its slot up the face, as the blade cut it, turned a little its own way at most.
    expect(up.dot(new Vector3(0, 1, -0.3).normalize())).toBeGreaterThan(0.99);
  });

  it("lays the slot along the way the blade's flat cut the ice: across it, a blade on its side", () => {
    const { strikes: ice, picks } = strikes();
    ice.struck(bladeAt(0, new Vector3(0, 1, 0)), false, false);
    const up = new Vector3(0, 1, 0).applyQuaternion(placed(picks, 0).turn);

    expect(Math.abs(up.x)).toBeGreaterThan(0.99);
  });

  it("leaves the bowl of a plate where brittle ice breaks off, twice as wide as a sound crater, from the poor strikes' row of the texture", () => {
    const { strikes: ice, picks } = strikes();
    ice.struck(bladeAt(-0.5), false, false);
    ice.struck(bladeAt(0.5), true, false);
    const cells = picks.geometry.getAttribute("aCell");
    const deep = picks.geometry.getAttribute("aDeep");
    const wide = [placed(picks, 0).size.x, placed(picks, 1).size.x];

    expect((wide[1] ?? 0) / (wide[0] ?? 1)).toBeGreaterThan(1.4);
    // Sound strikes the upper row, one of the three craters; poor ones the lower.
    expect(cells.getY(0)).toBe(1);
    expect(cells.getY(1)).toBe(0);
    expect(cells.getX(0)).toBeLessThan(3);
    // A few centimetres into the ice at their deepest, the pick's slot, the poor one deeper.
    expect(deep.getX(0) * (wide[0] ?? 0)).toBeCloseTo(0.035, 6);
    expect(deep.getX(1) * (wide[1] ?? 0)).toBeCloseTo(0.06, 6);
  });

  it("finds the face along the blade, and the blade's point itself where there's no face", () => {
    const { strikes: ice, picks } = strikes();
    const level: Blade = {
      from: new Vector3(0, 5, 0.03),
      point: new Vector3(0, 5, 0),
      flat: ACROSS,
    };
    ice.struck(level, false, false);
    const { at, turn } = placed(picks, 0);

    expect(at.distanceTo(new Vector3(0, 5, 0.003))).toBeLessThan(1e-6);
    expect(new Vector3(0, 0, 1).applyQuaternion(turn).z).toBeCloseTo(1, 6);
  });

  it("knocks crumbs off the crater as a pick comes out", () => {
    const { strikes: ice, chips } = strikes();
    ice.pulled(bladeAt());
    ice.update(0.02, 800);
    const flying = shown(chips);

    expect(flying.length).toBeGreaterThanOrEqual(3);
    expect(flying.every(({ at }) => at.length() < 0.1)).toBe(true);
  });

  it("throws chips out of the ice, each its own shape, that fall onto the snow under the face and lie there flat for a few minutes", () => {
    const { strikes: ice, chips } = strikes({ out: UPRIGHT, floor: true });
    ice.struck(bladeAt(), false, false);
    ice.update(0.1, 800);
    const flying = shown(chips);
    frames(ice, 3);
    const lying = shown(chips);
    frames(ice, 240);

    expect(flying.length).toBeGreaterThanOrEqual(8);
    expect(flying.every(({ at }) => at.z > 0)).toBe(true);
    // No two the same shape.
    expect(new Set(flying.map(({ size }) => (size.x / size.y).toFixed(3))).size).toBe(
      flying.length,
    );
    expect(lying).toHaveLength(flying.length);
    for (const { at, turn } of lying) {
      // On the snow, out from the face, on their flat sides.
      expect(at.y).toBeCloseTo(FLOOR, 2);
      expect(at.z).toBeGreaterThan(0);
      expect(new Vector3(0, 0, 1).applyQuaternion(turn).y).toBeCloseTo(-1, 6);
    }
    expect(shown(chips)).toHaveLength(0);
  });

  it("lets chips with nothing under them go within a few seconds", () => {
    const { strikes: ice, chips } = strikes({ out: UPRIGHT });
    ice.struck(bladeAt(), false, false);
    frames(ice, 0.5);
    const flying = shown(chips).length;
    frames(ice, 3);

    expect(flying).toBeGreaterThanOrEqual(8);
    expect(shown(chips)).toHaveLength(0);
  });

  it("breaks a plate off brittle ice that tips away from the face, falls and shatters on the snow under it, into shards that lie there, and tells those who hear it", () => {
    const { strikes: ice, plates, chips } = strikes({ out: UPRIGHT, floor: true });
    const heard: IceFall[] = [];
    ice.whenFallen((fall) => heard.push(fall));
    ice.struck(bladeAt(), true, true);
    ice.update(1 / 60, 800);
    const [off] = shown(plates);
    frames(ice, 0.25);
    const [going] = shown(plates);
    const chipped = shown(chips).length;
    frames(ice, 1.5);

    // In the bowl it left, a hand's breadth across, at first; then away from the face, lower.
    expect(off?.at.distanceTo(new Vector3(0, 0, 0))).toBeLessThan(0.05);
    expect(off?.size.x).toBeGreaterThan(0.08);
    expect(going?.at.z).toBeGreaterThan(off?.at.z ?? 0);
    expect(going?.at.y).toBeLessThan(off?.at.y ?? 0);
    // Shattered on the snow, gone, its shards lying there with the strike's chips.
    expect(shown(plates)).toHaveLength(0);
    expect(heard).toHaveLength(1);
    expect(heard[0]?.at.y).toBeCloseTo(FLOOR, 2);
    expect(heard[0]?.own).toBe(true);
    expect(shown(chips).length).toBeGreaterThan(chipped);
  });

  it("breaks no plate off ice that lies back, where a plate stays", () => {
    const { strikes: ice, plates } = strikes({ out: new Vector3(0, 1, 0.2).normalize() });
    ice.struck(bladeAt(), true, false);
    ice.update(1 / 60, 800);

    expect(shown(plates)).toHaveLength(0);
  });

  it("keeps so many marks, the oldest marked over again, for half an hour", () => {
    const { strikes: ice, picks } = strikes();
    for (let strike = 0; strike < 100; strike += 1) {
      ice.struck(bladeAt(strike * 0.02 - 1), strike % 3 === 0, false);
      ice.update(0.5, 800);
    }
    const many = ice.count;
    ice.update(600, 800);
    const later = ice.count;
    ice.update(1300, 800);

    expect(many).toBe(96);
    expect(picks.count).toBe(96);
    expect(later).toBe(96);
    expect(ice.count).toBe(0);
  });

  it("jolts the player's eyes at their own strikes only", () => {
    const kick = new StrikeKick();
    const { strikes: ice } = strikes({}, kick);
    ice.struck(bladeAt(), false, false);
    kick.advance(0.03);
    const others = kick.pitch;
    ice.struck(bladeAt(), false, true);
    kick.advance(0.03);

    expect(Math.abs(others)).toBe(0);
    expect(Math.abs(kick.pitch)).toBeGreaterThan(0);
  });
});

describe("IceStrikes: what a boot's front points do to the ice (#372)", () => {
  /** A boot's sole 12 cm out from the upright face, pointing at it, along `-z`. */
  const SOLE = new Vector3(0.3, -0.8, 0.12);

  it("marks the face ahead of the toe with two upright slots, and knocks a few crumbs off", () => {
    const { strikes: ice, kicks, chips } = strikes({ out: UPRIGHT });
    ice.kickedIn(SOLE, 0);
    ice.update(1 / 60, 800);
    const { at, turn } = placed(kicks, 0);
    const cells = kicks.geometry.getAttribute("aCell");

    expect(ice.kicked).toBe(1);
    expect(ice.count).toBe(0);
    expect(at.x).toBeCloseTo(0.3, 6);
    expect(at.z).toBeCloseTo(0.003, 6);
    // A little over the sole, where the points are.
    expect(at.y).toBeGreaterThan(SOLE.y);
    expect(at.y).toBeLessThan(SOLE.y + 0.05);
    expect(new Vector3(0, 1, 0).applyQuaternion(turn).y).toBeGreaterThan(0.99);
    expect(cells.getX(0)).toBe(3);
    expect(shown(chips).length).toBeGreaterThanOrEqual(2);
  });

  it("marks nothing where there's no ice ahead of the boot", () => {
    const { strikes: ice, kicks } = strikes({ out: UPRIGHT });
    ice.kickedIn(SOLE, Math.PI);
    ice.kickedIn(new Vector3(0.3, -0.8, 0.9), 0);

    expect(kicks.count).toBe(0);
    expect(ice.kicked).toBe(0);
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
