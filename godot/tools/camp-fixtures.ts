/**
 * Records what today's 3D game makes of its camps, for the Godot port to be checked against
 * (#454): the tent's shape and its cloth, the camps' own tents as they stand (their fly, door,
 * inner tent, guy lines, stones, snow banks and what lies by them, the door opened step by step),
 * Base Camp's big dome, what's in a tent, the way in and out, and the steam. The C# tests
 * (`godot/tests/Camps`) read `godot/tests/Camps/camps.json` and compare.
 *
 * From the repository's root:
 *   npx esbuild godot/tools/camp-fixtures.ts --bundle --platform=node --format=esm \
 *     --outfile=/tmp/camp-fixtures.mjs && node /tmp/camp-fixtures.mjs
 */
import { writeFileSync } from "node:fs";
import { resolve } from "node:path";

import {
  BufferAttribute,
  BufferGeometry,
  Group,
  Matrix4,
  MeshBasicMaterial,
  Quaternion,
  Texture,
  Vector3,
} from "three";

import { KnowledgeBase } from "../../src/content/knowledge-base";
import { KNOWLEDGE_FILES } from "../../src/content/knowledge-files";
import { Mountain } from "../../src/content/mountain";
import { CampSigns } from "../../src/rendering/camp-signs";
import type { Reach, Stance } from "../../src/rendering3d/climber-gait";
import { BigDome } from "../../src/rendering3d/big-dome";
import { CampTent } from "../../src/rendering3d/camp-tent";
import { FlyMaterial } from "../../src/rendering3d/fly-material";
import { GlowMaterial } from "../../src/rendering3d/glow-material";
import type { Model } from "../../src/rendering3d/models";
import { SceneLight } from "../../src/rendering3d/scene-light";
import { Solid } from "../../src/rendering3d/solid";
import { Steam } from "../../src/rendering3d/steam";
import { TentCloth } from "../../src/rendering3d/tent-cloth";
import { TentForm } from "../../src/rendering3d/tent-form";
import { TentKit } from "../../src/rendering3d/tent-kit";
import type { PitchedTent } from "../../src/rendering3d/tent-pitch";
import { TentWay } from "../../src/rendering3d/tent-way";
import type { Passing, Standing } from "../../src/rendering3d/tent-way";

const ROOT = resolve(process.cwd());
const OUT = resolve(ROOT, "godot/tests/Camps/camps.json");

/** A number kept to nine figures: enough to check to a millionth. */
function n(value: number): number {
  return Number.isFinite(value) ? Number(value.toPrecision(9)) : value;
}

function v(at: Reach): number[] {
  return [n(at.x), n(at.y), n(at.z)];
}

/** A 32-bit FNV-1a of whole numbers, as eight hex digits. */
function fnv(values: ArrayLike<number>): string {
  let hash = 0x811c9dc5;
  for (let index = 0; index < values.length; index += 1) {
    let value = (values[index] ?? 0) >>> 0;
    for (let byte = 0; byte < 4; byte += 1) {
      hash ^= value & 0xff;
      hash = Math.imul(hash, 0x01000193) >>> 0;
      value >>>= 8;
    }
  }
  return hash.toString(16).padStart(8, "0");
}

/** A mesh's shape as the tests compare it: how many points and triangles, its corners' hash, and
 * each channel's sums and two dozen of its points, evenly spread, with the last. */
function geometry(made: BufferGeometry): unknown {
  const position = made.getAttribute("position");
  const count = position.count;
  const index = made.index === null ? null : Array.from(made.index.array);
  const picks = [
    ...new Set([
      ...Array.from({ length: 24 }, (_, at) => Math.floor((at * count) / 24)),
      count - 1,
    ]),
  ];
  const channels: Record<string, unknown> = {};
  for (const [name, attribute] of Object.entries(made.attributes)) {
    if (name === "uv") {
      continue;
    }
    const { itemSize, array } = attribute as BufferAttribute;
    const sum = Array.from({ length: itemSize }, () => 0);
    const abs = Array.from({ length: itemSize }, () => 0);
    for (let point = 0; point < count; point += 1) {
      for (let part = 0; part < itemSize; part += 1) {
        const value = array[point * itemSize + part] ?? 0;
        sum[part] = (sum[part] ?? 0) + value;
        abs[part] = (abs[part] ?? 0) + Math.abs(value);
      }
    }
    channels[name] = {
      size: itemSize,
      sum: sum.map(n),
      abs: abs.map(n),
      points: picks.map((point) => [
        point,
        ...Array.from({ length: itemSize }, (_, part) => n(array[point * itemSize + part] ?? 0)),
      ]),
    };
  }
  return {
    count,
    triangles: (index?.length ?? count) / 3,
    index: index === null ? null : fnv(index),
    channels,
  };
}

