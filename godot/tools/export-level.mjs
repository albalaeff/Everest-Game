// Exports today's 3D Icefall from the three.js game into the Godot test (#393): the valley's walls
// and the far mountains, the ladders, anchors and ropes, as glTF binaries in godot/level/,
// with the route's line, the light by the hour and the benchmark's places as JSON beside them. Both
// engines then draw the same place. The glacier's ground and its towers are no longer exported:
// Godot makes them from the C# core when the level loads (#452, src/World/Glacier.cs), and the
// camps' tents and their kit too (#454, src/Camps/Camps.cs).
//
// Run from the repository's root, with the game's dev server up (`npx vite --port 5173`):
//   node godot/tools/export-level.mjs [http://localhost:5173]
// It needs Playwright's Chromium; in a cloud session, the one at /opt/pw-browsers/chromium.
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

import { chromium } from "playwright";

const here = dirname(fileURLToPath(import.meta.url));
const out = join(here, "..", "level");
const base = process.argv[2] ?? "http://localhost:5173";
const executablePath = existsSync("/opt/pw-browsers/chromium")
  ? "/opt/pw-browsers/chromium"
  : undefined;

/** How far along the route the export's line runs, in metres: past the big crevasse's ladder. */
const ROUTE_TO = 400;

const browser = await chromium.launch({
  executablePath,
  args: ["--enable-unsafe-swiftshader", "--use-angle=swiftshader", "--ignore-gpu-blocklist"],
});
const page = await (await browser.newContext({ viewport: { width: 960, height: 540 } })).newPage();
page.on("pageerror", (error) => console.error("page:", error.message));
await page.goto(`${base}/?3d&god`);
await page.getByRole("button", { name: "I understand" }).click();
await page.locator("#start").getByRole("button", { name: "Alone", exact: true }).click();
await page.getByRole("button", { name: "Climb" }).click();
await page.getByRole("button", { name: "Next: the gear check" }).click();
for (const box of await page.getByRole("checkbox").all()) {
  if (!(await box.isChecked())) {
    await box.check();
  }
}
await page.getByRole("button", { name: "Set off" }).click();
await page.waitForFunction(
  () => Number(document.querySelector("#slope")?.dataset.frames ?? 0) > 2,
  null,
  {
    timeout: 240000,
  },
);
// The scene, caught as the game draws its next frame: no hook in the game's own code.
await page.evaluate(async () => {
  const { IcefallScene } = await import("/src/rendering3d/icefall-scene.ts");
  const draw = IcefallScene.prototype.draw;
  IcefallScene.prototype.draw = function (...args) {
    window.zzScene = this;
    return draw.apply(this, args);
  };
});
await page.waitForFunction(() => window.zzScene !== undefined, null, { timeout: 120000 });

