import { GLSL3, ShaderMaterial } from "three";
import type { Texture } from "three";

import { KitMaterial } from "./kit-material";
import { SceneLight } from "./scene-light";

/**
 * How a rope is drawn (#329): the fixed lines, the cowstails, the anchors' knots and slings. A
 * `RopeStrand` gives each point of its tube the rope's centre there, the way out from it, the
 * way along it, how far along it and how far round it the point is; the radius is put on here,
 * on the graphics card. A 9 mm rope is under a pixel a few metres off, and a line thinner than a
 * pixel comes and goes as it moves: so the radius is never less than a pixel's, and the sheath's
 * braid fades into its colour as it widens. Close to, the sheath's yarns are seen (`TextureBaker.ROPE`):
 * wound round the core, their tracers a light and a dark colour, their grooves in shade. It's lit
 * as the rest of the kit is (`KitMaterial.LIT`), with cloth's dull glint.
 */
export class RopeMaterial extends ShaderMaterial {
  /** How long the sheath's pattern is along the rope, once round it, in metres: a yarn's turn
   * at 45° round a 9 mm rope. */
  static readonly BRAID_METRES = 0.028;
  /** How many pixels across a rope is drawn at the thinnest. */
  private static readonly LEAST_PIXELS = 1.3;

  private static readonly VERTEX = /* glsl */ `
    in vec3 aColor; in vec3 aAcross; in vec3 aAhead; in float aAlong; in float aRound; in float aRadius;
    uniform float uPixel;
    out vec3 vPoint; out vec3 vNormal; out vec3 vAhead; out vec3 vColor; out vec2 vBraid; out float vSharp;
    void main() {
      vec4 centre = modelMatrix * vec4(position, 1.0);
      vec3 across = normalize(mat3(modelMatrix) * aAcross);
      float far = length(cameraPosition - centre.xyz);
      float radius = max(aRadius, far * uPixel * ${(RopeMaterial.LEAST_PIXELS / 2).toFixed(3)});
      vSharp = aRadius / radius;
      vec3 point = centre.xyz + across * radius;
      vPoint = point; vNormal = across; vAhead = normalize(mat3(modelMatrix) * aAhead);
      vColor = aColor;
      vBraid = vec2(aRound, aAlong / ${RopeMaterial.BRAID_METRES.toFixed(4)});
      gl_Position = projectionMatrix * viewMatrix * vec4(point, 1.0);
    }
  `;

  private static readonly FRAGMENT = /* glsl */ `
    precision highp float;
    uniform sampler2D uBraid; uniform float uShine; uniform float uGloss;
    in vec3 vPoint; in vec3 vNormal; in vec3 vAhead; in vec3 vColor; in vec2 vBraid; in float vSharp;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    ${KitMaterial.LIT}
    void main() {
      vec3 normal = normalize(vNormal);
      vec3 ahead = normalize(vAhead - normal * dot(vAhead, normal));
      vec3 round = cross(normal, ahead);
      vec4 braid = texture(uBraid, vBraid);
      // The yarn's slopes tip the normal along the rope and round it; seen from far off, where
      // the rope is drawn wider than it is, the braid fades into the rope's colour.
      float sharp = smoothstep(0.25, 0.9, vSharp);
      normal = normalize(normal + (ahead * (braid.r - 0.5) + round * (braid.g - 0.5)) * 1.6 * sharp);
      vec3 colour = vColor;
      vec3 tracer = braid.b > 0.75 ? colour * 0.18 : mix(colour, vec3(0.92, 0.92, 0.88), 0.75);
      colour = mix(colour, tracer, step(0.25, braid.b) * sharp);
      colour *= mix(1.0, 0.55 + 0.45 * braid.a, sharp);
      fragment = vec4(toScreen(throughAir(kitLit(colour, normal, vPoint, uShine, uGloss), vPoint)), 1.0);
    }
  `;

  /** `braid` is the sheath's pattern (`TextureBaker.ROPE`). */
  constructor(light: SceneLight, braid: Texture) {
    super({
      glslVersion: GLSL3,
      uniforms: {
        ...light.uniforms,
        uBraid: { value: braid },
        uShine: { value: 0.12 },
        uGloss: { value: 14 },
        uPixel: { value: 0.001 },
      },
      vertexShader: RopeMaterial.VERTEX,
      fragmentShader: RopeMaterial.FRAGMENT,
    });
  }

  /** How many of the drawing's pixels a metre is, a metre from the eye: the ropes are kept a
   * pixel or so wide however far off. */
  set pixelsAMetre(pixels: number) {
    const uniform = this.uniforms["uPixel"];
    if (uniform !== undefined) {
      uniform.value = 1 / Math.max(pixels, 1);
    }
  }
}