function matrix(made: Matrix4): number[] {
  return made.elements.map(n);
}

function stance(pose: Stance): unknown {
  return {
    hips: v(pose.hips),
    lean: n(pose.lean),
    twist: n(pose.twist),
    ankles: pose.ankles.map(v),
    toes: pose.toes.map(n),
    wrists: pose.wrists.map(v),
    knees: (pose.knees ?? []).map(v),
    phase: n(pose.phase),
    pace: n(pose.pace),
  };
}

function passing(passed: Passing): unknown {
  return {
    body:
      passed.body === null
        ? null
        : {
            at: v(passed.body.at),
            heading: n(passed.body.heading),
            stance: stance(passed.body.stance),
          },
    look: passed.look === null ? null : [n(passed.look.yaw), n(passed.look.pitch)],
    open: n(passed.open),
    inside: n(passed.inside),
    tent: passed.tent === null ? null : passed.tent.index,
    passage: passed.passage,
    zipping: n(passed.zipping),
  };
}

const { sizes } = new Mountain(new KnowledgeBase(KNOWLEDGE_FILES)).tents;
const form = new TentForm(sizes);
const cloth = new TentCloth(form);

// The tent's shape, sampled over itself.
const alongs = Array.from({ length: 23 }, (_, at) => -0.1 + (at * (form.span + 0.2)) / 22);
const shares = [-1, -0.97, -0.6, -0.25, 0, 0.13, 0.5, 0.9, 1];
const shape = {
  sizes,
  profile: CampSigns.profile(sizes).map(([along, up]) => [n(along), n(up)]),
  length: n(form.length),
  width: n(form.width),
  tall: n(form.tall),
  span: n(form.span),
  room: [n(form.room.from), n(form.room.to)],
  covered: n(form.covered),
  alongs: alongs.map((along) => ({
    along: n(along),
    crest: n(form.crest(along)),
    reach: n(form.reach(along)),
    half: n(form.half(along)),
    innerCrest: n(form.innerCrest(along)),
    fly: shares.map((share) => v(form.fly({ along, share }))),
    normal: shares.map((share) => v(form.flyNormal({ along, share }))),
    inner: shares.map((share) => v(form.inner({ along, share }))),
    over: [-1.2, -0.5, 0, 0.3, 1.05].map((x) => [
      n(form.flyOver(x, -along)),
      n(form.innerOver(x, -along)),
    ]),
  })),
};

// The cloth, cut as the camps cut it.
const shade = cloth.poleShade();
const shadeData = shade.texture.image.data as Uint8Array;
const red = Array.from({ length: shadeData.length / 4 }, (_, at) => shadeData[at * 4] ?? 0);
const sheets = {
  poles: cloth.poles.map((pole) => pole.map(v)),
  doorPatch: Object.values(cloth.doorPatch()).map(n),
  innerDoorPatch: Object.values(cloth.innerDoorPatch()).map(n),
  zip: cloth.zip().map(v),
  fly: geometry(cloth.fly({ along: 72, across: 44 }, true)),
  far: geometry(cloth.fly({ along: 26, across: 14 }, false, 0x3f9488)),
  door: geometry(cloth.door({ along: 20, across: 30 })),
  sleeves: geometry(cloth.sleeves()),
  inner: geometry(cloth.inner({ along: 56, across: 48 }, true)),
  innerDoor: geometry(cloth.innerDoor({ along: 18, across: 20 })),
  floor: geometry(cloth.floor()),
  poleShade: {
    from: n(shade.from),
    length: n(shade.length),
    dark: n(shade.dark),
    hash: fnv(red),
    sum: red.reduce((sum, value) => sum + value, 0),
  },
};

// Simple shapes the tents are built of, alone.
const helix = Array.from(
  { length: 9 },
  (_, at) => new Vector3(Math.cos(at * 0.7) * 0.3, at * 0.11, Math.sin(at * 0.7) * 0.3),
);
const shapes = {
  tube: geometry(TentCloth.tube(helix, 0.02, 27)),
  bent: geometry(
    TentCloth.tube(
      [new Vector3(0, 0, 0), new Vector3(0.4, 0.3, -0.2), new Vector3(0.5, -0.1, -0.9)],
      0.003,
      6,
    ),
  ),
  limb: geometry(
    new Solid()
      .limb(0xb1281f, 1.06, 0.25, 0.19, 9, {
        at: [0.3, 0.17, -3.4],
        size: [1, 1, 0.5],
        turn: [-Math.PI / 2, 0, 0],
      })
      .build(),
  ),
};