// What each mesh is, by the material it's drawn with, and the arrays it goes to Godot with.
await page.evaluate((routeTo) => {
  const scene = window.zzScene;
  const toBase64 = (typed) => {
    const bytes = new Uint8Array(typed.buffer, typed.byteOffset, typed.byteLength);
    let text = "";
    for (let at = 0; at < bytes.length; at += 0x8000) {
      text += String.fromCharCode(...bytes.subarray(at, at + 0x8000));
    }
    return btoa(text);
  };
  /** The kind of thing a mesh draws, or null to leave it out. */
  const kindOf = (mesh) => {
    const material = Array.isArray(mesh.material) ? mesh.material[0] : mesh.material;
    const name = material.constructor.name;
    const attributes = mesh.geometry.attributes;
    // The glacier's ground and its towers are made in Godot from the C# core (#452).
    if (name === "GroundMaterial") {
      return null;
    }
    if (attributes.aDebris) {
      return mesh.geometry.boundingSphere?.radius > 3000 || mesh.layers.mask === 4
        ? "mountains"
        : "walls";
    }
    if (name === "KitMaterial") {
      return "kit";
    }
    if (name === "RopeMaterial") {
      return "ropes";
    }
    return null;
  };
  const value = (attribute, index, item = 0) =>
    attribute ? attribute.getComponent(index, item) : 0;
  /** A mesh's triangles as world-space arrays, its instances laid out, its own numbers packed
   * where Godot's glTF importer keeps them: UV (TEXCOORD_0), UV2 (TEXCOORD_1) and COLOR_0. */
  const extract = (mesh, kind) => {
    let geometry = mesh.geometry;
    if (!geometry.attributes.normal) {
      geometry = geometry.clone();
      geometry.computeVertexNormals();
    }
    const { attributes } = geometry;
    const position = attributes.position;
    const normal = attributes.normal;
    const index = geometry.index;
    const range = geometry.drawRange;
    const total = index ? index.count : position.count;
    const first = Math.max(range.start, 0);
    const last = Math.min(first + (Number.isFinite(range.count) ? range.count : total), total);
    const corners = [];
    for (let at = first; at < last; at += 1) {
      corners.push(index ? index.getX(at) : at);
    }
    const used = new Int32Array(position.count).fill(-1);
    const order = [];
    for (const corner of corners) {
      if (used[corner] < 0) {
        used[corner] = order.length;
        order.push(corner);
      }
    }
    const instances = mesh.isInstancedMesh ? mesh.count : 1;
    const vertices = order.length * instances;
    const positions = new Float32Array(vertices * 3);
    const normals = new Float32Array(vertices * 3);
    const uv = new Float32Array(vertices * 2);
    const uv2 = new Float32Array(vertices * 2);
    const colors = new Float32Array(vertices * 4);
    const indices = new Uint32Array(corners.length * instances);
    mesh.updateMatrixWorld(true);
    const Matrix4 = mesh.matrixWorld.constructor;
    const Matrix3 = mesh.normalMatrix.constructor;
    const Vector3 = mesh.position.constructor;
    const matrix = new Matrix4();
    const instanceMatrix = new Matrix4();
    const normalMatrix = new Matrix3();
    const point = new Vector3();
    const facing = new Vector3();
    const material = Array.isArray(mesh.material) ? mesh.material[0] : mesh.material;
    const shine = material.uniforms?.uShine?.value ?? material.uniforms?.uSpecular?.value ?? 0;
    for (let instance = 0; instance < instances; instance += 1) {
      matrix.copy(mesh.matrixWorld);
      if (mesh.isInstancedMesh) {
        mesh.getMatrixAt(instance, instanceMatrix);
        matrix.multiply(instanceMatrix);
      }
      normalMatrix.getNormalMatrix(matrix);
      const offset = instance * order.length;
      order.forEach((source, local) => {
        const at = offset + local;
        point.fromBufferAttribute(position, source);
        if (kind === "ropes" && attributes.aAcross) {
          // A rope's points lie on its line, and its shader puts each out round it, by its radius
          // or a pixel's width, whichever is more: the line goes as it is, the way out as the
          // normal, the radius in UV2's second number.
          facing
            .fromBufferAttribute(attributes.aAcross, source)
            .applyMatrix3(normalMatrix)
            .normalize();
        } else {
          facing.fromBufferAttribute(normal, source).applyMatrix3(normalMatrix).normalize();
        }
        point.applyMatrix4(matrix);
        positions.set([point.x, point.y, point.z], at * 3);
        normals.set([facing.x, facing.y, facing.z], at * 3);
        // An instanced attribute is read by instance, the others by vertex.
        const read = (name, item = 0) => {
          const attribute = attributes[name];
          if (!attribute) {
            return 0;
          }
          return value(attribute, attribute.isInstancedBufferAttribute ? instance : source, item);
        };
        if (kind === "ground" || kind === "seracs") {
          uv.set([read("aDepth"), read("aSide")], at * 2);
          uv2.set([read("aKind"), read("aStone")], at * 2);
          const open = attributes.aOpen ? read("aOpen") : 1;
          colors.set([open, open, open, open], at * 4);
        } else if (kind === "walls" || kind === "mountains") {
          uv.set([read("aDebris"), 0], at * 2);
          colors.set([1, 1, 1, 1], at * 4);
        } else {
          if (attributes.uv) {
            uv.set([read("uv", 0), read("uv", 1)], at * 2);
          }
          const coloured = attributes.aColor ?? attributes.color;
          const name = attributes.aColor ? "aColor" : "color";
          const rgb = coloured
            ? [read(name, 0), read(name, 1), coloured.itemSize > 2 ? read(name, 2) : read(name, 0)]
            : [1, 1, 1];
          colors.set([...rgb, 1], at * 4);
          uv2.set([shine, attributes.aRadius ? read("aRadius") : 0], at * 2);
        }
      });
      corners.forEach((corner, at) => {
        indices[instance * corners.length + at] = offset + used[corner];
      });
    }
    return {
      name: kind,
      vertices,
      triangles: indices.length / 3,
      positions: toBase64(positions),
      normals: toBase64(normals),
      uv: toBase64(uv),
      uv2: toBase64(uv2),
      colors: toBase64(colors),
      indices: toBase64(indices),
      box: (() => {
        let min = [Infinity, Infinity, Infinity];
        let max = [-Infinity, -Infinity, -Infinity];
        for (let at = 0; at < positions.length; at += 3) {
          for (let axis = 0; axis < 3; axis += 1) {
            min[axis] = Math.min(min[axis], positions[at + axis]);
            max[axis] = Math.max(max[axis], positions[at + axis]);
          }
        }
        return { min, max };
      })(),
    };
  };
  /** Every mesh the eye sees, by kind: hidden ones, the sky's dome and the stars left out. */
  const byKind = () => {
    const kinds = {};
    scene.scene.traverseVisible((object) => {
      if (!object.isMesh || object.isSkinnedMesh) {
        return;
      }
      // A climber's gear goes with the climbers, which come later; the camps are Godot's own.
      for (let up = object.parent; up; up = up.parent) {
        if (
          up === scene.climbers?.group ||
          up === scene.held?.group ||
          up === scene.mark?.group ||
          up === scene.camps?.group
        ) {
          return;
        }
      }
      const kind = kindOf(object);
      if (kind === null) {
        return;
      }
      (kinds[kind] ??= []).push(object);
    });
    return kinds;
  };
  window.__kinds = byKind();
  // The fixed ropes and their anchors are drawn only near the eye (FixedLines.DRAWN, out to 120 m;
  // RopeAnchors.SEEN): the eye goes up the route, and each is kept as it's drawn where the eye
  // passes nearest it, so all of them go, each as finely as it's drawn close up.
  const lines = scene.kit?.lines;
  const nearest = new Map();
  if (lines !== undefined) {
    const { terrain } = scene.world.physics;
    const eye = scene.camera.position.clone();
    const centre = eye.clone();
    const underLines = (object) => {
      for (let up = object.parent; up; up = up.parent) {
        if (up === lines.group) {
          return true;
        }
      }
      return false;
    };
    for (let along = 0; along <= routeTo; along += 5) {
      const spot = scene.trail.place(terrain.point(along));
      eye.set(spot.x, spot.y + 1.6, spot.z);
      lines.draw(eye);
      lines.group.traverseVisible((object) => {
        if (!object.isMesh || !underLines(object)) {
          return;
        }
        const kind = kindOf(object);
        if (kind === null) {
          return;
        }
        object.geometry.computeBoundingSphere();
        object.updateMatrixWorld(true);
        centre.copy(object.geometry.boundingSphere.center).applyMatrix4(object.matrixWorld);
        const far = centre.distanceTo(eye);
        const kept = nearest.get(object);
        if (kept === undefined || far < kept.far) {
          nearest.set(object, { kind, far, mesh: extract(object, kind) });
        }
      });
    }
    lines.draw(scene.camera.position);
    for (const kind of Object.keys(window.__kinds)) {
      window.__kinds[kind] = window.__kinds[kind].filter((object) => !underLines(object));
    }
  }
  const gathered = {};
  for (const { kind, mesh } of nearest.values()) {
    (gathered[kind] ??= []).push(mesh);
    window.__kinds[kind] ??= [];
  }
  // A mesh with nothing in it (a kit's part not built yet) is left out: glTF has no empty accessor.
  window.__export = (kind) =>
    [...window.__kinds[kind].map((mesh) => extract(mesh, kind)), ...(gathered[kind] ?? [])].filter(
      (mesh) => mesh.vertices > 0 && mesh.triangles > 0,
    );
}, ROUTE_TO);

