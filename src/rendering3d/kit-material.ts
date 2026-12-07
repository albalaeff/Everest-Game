import { GLSL3, ShaderMaterial } from "three";
import type { Texture } from "three";

import { SceneLight } from "./scene-light";

/**
 * How everything a climber wears, carries and climbs on is drawn: the down suits, the packs, the
 * ladders' aluminium, the ropes. Each point has its own colour, given with the mesh, so a whole
 * figure is a few meshes of one material; the light is the scene's, with its shadows, and a
 * shine of its own, dull for cloth and bright for metal.
 */
export class KitMaterial extends ShaderMaterial {
  /** How a thing of the kit is lit, from its colour and its normal at a point of the world, with
   * a glint `shineOf` bright and `glossOf` tight: the sun, the sky and the snow's light, the lamp,
   * and the day under a tent's fly; before the air and the screen. It needs `SceneLight.GLSL`.
   * The ropes' material lights them with it too (#329). */
  static readonly LIT = /* glsl */ `
    vec3 kitLit(vec3 colour, vec3 normal, vec3 point, float shineOf, float glossOf) {
      vec3 toEye = normalize(cameraPosition - point);
      float lit = sunlit(point, normal);
      float towards = dot(normal, uSunDir);
      // Cloth lets a little light round its edge: the shaded side is never flat.
      float diffuse = max(towards * 0.9 + 0.1, 0.0) * lit;
      vec3 ambient = mix(uBounceColor * 0.8, uSkyColor, normal.y * 0.5 + 0.5);
      float shine = pow(max(dot(normal, normalize(toEye + uSunDir)), 0.0), glossOf) * shineOf * lit;
      float edge = pow(1.0 - max(dot(normal, toEye), 0.0), 3.0);
      vec3 away = uLampPos - point;
      float lampFar = length(away);
      vec3 toLamp = away / lampFar;
      float cone = smoothstep(0.80, 0.96, dot(-toLamp, uLampDir)) + smoothstep(0.2, 0.9, dot(-toLamp, uLampDir)) * 0.07;
      vec3 lamp = uLampColor * cone / (1.0 + lampFar * lampFar * 0.02);
      float lampShine = pow(max(dot(normal, normalize(toEye + toLamp)), 0.0), glossOf) * shineOf;
      vec3 shaded = colour * (ambient + uSunColor * diffuse + lamp * max(dot(normal, toLamp), 0.0))
                  + uSunColor * shine + lamp * lampShine
                  + (uSkyColor + uSunColor * 0.15 * lit) * edge * (0.12 + 0.3 * shineOf);
      // Under a tent's fly (#314): the day through the cloth and the lantern, not the sun.
      float under = sheltered(point);
      if (under > 0.0) {
        vec3 inside = colour * (indoors(point, normal) + lamp * max(dot(normal, toLamp), 0.0))
                    + lamp * lampShine + uShelterLight * edge * (0.1 + 0.3 * shineOf);
        shaded = mix(shaded, inside, under);
      }
      return shaded;
    }
  `;

  private static readonly VERTEX = /* glsl */ `
    in vec3 aColor;
    out vec3 vPoint; out vec3 vNormal; out vec3 vColor; out vec3 vOwn; out vec3 vOwnNormal;
    void main() {
      vec4 point = vec4(position, 1.0);
      vOwn = position; vOwnNormal = normal;
      vec3 facing = normal;
      #ifdef USE_INSTANCING
        point = instanceMatrix * point;
        facing = mat3(instanceMatrix) * facing;
      #endif
      point = modelMatrix * point;
      vPoint = point.xyz; vNormal = normalize(mat3(modelMatrix) * facing); vColor = aColor;
      gl_Position = projectionMatrix * viewMatrix * point;
    }
  `;

  private static readonly FRAGMENT = /* glsl */ `
    precision highp float;
    uniform float uShine; uniform float uGloss; uniform float uCreased; uniform sampler2D uFolds;
    in vec3 vPoint; in vec3 vNormal; in vec3 vColor; in vec3 vOwn; in vec3 vOwnNormal;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    ${KitMaterial.LIT}
    void main() {
      vec3 normal = normalize(vNormal);
      vec3 colour = vColor;
      if (uCreased > 0.0) {
        // Cloth's folds and its weave, laid on the thing in its own space, so they move with it:
        // looked up on whichever side the face looks to.
        vec3 facing = abs(vOwnNormal);
        vec2 on = facing.y > max(facing.x, facing.z) ? vOwn.xz : (facing.x > facing.z ? vOwn.zy : vOwn.xy);
        vec4 folds = texture(uFolds, on * 2.3 + 0.21);
        vec4 weave = texture(uFolds, on * 13.0);
        vec3 aside = normalize(cross(normal, vec3(0.0, 1.0, 0.0)) + vec3(1e-4, 0.0, 0.0));
        vec3 upFace = cross(aside, normal);
        vec2 tilt = (folds.rg - 0.5) * 0.55 + (weave.rg - 0.5) * 0.12;
        normal = normalize(normal + (aside * tilt.x + upFace * tilt.y) * uCreased);
        colour *= 1.0 - uCreased * (0.12 * (1.0 - folds.b) + 0.03 * (1.0 - weave.b));
      }
      fragment = vec4(toScreen(throughAir(kitLit(colour, normal, vPoint, uShine, uGloss), vPoint)), 1.0);
    }
  `;

  /** `shine` is how bright the sun's glint is on it, and `gloss` how tight: cloth 0.08 and 12,
   * metal 0.9 and 60. `folds` is a baked pattern of slopes cloth is creased by, the snow's own
   * does; without it the thing is smooth, as metal is. */
  constructor(light: SceneLight, shine: number, gloss: number, folds: Texture | null = null) {
    super({
      glslVersion: GLSL3,
      uniforms: {
        ...light.uniforms,
        uShine: { value: shine },
        uGloss: { value: gloss },
        uCreased: { value: folds === null ? 0 : 1 },
        uFolds: { value: folds },
      },
      vertexShader: KitMaterial.VERTEX,
      fragmentShader: KitMaterial.FRAGMENT,
    });
  }
}
