import { GLSL3, ShaderMaterial } from "three";

import { SceneLight } from "./scene-light";

/**
 * What gives its own light (#314): a stove's flame, a lantern's globe, a device's lit screen. Each
 * point has its colour, given with the mesh, as bright as `strength` makes it; it's seen through
 * the scene's air and its exposure, as everything is, so a flame is no brighter by day than the
 * snow round it, and dazzles at night.
 */
export class GlowMaterial extends ShaderMaterial {
  private static readonly VERTEX = /* glsl */ `
    in vec3 aColor;
    out vec3 vPoint; out vec3 vColor;
    void main() {
      vec4 point = modelMatrix * vec4(position, 1.0);
      vPoint = point.xyz;
      vColor = aColor;
      gl_Position = projectionMatrix * viewMatrix * point;
    }
  `;

  private static readonly FRAGMENT = /* glsl */ `
    precision highp float;
    uniform float uStrength;
    in vec3 vPoint; in vec3 vColor;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    void main() {
      fragment = vec4(toScreen(throughAir(vColor * uStrength, vPoint)), 1.0);
    }
  `;

  constructor(light: SceneLight, strength: number) {
    super({
      glslVersion: GLSL3,
      uniforms: { ...light.uniforms, uStrength: { value: strength } },
      vertexShader: GlowMaterial.VERTEX,
      fragmentShader: GlowMaterial.FRAGMENT,
    });
  }
}