const counts = await page.evaluate(() =>
  Object.fromEntries(Object.entries(window.__kinds).map(([kind, meshes]) => [kind, meshes.length])),
);
console.log("meshes by kind:", counts);

/** A glTF binary of `meshes`, one node each, every one drawn with one material named for the
 * kind: Godot's side gives each kind its own shader by that name. */
function glb(kind, meshes) {
  const chunks = [];
  let length = 0;
  const bufferViews = [];
  const accessors = [];
  const add = (bytes, target) => {
    const padding = (4 - (length % 4)) % 4;
    if (padding) {
      chunks.push(Buffer.alloc(padding));
      length += padding;
    }
    bufferViews.push({
      buffer: 0,
      byteOffset: length,
      byteLength: bytes.length,
      ...(target ? { target } : {}),
    });
    chunks.push(bytes);
    length += bytes.length;
    return bufferViews.length - 1;
  };
  const gltfMeshes = [];
  const nodes = [];
  meshes.forEach((mesh, number) => {
    const floats = (b64) => Buffer.from(b64, "base64");
    const accessor = (bytes, type, count, extra = {}) => {
      const view = add(bytes, 34962);
      accessors.push({ bufferView: view, componentType: 5126, count, type, ...extra });
      return accessors.length - 1;
    };
    const positions = floats(mesh.positions);
    const attributes = {
      POSITION: accessor(positions, "VEC3", mesh.vertices, {
        min: mesh.box.min,
        max: mesh.box.max,
      }),
      NORMAL: accessor(floats(mesh.normals), "VEC3", mesh.vertices),
      TEXCOORD_0: accessor(floats(mesh.uv), "VEC2", mesh.vertices),
      TEXCOORD_1: accessor(floats(mesh.uv2), "VEC2", mesh.vertices),
      COLOR_0: (() => {
        // Colours a byte each, as glTF allows: a quarter of the floats' size.
        const source = floats(mesh.colors);
        const values = new Float32Array(source.buffer, source.byteOffset, source.length / 4);
        const bytes = Buffer.from(
          Uint8Array.from(values, (value) => Math.round(Math.min(Math.max(value, 0), 1) * 255)),
        );
        const view = add(bytes, 34962);
        accessors.push({
          bufferView: view,
          componentType: 5121,
          normalized: true,
          count: mesh.vertices,
          type: "VEC4",
        });
        return accessors.length - 1;
      })(),
    };
    const wide = Buffer.from(mesh.indices, "base64");
    const indices32 = new Uint32Array(wide.buffer, wide.byteOffset, wide.length / 4);
    let indexBytes = wide;
    let componentType = 5125;
    if (mesh.vertices < 65536) {
      const narrow = Uint16Array.from(indices32);
      indexBytes = Buffer.from(narrow.buffer);
      componentType = 5123;
    }
    const indexView = add(indexBytes, 34963);
    accessors.push({
      bufferView: indexView,
      componentType,
      count: indices32.length,
      type: "SCALAR",
    });
    gltfMeshes.push({
      name: `${kind}-${number}`,
      primitives: [{ attributes, indices: accessors.length - 1, material: 0 }],
    });
    nodes.push({ name: `${kind}-${number}`, mesh: number });
  });
  const padding = (4 - (length % 4)) % 4;
  if (padding) {
    chunks.push(Buffer.alloc(padding));
    length += padding;
  }
  const json = {
    asset: { version: "2.0", generator: "Everest export-level.mjs (#393)" },
    scene: 0,
    scenes: [{ name: kind, nodes: nodes.map((_, at) => at) }],
    nodes,
    meshes: gltfMeshes,
    materials: [
      {
        name: kind,
        pbrMetallicRoughness: {
          baseColorFactor: [1, 1, 1, 1],
          metallicFactor: 0,
          roughnessFactor: 1,
        },
      },
    ],
    accessors,
    bufferViews,
    buffers: [{ byteLength: length }],
  };
  let text = Buffer.from(JSON.stringify(json));
  text = Buffer.concat([text, Buffer.alloc((4 - (text.length % 4)) % 4, 0x20)]);
  const binary = Buffer.concat(chunks);
  const header = Buffer.alloc(12);
  header.writeUInt32LE(0x46546c67, 0);
  header.writeUInt32LE(2, 4);
  header.writeUInt32LE(12 + 8 + text.length + 8 + binary.length, 8);
  const chunkHeader = (size, type) => {
    const head = Buffer.alloc(8);
    head.writeUInt32LE(size, 0);
    head.writeUInt32LE(type, 4);
    return head;
  };
  return Buffer.concat([
    header,
    chunkHeader(text.length, 0x4e4f534a),
    text,
    chunkHeader(binary.length, 0x004e4942),
    binary,
  ]);
}