// The ground under the tents: a slope with swells in it, the same for both games.
const ground = (x: number, z: number): number =>
  0.3 * Math.sin(0.7 * x) + 0.2 * Math.cos(0.5 * z) + 0.05 * x - 0.02 * z;
const light = new SceneLight();
const folds = new Texture();
const materials = () => ({
  fly: new FlyMaterial(light, folds, { through: 0.36 }),
  inner: new FlyMaterial(light, folds, { through: 0.42, underFly: true }),
  cloth: new MeshBasicMaterial(),
  metal: new MeshBasicMaterial(),
});
const stands: PitchedTent[] = [
  {
    camp: "base-camp",
    index: 0,
    door: 12,
    trail: { x: 1, y: 2, z: -3 },
    at: { x: 3.5, y: 1.2, z: -8.25 },
    heading: 1.9,
    rubble: true,
  },
  {
    camp: "base-camp",
    index: 1,
    door: 17,
    trail: { x: 1, y: 2, z: -3 },
    at: { x: -4.25, y: 0.4, z: -14.5 },
    heading: 1.62,
    rubble: true,
  },
  {
    camp: "camp-1",
    index: 0,
    door: 600,
    trail: { x: 1, y: 2, z: -3 },
    at: { x: 6.75, y: 2.1, z: -270.5 },
    heading: 2.3,
    rubble: false,
  },
  {
    camp: "camp-1",
    index: 1,
    door: 605,
    trail: { x: 1, y: 2, z: -3 },
    at: { x: 2.5, y: -0.6, z: -275.25 },
    heading: -0.4,
    rubble: false,
  },
];
type Opened = {
  door: BufferGeometry;
  innerDoor: { geometry: BufferGeometry; visible: boolean };
  puller: { position: Vector3; quaternion: Quaternion; visible: boolean };
};
const tents = stands.map((pitched) => {
  const made = new CampTent(pitched, form, cloth, materials(), ground, new Group(), true);
  const inside = made as unknown as Opened & {
    flyMesh: { geometry: BufferGeometry };
    hinge: { from: Vector3; way: Vector3; sign: number };
    group: Group;
  };
  const parts = (made.group.children as unknown as { geometry?: BufferGeometry }[]).map(
    (child) => child.geometry ?? null,
  );
  const opens = [0.15, 0.3, 0.5, 0.75, 1].map((open) => {
    made.update(open, 1, true, 0);
    return {
      open,
      door: geometry(inside.door.geometry),
      innerDoor: geometry(inside.innerDoor.geometry),
      innerShown: inside.innerDoor.visible,
      puller: {
        at: v(inside.puller.position),
        turn: inside.puller.quaternion.toArray().map(n),
        shown: inside.puller.visible,
      },
    };
  });
  // Without its stones drawn, as where the rocks' models stand for them.
  const plain = new CampTent(pitched, form, cloth, materials(), ground, new Group(), false);
  const plainParts = plain.group.children as unknown as { geometry?: BufferGeometry }[];
  return {
    camp: pitched.camp,
    index: pitched.index,
    at: v(pitched.at),
    heading: pitched.heading,
    rubble: pitched.rubble,
    frame: matrix(made.frame),
    lanternOwn: v(made.lanternOwn),
    lantern: v(made.lantern),
    hinge: { from: v(inside.hinge.from), way: v(inside.hinge.way), sign: inside.hinge.sign },
    triangles: made.triangles,
    stones: made.stones.map(({ at, size, turn }) => [...v(at), n(size), n(turn)]),
    // The group's children in order: the fly, the door, the puller, the zip, the outside, the
    // sleeves, then the stakes on snow.
    fly: geometry(parts[0] as BufferGeometry),
    puller: geometry(parts[2] as BufferGeometry),
    zip: geometry(parts[3] as BufferGeometry),
    outside: geometry(parts[4] as BufferGeometry),
    outsidePlain: geometry(plainParts[4]?.geometry as BufferGeometry),
    sleeves: geometry(parts[5] as BufferGeometry),
    stakes: pitched.rubble ? null : geometry(parts[6] as BufferGeometry),
    opens,
  };
});

