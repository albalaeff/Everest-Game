import { GLSL3, NormalBlending, ShaderMaterial } from "three";

import { SceneLight } from "./scene-light";

/**
 * How the grains of snow a boot kicks up are drawn (#352): each a soft round speck, as big as it
 * is in metres at its distance, lit as the snow it came from is, by the sun where the sun reaches
 * it, the sky and the snow's own light thrown back up, and the headlamp, and seen through the air
 * as everything is. Each grain's light is worked out once, at its point, not at every pixel of it.
 */
export class SnowGrainMaterial extends ShaderMaterial {
  private static readonly VERTEX = /* glsl */ `
    in vec2 aGrain;
    uniform float uPixelsAMetre;
    out vec3 vColour; out float vShown;
    ${SceneLight.GLSL}
    void main() {
      vec4 point = modelMatrix * vec4(position, 1.0);
      vec4 seen = viewMatrix * point;
      // A grain catches the light from every side: half of it faces the sun, wherever it is.
      float lit = sunlit(point.xyz, vec3(0.0, 1.0, 0.0));
      vec3 away = uLampPos - point.xyz;
      float lampFar = length(away);
      float cone = smoothstep(0.80, 0.96, dot(-away / lampFar, uLampDir));
      vec3 light = uSkyColor * 0.8 + uBounceColor * 0.6
                 + uSunColor * (0.35 + 0.4 * max(uSunDir.y, 0.0)) * lit
                 + uLampColor * cone / (1.0 + lampFar * lampFar * 0.02);
      vColour = toScreen(throughAir(vec3(0.9, 0.92, 0.95) * light, point.xyz));
      vShown = aGrain.y;
      gl_PointSize = aGrain.x * uPixelsAMetre / max(-seen.z, 0.05);
      gl_Position = projectionMatrix * seen;
    }
  `;

  private static readonly FRAGMENT = /* glsl */ `
    precision highp float;
    in vec3 vColour; in float vShown;
    out highp vec4 fragment;
    void main() {
      float out_ = length(gl_PointCoord - 0.5) * 2.0;
      float shown = (1.0 - smoothstep(0.45, 1.0, out_)) * vShown;
      if (shown < 0.01) {
        discard;
      }
      fragment = vec4(vColour, shown);
    }
  `;

  constructor(light: SceneLight) {
    super({
      glslVersion: GLSL3,
      uniforms: { ...light.uniforms, uPixelsAMetre: { value: 1000 } },
      vertexShader: SnowGrainMaterial.VERTEX,
      fragmentShader: SnowGrainMaterial.FRAGMENT,
      transparent: true,
      depthWrite: false,
      blending: NormalBlending,
    });
  }

  /** How many of the drawing's pixels a metre is, a metre from the eye: a grain's size on the
   * screen. */
  set pixelsAMetre(pixels: number) {
    const uniform = this.uniforms.uPixelsAMetre;
    if (uniform !== undefined) {
      uniform.value = pixels;
    }
  }
}