mkdirSync(out, { recursive: true });
const summary = {};
for (const kind of Object.keys(counts)) {
  const meshes = await page.evaluate((name) => window.__export(name), kind);
  const file = join(out, `${kind}.glb`);
  const bytes = glb(kind, meshes);
  writeFileSync(file, bytes);
  summary[kind] = {
    meshes: meshes.length,
    vertices: meshes.reduce((sum, mesh) => sum + mesh.vertices, 0),
    triangles: meshes.reduce((sum, mesh) => sum + mesh.triangles, 0),
    megabytes: +(bytes.length / 1e6).toFixed(2),
  };
  console.log(kind, summary[kind]);
}

// The route's line: where the feet go from Base Camp to past the big crevasse, on the ground and
// over the ladders, in the world's metres, every quarter metre of the way; and the light by the
// hour on a clear day, as today's game lights its scene (`SceneLight`), for the sun by the clock.
const layout = JSON.parse(
  readFileSync(join(here, "..", "..", "content", "route", "icefall.json"), "utf8"),
).layout;
const extras = await page.evaluate(
  async ({ to, ladders }) => {
    const scene = window.zzScene;
    const { terrain } = scene.world.physics;
    const { trail } = scene;
    const points = [];
    const put = (point, along, ladder) => {
      const spot = trail.place(point);
      points.push([
        +along.toFixed(4),
        +spot.x.toFixed(4),
        +spot.y.toFixed(4),
        +spot.z.toFixed(4),
        +trail.heading(point.x).toFixed(5),
        ladder,
      ]);
    };
    for (let along = 0; along <= to + 1e-9; along += 0.25) {
      const ladder = ladders.find((one) => along >= one.from && along < one.to);
      if (ladder === undefined) {
        put(terrain.point(along), along, null);
        continue;
      }
      const start = terrain.point(ladder.from);
      const finish = terrain.point(ladder.to);
      const length = Math.hypot(finish.x - start.x, finish.y - start.y);
      const steps = Math.max(1, Math.round(length / 0.25));
      for (let step = 0; step < steps; step += 1) {
        const share = step / steps;
        put(
          { x: start.x + (finish.x - start.x) * share, y: start.y + (finish.y - start.y) * share },
          ladder.from + (ladder.to - ladder.from) * share,
          ladder.id,
        );
      }
      along = ladder.to - 0.25;
    }
    const { SceneLight } = await import("/src/rendering3d/scene-light.ts");
    const { Atmosphere } = await import("/src/rendering/atmosphere.ts");
    const light = new SceneLight();
    const hours = [];
    const rgb = (colour) => [colour.r, colour.g, colour.b].map((value) => +value.toFixed(5));
    for (let quarter = 0; quarter <= 96; quarter += 1) {
      const seconds = quarter * 900;
      light.set(seconds, Atmosphere.at(seconds, "clear", 5400), false, 0);
      const { uniforms } = light;
      hours.push({
        hour: quarter / 4,
        sun: light.sunAt.toArray().map((value) => +value.toFixed(5)),
        lightDir: uniforms.uSunDir.value.toArray().map((value) => +value.toFixed(5)),
        lightColor: rgb(uniforms.uSunColor.value),
        sky: rgb(uniforms.uSkyColor.value),
        bounce: rgb(uniforms.uBounceColor.value),
        fog: rgb(uniforms.uFogColor.value),
        fogDensity: +uniforms.uFogDensity.value.toFixed(6),
        exposure: +uniforms.uExposure.value.toFixed(4),
        zenith: rgb(light.zenith),
        horizon: rgb(light.horizon),
        stars: +light.stars.toFixed(4),
        disc: +light.disc.toFixed(4),
      });
    }
    const climbers = Object.fromEntries(
      ["player", "teammate", "pemba"].flatMap((id) => {
        try {
          const { x, y } = scene.world.physics.climber(id);
          const spot = trail.place({ x, y });
          return [[id, [spot.x, spot.y, spot.z].map((value) => +value.toFixed(3))]];
        } catch {
          // Alone, the teammate isn't on the slope.
          return [];
        }
      }),
    );
    return { points, hours, climbers, span: trail.span };
  },
  { to: ROUTE_TO, ladders: layout.ladders.map(({ id, from, to }) => ({ id, from, to })) },
);
writeFileSync(
  join(out, "route.json"),
  `${JSON.stringify({
    note: "The route's line from today's 3D Icefall (export-level.mjs, #393): [along, x, y, z, heading, ladder] every quarter metre; the world's metres, -z up the valley.",
    span: extras.span,
    ladders: layout.ladders.filter(({ from }) => from < ROUTE_TO),
    climbers: extras.climbers,
    points: extras.points,
  })}\n`,
);
writeFileSync(
  join(out, "light.json"),
  `${JSON.stringify({ note: "Today's SceneLight on a clear day at 5,400 m, every quarter hour (export-level.mjs, #393).", hours: extras.hours }, null, 1)}\n`,
);
console.log("route points:", extras.points.length, "climbers:", JSON.stringify(extras.climbers));
await browser.close();
writeFileSync(join(out, "export-summary.json"), `${JSON.stringify(summary, null, 2)}\n`);
