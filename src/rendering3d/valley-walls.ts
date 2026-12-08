import { BufferAttribute, BufferGeometry, GLSL3, Mesh, ShaderMaterial } from "three";
import type { Texture } from "three";

import { FieldNoise } from "./field-noise";
import { GlacierShape } from "./glacier-shape";
import { SceneLight } from "./scene-light";
import { SunShadows } from "./sun-shadows";

/**
 * The walls of the valley the Icefall comes down (`Valley`): Everest's West Shoulder on the
 * left as the climb goes up, Nuptse's wall on the right, the head of the Western Cwm far ahead
 * under Lhotse, and behind Base Camp the ridge that carries Pumori, with the glacier going on
 * down the valley under its rubble. One mesh of rock and hanging snow, ribbed and fluted down
 * the fall line as Himalayan faces are, finer near the glacier, where the walls rise from the
 * ice's edges, and coarser with distance: the rock and the snow on it are told apart at each
 * pixel from how the face lies, with two texture look-ups. It goes on from where the ground's
 * own meshes end. Made up, not surveyed: the real peaks' shapes come with their own issue.
 */
export class ValleyWalls {
  /** How far apart the mesh's points are near the glacier, where the walls rise from its
   * edges, in metres, and how far from the route's start that goes on, across the valley, down
   * it and up it; past that each gap is wider than the last by `wider`, as far as the mesh
   * reaches each way. */
  private static readonly NEAR = {
    ...{ step: 12, across: 420, behind: 240, ahead: 560 },
    ...{ wider: 1.08, widest: 150 },
  };
  private static readonly ACROSS = 4600;
  private static readonly BEHIND = 4600;
  private static readonly AHEAD = 7400;
  /** How far inside the ground's own meshes this one starts to sink under them, and how far it
   * sinks, in metres. */
  private static readonly UNDER = { from: 4, over: 22, deep: 40 };

  readonly mesh: Mesh;
  readonly triangles: number;

