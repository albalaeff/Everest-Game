import { Color, GLSL3, ShaderMaterial } from "three";

import type { HeadModel } from "./head-model";
import { SceneLight } from "./scene-light";

/**
 * How a climber's real face is drawn (`HeadModel`): its skin's colour, the detail of its pores,
 * wrinkles and stubble from the normal map, and its oil's shine where the specular map says, bent
 * with the figure's bones. Skin lets light into it: its lit side wraps round into the shade, and
 * where light turns to shadow it reddens, as light that has crossed skin does. A face weathered
 * by weeks at altitude is tinted (`tint`); the scene's light is the rest of it.
 */
export class FaceMaterial extends ShaderMaterial {
  private static readonly VERTEX = /* glsl */ `
    #include <skinning_pars_vertex>
    in vec4 tangent;
    out vec3 vPoint; out vec3 vNormal; out vec3 vTangent; out vec3 vBitangent; out vec2 vUv;
    void main() {
      vec3 objectNormal = normal;
      vec3 objectTangent = tangent.xyz;
      vec3 transformed = position;
      #include <skinbase_vertex>
      #ifdef USE_SKINNING
        mat4 skinMatrix = mat4(0.0);
        skinMatrix += skinWeight.x * boneMatX;
        skinMatrix += skinWeight.y * boneMatY;
        skinMatrix += skinWeight.z * boneMatZ;
        skinMatrix += skinWeight.w * boneMatW;
        skinMatrix = bindMatrixInverse * skinMatrix * bindMatrix;
        objectNormal = (skinMatrix * vec4(objectNormal, 0.0)).xyz;
        objectTangent = (skinMatrix * vec4(objectTangent, 0.0)).xyz;
      #endif
      #include <skinning_vertex>
      vec4 point = modelMatrix * vec4(transformed, 1.0);
      vPoint = point.xyz;
      vNormal = normalize(mat3(modelMatrix) * objectNormal);
      vTangent = normalize(mat3(modelMatrix) * objectTangent);
      vBitangent = cross(vNormal, vTangent) * tangent.w;
      vUv = uv;
      gl_Position = projectionMatrix * viewMatrix * point;
    }
  `;

  private static readonly FRAGMENT = /* glsl */ `
    precision highp float;
    uniform sampler2D uSkin; uniform sampler2D uRelief; uniform sampler2D uOil; uniform vec3 uTint;
    in vec3 vPoint; in vec3 vNormal; in vec3 vTangent; in vec3 vBitangent; in vec2 vUv;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    void main() {
      vec3 skin = texture(uSkin, vUv).rgb * uTint;
      vec3 relief = texture(uRelief, vUv).xyz * 2.0 - 1.0;
      vec3 surface = normalize(vNormal);
      vec3 normal = normalize(mat3(normalize(vTangent), normalize(vBitangent), surface) * relief);
      float oil = texture(uOil, vUv).r;
      vec3 toEye = normalize(cameraPosition - vPoint);
      float lit = sunlit(vPoint, surface);
      float towards = dot(normal, uSunDir);
      // Light into the skin: the lit side wraps round, and the edge of the shadow goes red.
      float wrapped = max((towards + 0.3) / 1.3, 0.0);
      float edge = max(1.0 - abs(towards + 0.05) * 3.0, 0.0);
      vec3 into = uSunColor * lit * (wrapped + vec3(0.55, 0.16, 0.08) * edge * 0.6);
      vec3 ambient = mix(uBounceColor, uSkyColor, normal.y * 0.5 + 0.5)
                   * (0.55 + 0.45 * smoothstep(-0.6, 0.6, dot(surface, normal)));
      float shine = pow(max(dot(normal, normalize(toEye + uSunDir)), 0.0), 42.0) * oil * 0.7 * lit;
      float grazing = 1.0 - max(dot(surface, toEye), 0.0);
      vec3 sheen = (uSkyColor + uSunColor * 0.2 * lit) * pow(grazing, 4.0) * 0.18;
      vec3 toLamp;
      vec3 lamp = lamplight(vPoint, normal, toLamp);
      vec3 shaded = skin * (ambient + into + lamp) + uSunColor * shine + sheen * (0.3 + oil);
      fragment = vec4(toScreen(throughAir(shaded, vPoint)), 1.0);
    }
  `;

  /** `head` gives the skin's maps; `tint` weathers it, the sun of weeks at altitude. */
  constructor(light: SceneLight, head: HeadModel, tint = new Color(1, 1, 1)) {
    super({
      glslVersion: GLSL3,
      uniforms: {
        ...light.uniforms,
        uSkin: { value: head.color },
        uRelief: { value: head.normal },
        uOil: { value: head.specular },
        uTint: { value: tint },
      },
      vertexShader: FaceMaterial.VERTEX,
      fragmentShader: FaceMaterial.FRAGMENT,
    });
  }
}