// Base Camp's big dome.
const dome = new BigDome(sizes.dome.width, sizes.dome.height);
const domes = {
  tall: n(dome.tall),
  lamp: v(dome.lamp),
  at: [
    [0, 0],
    [1.2, 0.3],
    [-2.5, 0.8],
    [3, 1],
  ].map(([round = 0, up = 0]) => v(dome.at(round, up))),
  cloth: geometry(dome.cloth()),
  far: geometry(dome.cloth(0x4a78c9)),
  trim: geometry(dome.trim((x, z) => ground(x + 2, z - 5) - 0.4)),
};

// What's in a tent, with and without the pack's model, at Base Camp with the guitar and higher.
const glow = new GlowMaterial(light, 1.6);
const packModel = {
  geometry: new BufferGeometry(),
  material: new MeshBasicMaterial(),
  size: { x: 0.4, y: 0.78, z: 0.3 },
  bottom: 0,
} as unknown as Model;
const kits = [
  { guitar: true, modelled: true },
  { guitar: false, modelled: false },
].map(({ guitar, modelled }) => {
  const kit = new TentKit(
    form,
    { cloth: new MeshBasicMaterial(), metal: new MeshBasicMaterial(), glow },
    light,
    guitar,
    modelled ? packModel : null,
  );
  const meshes = (
    kit.group.children as unknown as { geometry?: BufferGeometry; isMesh?: boolean }[]
  ).filter((child) => child.isMesh === true);
  const [clothMesh, metalMesh, flame, globe, boots, ...rest] = meshes;
  return {
    guitar,
    modelled,
    triangles: kit.triangles,
    cloth: geometry(clothMesh?.geometry as BufferGeometry),
    metal: geometry(metalMesh?.geometry as BufferGeometry),
    flame: geometry(flame?.geometry as BufferGeometry),
    globe: geometry(globe?.geometry as BufferGeometry),
    boots: geometry(boots?.geometry as BufferGeometry),
    pouches: rest.slice(0, 6).map((mesh) => geometry(mesh.geometry as BufferGeometry)),
    canisters: rest.slice(6, 8).map((mesh) => geometry(mesh.geometry as BufferGeometry)),
  };
});
const steam = new Steam(light, TentKit.STOVE.across, 0.275, -TentKit.STOVE.along, 0.065);
const steamGeometry = steam.points.geometry;
const puffs = {
  starts: Array.from(steamGeometry.getAttribute("position").array).map(n),
  seeds: Array.from(steamGeometry.getAttribute("aSeed").array).map(n),
};

// The way in and out, frame by frame: outside, in, sat, to the stove and back, out again; and
// one first seen inside.
const tent = stands[0] as PitchedTent;
const standing: Standing = { at: { x: 6, y: 2, z: -9 }, heading: 0.2, yaw: 0.3, pitch: -0.1 };
const way = new TentWay();
const frames: unknown[] = [];
const script: { frames: number; sheltered: boolean; tent: boolean; stove: boolean }[] = [
  { frames: 3, sheltered: false, tent: false, stove: false },
  { frames: 50, sheltered: true, tent: true, stove: false },
  { frames: 15, sheltered: true, tent: true, stove: true },
  { frames: 15, sheltered: true, tent: true, stove: false },
  { frames: 8, sheltered: true, tent: true, stove: true },
  { frames: 45, sheltered: false, tent: false, stove: false },
];
for (const part of script) {
  for (let frame = 0; frame < part.frames; frame += 1) {
    const seconds = 0.1 + 0.013 * ((frames.length * 7) % 5);
    const passed = way.advance(
      seconds,
      part.sheltered,
      part.tent ? tent : null,
      standing,
      part.stove,
    );
    frames.push({ seconds: n(seconds), ...part, passing: passing(passed), passage: way.passage });
  }
}
const seenInside = new TentWay();
const firstSeen = passing(seenInside.advance(0.1, true, tent, standing, false));

const fixtures: Record<string, unknown> = {
  about: "Made by godot/tools/camp-fixtures.ts from today's 3D game (#454).",
  shape,
  sheets,
  shapes,
  tents,
  domes,
  kits,
  packStanding: matrix(TentKit.packStanding()),
  puffs,
  way: { frames, firstSeen },
};
writeFileSync(
  OUT,
  `{\n${Object.entries(fixtures)
    .map(([key, value]) => `${JSON.stringify(key)}: ${JSON.stringify(value)}`)
    .join(",\n")}\n}\n`,
);
console.log(`Wrote ${OUT}`);
