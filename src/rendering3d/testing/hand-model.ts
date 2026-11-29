import fs from "node:fs";

import { BufferAttribute, BufferGeometry, Vector3 } from "three";

import type { HandBone } from "../hand-rig";

interface Gltf {
  readonly nodes: { name?: string; mesh?: number; translation?: number[]; children?: number[] }[];
  readonly skins: { joints: number[] }[];
  readonly meshes: { primitives: { attributes: Record<string, number>; indices: number }[] }[];
  readonly accessors: {
    bufferView: number;
    byteOffset?: number;
    count: number;
    componentType: number;
    type: string;
  }[];
  readonly bufferViews: { byteOffset?: number; byteLength: number }[];
}

/**
 * The hand's model, `public/models/gear/hand.glb` (#342), read from its file as the picture's
 * loader would give it, for the tests: its skin's points, normals, places on its textures,
 * bones and weights, and its skeleton's joints in its own metres. Without its textures: the tests
 * run where nothing decodes images.
 */
export function handModel(): { geometry: BufferGeometry; bones: HandBone[] } {
  const file = fs.readFileSync(new URL("../../../public/models/gear/hand.glb", import.meta.url));
  const length = file.readUInt32LE(12);
  const gltf = JSON.parse(file.subarray(20, 20 + length).toString("utf8")) as Gltf;
  const bin = file.subarray(20 + length + 8);
  const read = (index: number): ArrayLike<number> & { length: number } => {
    const accessor = gltf.accessors[index];
    const view = accessor === undefined ? undefined : gltf.bufferViews[accessor.bufferView];
    if (accessor === undefined || view === undefined) {
      throw new Error(`No accessor ${index} in the hand's file`);
    }
    const size = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4, MAT4: 16 }[accessor.type] ?? 1;
    const start = (view.byteOffset ?? 0) + (accessor.byteOffset ?? 0);
    const bytes = bin.buffer.slice(
      bin.byteOffset + start,
      bin.byteOffset + start + view.byteLength,
    );
    const count = accessor.count * size;
    return accessor.componentType === 5126
      ? new Float32Array(bytes, 0, count)
      : accessor.componentType === 5123
        ? new Uint16Array(bytes, 0, count)
        : new Uint32Array(bytes, 0, count);
  };
  const primitive = gltf.meshes[0]?.primitives[0];
  if (primitive === undefined) {
    throw new Error("No mesh in the hand's file");
  }
  const geometry = new BufferGeometry();
  const attribute = (name: string, as: string, size: number): void => {
    const index = primitive.attributes[name];
    if (index !== undefined) {
      geometry.setAttribute(as, new BufferAttribute(read(index) as Float32Array, size));
    }
  };
  attribute("POSITION", "position", 3);
  attribute("NORMAL", "normal", 3);
  attribute("TEXCOORD_0", "uv", 2);
  attribute("JOINTS_0", "skinIndex", 4);
  attribute("WEIGHTS_0", "skinWeight", 4);
  geometry.setIndex(new BufferAttribute(read(primitive.indices) as Uint16Array, 1));
  const joints = gltf.skins[0]?.joints ?? [];
  const parents = new Map<number, number>();
  gltf.nodes.forEach((node, place) => {
    for (const child of node.children ?? []) {
      parents.set(child, place);
    }
  });
  const world = (node: number): Vector3 => {
    const own = new Vector3(...(gltf.nodes[node]?.translation ?? [0, 0, 0]));
    const parent = parents.get(node);
    return parent === undefined ? own : own.add(world(parent));
  };
  const bones = joints.map((node) => ({
    name: gltf.nodes[node]?.name ?? "",
    parent: joints.indexOf(parents.get(node) ?? -1),
    joint: world(node),
  }));
  return { geometry, bones };
}
