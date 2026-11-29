import fs from "node:fs";

import { Box3, BoxGeometry, Matrix4, Mesh, Quaternion, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { GlowMaterial } from "./glow-material";
import { KitMaterial } from "./kit-material";
import { ModelMaterial } from "./model-material";
import type { Model } from "./models";
import { SceneLight } from "./scene-light";
import { TentKit } from "./tent-kit";
import { IcefallForTests } from "./testing/icefall";

const { form } = new IcefallForTests();
const light = new SceneLight();
const materials = {
  cloth: new KitMaterial(light, 0.07, 10),
  metal: new KitMaterial(light, 0.8, 50),
  glow: new GlowMaterial(light, 1.6),
};

/** A stand-in for the pack's model: a box the size of a 65 L pack, standing on its origin, its top
 * narrower, as the model's is (0.34 m across at its foot, 0.27 m under its lid). */
const packModel = (): Model => {
  const geometry = new BoxGeometry(0.34, 0.78, 0.35).translate(0, 0.39, 0.075);
  const points = geometry.getAttribute("position");
  for (let point = 0; point < points.count; point += 1) {
    if (points.getY(point) > 0.39) {
      points.setX(point, points.getX(point) * (0.27 / 0.34));
    }
  }
  return {
    geometry,
    material: new ModelMaterial(light, { map: null, normalMap: null, arm: null }),
    size: { x: 0.34, y: 0.78, z: 0.35 },
    bottom: 0,
  };
};

/** The points of the pack's real model, `public/models/gear/pack.glb`, in its own metres: its
 * mesh's points through its node's scale and move. */
const packPoints = (): Vector3[] => {
  const file = fs.readFileSync(new URL("../../public/models/gear/pack.glb", import.meta.url));
  const length = file.readUInt32LE(12);
  const gltf = JSON.parse(file.subarray(20, 20 + length).toString("utf8")) as {
    nodes: { mesh?: number; scale?: number[]; translation?: number[] }[];
    meshes: { primitives: { attributes: { POSITION: number } }[] }[];
    accessors: { bufferView: number; byteOffset?: number; count: number }[];
    bufferViews: { byteOffset?: number; byteStride?: number }[];
  };
  const bin = file.subarray(20 + length + 8);
  const node = gltf.nodes.find((each) => each.mesh !== undefined);
  if (node?.mesh === undefined) {
    throw new Error("No mesh in the pack's file");
  }
  const accessor = gltf.accessors[gltf.meshes[node.mesh]?.primitives[0]?.attributes.POSITION ?? 0];
  const view = gltf.bufferViews[accessor?.bufferView ?? 0];
  if (accessor === undefined || view === undefined) {
    throw new Error("No points in the pack's file");
  }
  const own = new Matrix4().compose(
    new Vector3(...(node.translation ?? [0, 0, 0])),
    new Quaternion(),
    new Vector3(...(node.scale ?? [1, 1, 1])),
  );
  const stride = view.byteStride ?? 12;
  const start = (view.byteOffset ?? 0) + (accessor.byteOffset ?? 0);
  return Array.from({ length: accessor.count }, (_, index) => {
    const at = start + index * stride;
    return new Vector3(
      bin.readFloatLE(at),
      bin.readFloatLE(at + 4),
      bin.readFloatLE(at + 8),
    ).applyMatrix4(own);
  });
};

/** The kit's meshes drawn with a model's material: the pack's, if it stands there. */
const modelled = (kit: TentKit): Mesh[] =>
  kit.group.children.filter(
    (child): child is Mesh => child instanceof Mesh && child.material instanceof ModelMaterial,
  );

describe("The pack in a camp's tent (#334)", () => {
  it("is the pack's model, standing on the floor against the wall behind the seat", () => {
    const pack = packModel();
    const kit = new TentKit(form, materials, light, false, pack);
    const [mesh] = modelled(kit);
    expect(mesh?.geometry).toBe(pack.geometry);
    expect(mesh?.position.x).toBeCloseTo(TentKit.PACK.across);
    expect(mesh?.position.y).toBeGreaterThanOrEqual(0);
    expect(mesh?.position.z).toBeCloseTo(-TentKit.PACK.along);
    // Behind the seat, on the wall's side of it.
    expect(TentKit.PACK.along).toBeGreaterThan(TentKit.SEAT.along);
    expect(TentKit.PACK.across).toBeLessThan(TentKit.SEAT.across);
    // Its top leant onto the wall, not away from it, and its foot on the floor by the wall.
    mesh?.updateMatrixWorld(true);
    const world = mesh?.matrixWorld ?? kit.group.matrix;
    const top = new Vector3(0, 0.78, 0.075).applyMatrix4(world);
    expect(top.x).toBeLessThan(TentKit.PACK.across);
    const foot = new Vector3(-TentKit.PACK.foot, 0, 0.075).applyMatrix4(world);
    expect(foot.y).toBeCloseTo(0, 3);
  });

  it("stands inside the inner tent, clear of its wall, its real model's every point", () => {
    const standing = TentKit.packStanding();
    const points = packPoints();
    expect(points.length).toBeGreaterThan(10_000);
    // The inner tent's wall on each side, at every 5 cm along where the pack stands: how far out
    // it is at each of its heights, from its foot to its crest.
    const walls = new Map<string, { y: number; x: number }[]>();
    const wallAt = (along: number, side: number): { y: number; x: number }[] => {
      const key = `${Math.round(along * 20)} ${side}`;
      let wall = walls.get(key);
      if (wall === undefined) {
        wall = Array.from({ length: 201 }, (_, step) => {
          const on = form.inner({ along: Math.round(along * 20) / 20, share: (side * step) / 200 });
          return { y: on.y, x: Math.abs(on.x) };
        });
        walls.set(key, wall);
      }
      return wall;
    };
    // Every point of the pack is on or over the floor and inside the inner tent's wall where it
    // is, the wall taken at the point's height on its side.
    const out = points.filter((own) => {
      const point = own.clone().applyMatrix4(standing);
      const wall = wallAt(-point.z, point.x < 0 ? -1 : 1);
      const reach = wall
        .filter(({ y }) => y >= point.y)
        .reduce((far, { x }) => Math.max(far, x), 0);
      return point.y < -0.005 || Math.abs(point.x) >= reach - 0.01;
    });
    expect(out).toHaveLength(0);
  });

  it("leaves the meals' pouches clear of the pack's foot", () => {
    const kit = new TentKit(form, materials, light, false, packModel());
    const [pack] = modelled(kit);
    const others = kit.group.children.filter(
      (child): child is Mesh => child instanceof Mesh && child !== pack,
    );
    const foot = new Box3()
      .setFromPoints(packPoints().filter((point) => point.y < 0.15))
      .applyMatrix4(TentKit.packStanding());
    // The pouches are the kit's six small meshes of cloth drawn one each.
    const pouches = others.filter((mesh) => (mesh.geometry.index?.count ?? 0) / 3 <= 24);
    expect(pouches.length).toBeGreaterThanOrEqual(6);
    for (const pouch of pouches) {
      pouch.geometry.computeBoundingBox();
      const box = pouch.geometry.boundingBox;
      if (box !== null && box.max.y < 0.25) {
        expect(box.intersectsBox(foot)).toBe(false);
      }
    }
  });

  it("counts the model's triangles with the kit's", () => {
    const pack = packModel();
    const without = new TentKit(form, materials, light, false);
    const withModel = new TentKit(form, materials, light, false, pack);
    expect(modelled(without)).toHaveLength(0);
    expect(modelled(withModel)).toHaveLength(1);
    // The boxes drawn instead are left out where the model stands.
    expect(withModel.triangles - (pack.geometry.index?.count ?? 0) / 3).toBeLessThan(
      without.triangles,
    );
  });
});