  constructor(shape: GlacierShape, light: SceneLight, snow: Texture, stone: Texture, seed: number) {
    const noise = new FieldNoise(seed + 500);
    const { NEAR, ACROSS, BEHIND, AHEAD } = ValleyWalls;
    const across = ValleyWalls.lines(-ACROSS, -NEAR.across, NEAR.across, ACROSS);
    const along = ValleyWalls.lines(-AHEAD, -NEAR.ahead, NEAR.behind, BEHIND).toReversed();
    const columns = across.length;
    const rows = along.length;
    const positions = new Float32Array(rows * columns * 3);
    const debris = new Float32Array(rows * columns);
    for (const [r, z] of along.entries()) {
      for (const [c, x] of across.entries()) {
        const index = r * columns + c;
        positions.set([x, ValleyWalls.height(shape, x, z), z], 3 * index);
        // The glacier below Base Camp lies under its rubble all the way down the valley.
        debris[index] =
          shape.valley.outside(x, -z) < 0
            ? 1 - FieldNoise.smooth(-30, 30, -z + 40 * (noise.fractal(x / 90, z / 90, 2, 3) - 0.5))
            : 0;
      }
    }
    const indices = new Uint32Array((rows - 1) * (columns - 1) * 6);
    let next = 0;
    for (let r = 0; r < rows - 1; r += 1) {
      for (let c = 0; c < columns - 1; c += 1) {
        const a = r * columns + c;
        const b = a + columns;
        indices.set([a, a + 1, b, b, a + 1, b + 1], next);
        next += 6;
      }
    }
    const geometry = new BufferGeometry();
    geometry.setAttribute("position", new BufferAttribute(positions, 3));
    geometry.setAttribute("aDebris", new BufferAttribute(debris, 1));
    geometry.setIndex(new BufferAttribute(indices, 1));
    geometry.computeVertexNormals();
    this.triangles = indices.length / 3;
    this.mesh = new Mesh(
      geometry,
      new ShaderMaterial({
        glslVersion: GLSL3,
        uniforms: { ...light.uniforms, uSnow: { value: snow }, uStone: { value: stone } },
        vertexShader: /* glsl */ `
          in float aDebris;
          out vec3 vPoint; out vec3 vNormal; out float vDebris;
          void main() { vPoint = position; vNormal = normal; vDebris = aDebris; gl_Position = projectionMatrix * viewMatrix * vec4(position, 1.0); }
        `,
        fragmentShader: /* glsl */ `
          precision highp float;
          uniform sampler2D uSnow; uniform sampler2D uStone;
          in vec3 vPoint; in vec3 vNormal; in float vDebris;
          out highp vec4 fragment;
          ${SceneLight.GLSL}
          void main() {
            vec3 normal = normalize(vNormal);
            vec4 broad = texture(uStone, vPoint.xz * 0.0011);
            vec4 fine = texture(uStone, vec2(vPoint.x + vPoint.z, vPoint.y) * 0.006);
            vec4 drift = texture(uSnow, vPoint.xz * 0.0031);
            // Ribs and flutings: fine along a face and long down it, as avalanches cut them.
            bool sideways = abs(normal.x) > abs(normal.z);
            float along = sideways ? vPoint.z : vPoint.x;
            vec3 acrossFace = sideways ? vec3(0.0, 0.0, 1.0) : vec3(1.0, 0.0, 0.0);
            float steep = 1.0 - normal.y;
            vec4 ribs = texture(uSnow, vec2(along * 0.0042 + broad.b * 0.4, vPoint.y * 0.0006));
            vec4 flutes = texture(uSnow, vec2(along * 0.019, vPoint.y * 0.0016 + broad.b));
            float cut = ((ribs.b - 0.5) * 1.6 + (flutes.b - 0.5) * 0.8) * smoothstep(0.15, 0.5, steep);
            vec3 fluted = normalize(normal + acrossFace * ((ribs.r - 0.5) * 2.4 + (flutes.r - 0.5) * 1.5) * smoothstep(0.12, 0.45, steep));
            vec3 rough = normalize(fluted + vec3(fine.r - 0.5, 0.0, fine.g - 0.5) * 0.35 + vec3(broad.r - 0.5, 0.0, broad.g - 0.5) * 0.3);
            float lying = normal.y + (broad.b - 0.5) * 0.36 + (fine.b - 0.5) * 0.2 + cut * 0.22;
            float snow = smoothstep(0.6, 0.7, lying);
            // The lower glacier's rubble, snow lying on it in patches.
            snow *= 1.0 - vDebris * smoothstep(0.3, 0.55, fine.b * 0.6 + broad.b * 0.5);
            float strata = texture(uStone, vec2(vPoint.x * 0.0004, vPoint.y * 0.004 + broad.b * 0.3)).b;
            vec3 rock = mix(vec3(0.06, 0.056, 0.058), vec3(0.23, 0.19, 0.16), strata * 0.7 + fine.b * 0.3);
            // A band of paler, yellower rock across the faces, as the Himalaya's have.
            rock = mix(rock, vec3(0.34, 0.28, 0.19), 0.6 * smoothstep(0.62, 0.72, strata) * (1.0 - smoothstep(0.78, 0.86, strata)));
            vec3 colour = mix(rock, vec3(0.93, 0.95, 0.97) * (0.88 + 0.12 * drift.b), snow);
            vec3 surface = normalize(mix(rough, fluted + (drift.rgb - 0.5).xzy * vec3(0.25, 0.0, 0.25), snow));
            // A gully holds less of the sky than the rib beside it.
            float open = 1.0 - 0.45 * smoothstep(0.0, -0.5, cut) * smoothstep(0.15, 0.5, steep);
            float towards = max(dot(surface, uSunDir), 0.0);
            vec3 ambient = mix(uBounceColor * 0.6, uSkyColor, surface.y * 0.5 + 0.5) * open;
            vec3 shaded = colour * (ambient + uSunColor * towards * (0.5 + 0.5 * open));
            fragment = vec4(toScreen(throughAir(shaded, vPoint)), 1.0);
          }
        `,
      }),
    );
    this.mesh.matrixAutoUpdate = false;
    this.mesh.frustumCulled = false;
    // The walls throw no shadow of their own onto the map: they're too far for it to reach.
    this.mesh.layers.set(SunShadows.SKY);
  }

  /** Where the mesh's lines of points are, one way: `step` apart between `from` and `to`, and
   * each gap wider than the last from there out to `least` and to `most`. */
  private static lines(least: number, from: number, to: number, most: number): readonly number[] {
    const { step, wider, widest } = ValleyWalls.NEAR;
    const lines: number[] = [];
    for (let at = from; at <= to; at += step) {
      lines.push(at);
    }
    let gap = step;
    for (let at = (lines.at(-1) ?? to) + gap; at < most; at += gap) {
      lines.push(at);
      gap = Math.min(gap * wider, widest);
    }
    lines.push(most);
    gap = step;
    for (let at = from - gap; at > least; at -= gap) {
      lines.unshift(at);
      gap = Math.min(gap * wider, widest);
    }
    lines.unshift(least);
    return lines;
  }

  /** How high the mesh is at a point of the world: the glacier's own surface and the valley's
   * sides on it (`GlacierShape.beyond`), which the ground's own meshes are cut from too, so the
   * two meet at their edges; under the ground's meshes it sinks out of sight. */
  private static height(shape: GlacierShape, x: number, z: number): number {
    const { UNDER } = ValleyWalls;
    const upValley = -z;
    const first = shape.rows[0]?.x ?? 0;
    const last = shape.rows.at(-1)?.x ?? 0;
    const held = Math.min(Math.max(upValley, first), last);
    const inside = Math.min(
      GlacierShape.HALF_WIDTH - Math.abs(x - shape.asideOf(held)),
      upValley - first,
      last - upValley,
    );
    const sunk = UNDER.deep * FieldNoise.smooth(UNDER.from, UNDER.from + UNDER.over, inside);
    return shape.beyond(x, z) - sunk;
  }
}
