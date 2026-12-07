import { Color, GLSL3, ShaderMaterial } from "three";
import type { Texture } from "three";

import { SceneLight } from "./scene-light";

/** A model's textures, as glTF gives them: its colour, the way its surface's every point faces
 * (OpenGL's convention), and its occlusion, roughness and metal, one to a channel. */
export interface ModelTextures {
  readonly map: Texture | null;
  readonly normalMap: Texture | null;
  readonly arm: Texture | null;
}

/**
 * How a model made elsewhere is drawn (#314): a photoscanned rock, a piece of a climber's gear,
 * loaded from glTF with its own textures, its colour, its surface's relief and its roughness, and
 * lit by the scene's one light as everything is, the sun with its shadows, the sky, the snow's
 * light thrown back, the headlamp, a tent's light under its fly, and the air. Drawn many times
 * over where its mesh is.
 */
export class ModelMaterial extends ShaderMaterial {
  private static readonly VERTEX = /* glsl */ `
    out vec3 vPoint; out vec3 vNormal; out vec2 vUv;
    void main() {
      vec4 point = vec4(position, 1.0);
      vec3 facing = normal;
      #ifdef USE_INSTANCING
        point = instanceMatrix * point;
        facing = mat3(instanceMatrix) * facing;
      #endif
      point = modelMatrix * point;
      vPoint = point.xyz;
      vNormal = normalize(mat3(modelMatrix) * facing);
      vUv = uv;
      gl_Position = projectionMatrix * viewMatrix * point;
    }
  `;

  private static readonly FRAGMENT = /* glsl */ `
    precision highp float;
    uniform sampler2D uMap; uniform sampler2D uNormalMap; uniform sampler2D uArm;
    uniform vec3 uTint; uniform float uRelief; uniform float uMetal; uniform float uGrey;
    in vec3 vPoint; in vec3 vNormal; in vec2 vUv;
    out highp vec4 fragment;
    ${SceneLight.GLSL}

    /** The surface's relief from its normal map, laid on its way out by the texture's own
     * frame, worked out from how the point and its place on the texture change across the
     * screen, as no tangents are given. */
    vec3 relieved(vec3 normal) {
      vec3 dp1 = dFdx(vPoint);
      vec3 dp2 = dFdy(vPoint);
      vec2 duv1 = dFdx(vUv);
      vec2 duv2 = dFdy(vUv);
      vec3 across1 = cross(dp2, normal);
      vec3 across2 = cross(normal, dp1);
      vec3 tangent = across1 * duv1.x + across2 * duv2.x;
      vec3 bitangent = across1 * duv1.y + across2 * duv2.y;
      float size = max(dot(tangent, tangent), dot(bitangent, bitangent));
      if (size <= 0.0) {
        return normal;
      }
      vec3 mapped = texture(uNormalMap, vUv).xyz * 2.0 - 1.0;
      mapped.xy *= uRelief;
      float scale = inversesqrt(size);
      return normalize(tangent * mapped.x * scale + bitangent * mapped.y * scale + normal * mapped.z);
    }

    void main() {
      vec3 normal = relieved(normalize(vNormal));
      vec3 own = texture(uMap, vUv).rgb;
      vec3 colour = mix(own, vec3(dot(own, vec3(0.3, 0.59, 0.11))), uGrey) * uTint;
      vec3 arm = texture(uArm, vUv).rgb;
      float occluded = arm.r;
      float rough = clamp(arm.g, 0.05, 1.0);
      float metal = arm.b * uMetal;
      vec3 toEye = normalize(cameraPosition - vPoint);
      float lit = sunlit(vPoint, normalize(vNormal));
      float diffuse = max(dot(normal, uSunDir), 0.0) * lit;
      vec3 ambient = mix(uBounceColor, uSkyColor, normal.y * 0.5 + 0.5) * occluded;
      float gloss = mix(90.0, 4.0, rough);
      float shine = pow(max(dot(normal, normalize(toEye + uSunDir)), 0.0), gloss)
                  * (1.0 - rough) * mix(0.25, 0.9, metal) * lit;
      vec3 toLamp;
      vec3 lamp = lamplight(vPoint, normal, toLamp);
      vec3 base = colour * (1.0 - 0.7 * metal);
      // What it mirrors of the sky and the snow, the smoother the more: metal in its own colour,
      // anything else only edge-on; both white where they're seen edge-on.
      float grazing = 1.0 - max(dot(normal, toEye), 0.0);
      float fresnel = grazing * grazing * grazing * grazing * grazing;
      float polish = (1.0 - rough) * (1.0 - rough);
      vec3 mirror = mix(vec3(0.04 + 0.96 * fresnel), mix(colour, vec3(1.0), fresnel), metal);
      vec3 seen = skyIn(reflect(-toEye, normal), lit) * mirror * polish * occluded;
      vec3 shaded = base * (ambient + uSunColor * diffuse + lamp) + seen
                  + mix(vec3(0.04), colour, metal) * (uSunColor * shine);
      float under = sheltered(vPoint);
      if (under > 0.0) {
        shaded = mix(shaded, base * (indoors(vPoint, normal) * occluded + lamp), under);
      }
      fragment = vec4(toScreen(throughAir(shaded, vPoint)), 1.0);
    }
  `;

  /** `tint` multiplies the model's own colour, `relief` how deep its normal map's relief is,
   * `metal` how much of its metal it keeps, and `grey` how much of its own colour is greyed. */
  constructor(
    light: SceneLight,
    { map, normalMap, arm }: ModelTextures,
    tint = 0xffffff,
    relief = 1,
    metal = 1,
    grey = 0,
  ) {
    super({
      glslVersion: GLSL3,
      uniforms: {
        ...light.uniforms,
        uMap: { value: map },
        uNormalMap: { value: normalMap },
        uArm: { value: arm },
        uTint: { value: new Color(tint) },
        uRelief: { value: normalMap === null ? 0 : relief },
        uMetal: { value: metal },
        uGrey: { value: grey },
      },
      vertexShader: ModelMaterial.VERTEX,
      fragmentShader: ModelMaterial.FRAGMENT,
    });
  }
}
