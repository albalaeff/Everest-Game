import { BufferAttribute, BufferGeometry, GLSL3, Points, ShaderMaterial } from "three";

import { SceneLight } from "./scene-light";

/**
 * The steam off a pot on the stove (#314): soft puffs that rise from its rim, spread and thin out
 * as they go, drifting on the tent's air, lit by the light inside the tent. Each puff runs its
 * own way up again and again, out of step with the others, so the steam never stops rising while
 * the pot is hot. `amount` is how much of it there is, 0 none to 1 a full boil.
 */
export class Steam {
  /** How many puffs, how high one rises in its life in metres, how long its life is in
   * seconds, and how wide it is at its start and at its end. */
  private static readonly PUFFS = 14;
  private static readonly RISE = 0.42;
  private static readonly LIFE = 2.6;
  private static readonly SIZE = { from: 0.05, to: 0.16 };

  private static readonly VERTEX = /* glsl */ `
    in float aSeed;
    uniform float uSeconds; uniform float uAmount; uniform float uPixels;
    out float vAlpha; out vec3 vPoint;
    void main() {
      float life = fract(uSeconds / ${Steam.LIFE.toFixed(2)} + aSeed);
      vec3 point = position;
      point.y += life * ${Steam.RISE.toFixed(2)};
      point.x += sin(aSeed * 31.0 + life * 3.0) * 0.04 * life;
      point.z += cos(aSeed * 17.0 + life * 2.4) * 0.04 * life;
      vec4 world = modelMatrix * vec4(point, 1.0);
      vPoint = world.xyz;
      vec4 seen = viewMatrix * world;
      float size = mix(${Steam.SIZE.from.toFixed(3)}, ${Steam.SIZE.to.toFixed(3)}, life);
      gl_PointSize = uPixels * size / max(-seen.z, 0.05);
      vAlpha = uAmount * smoothstep(0.0, 0.15, life) * (1.0 - smoothstep(0.45, 1.0, life)) * 0.32;
      gl_Position = projectionMatrix * seen;
    }
  `;

  private static readonly FRAGMENT = /* glsl */ `
    precision highp float;
    in float vAlpha; in vec3 vPoint;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    void main() {
      float far = length(gl_PointCoord - 0.5) * 2.0;
      float alpha = vAlpha * (1.0 - smoothstep(0.15, 1.0, far));
      if (alpha < 0.004) {
        discard;
      }
      vec3 lit = indoors(vPoint, vec3(0.0, 1.0, 0.0)) + uSkyColor * 0.2;
      fragment = vec4(toScreen(vec3(0.92, 0.94, 0.96) * lit), alpha);
    }
  `;

  readonly points: Points;
  private readonly material: ShaderMaterial;

  /** Steam off a pot whose rim's middle is at (`x`, `y`, `z`) of the tent's frame, as wide as
   * `radius`. */
  constructor(light: SceneLight, x: number, y: number, z: number, radius: number) {
    const positions = new Float32Array(Steam.PUFFS * 3);
    const seeds = new Float32Array(Steam.PUFFS);
    for (let puff = 0; puff < Steam.PUFFS; puff += 1) {
      const turn = puff * 2.399963;
      const out = radius * 0.6 * Math.sqrt((puff + 0.5) / Steam.PUFFS);
      positions.set([x + Math.cos(turn) * out, y, z + Math.sin(turn) * out], 3 * puff);
      seeds[puff] = (puff * 0.6180339887) % 1;
    }
    const geometry = new BufferGeometry();
    geometry.setAttribute("position", new BufferAttribute(positions, 3));
    geometry.setAttribute("aSeed", new BufferAttribute(seeds, 1));
    this.material = new ShaderMaterial({
      glslVersion: GLSL3,
      transparent: true,
      depthWrite: false,
      uniforms: {
        ...light.uniforms,
        uAmount: { value: 0 },
        uPixels: { value: 800 },
      },
      vertexShader: Steam.VERTEX,
      fragmentShader: Steam.FRAGMENT,
    });
    this.points = new Points(geometry, this.material);
    this.points.frustumCulled = false;
  }

  /** How much steam there is, 0 to 1, and how many of the screen's pixels a metre is one metre
   * from the eye. */
  update(amount: number, pixels: number): void {
    const { uniforms } = this.material;
    (uniforms.uAmount as { value: number }).value = amount;
    (uniforms.uPixels as { value: number }).value = pixels;
    this.points.visible = amount > 0.01;
  }
}
