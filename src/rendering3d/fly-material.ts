import { Color, DoubleSide, GLSL3, ShaderMaterial, Vector3 } from "three";
import type { Texture } from "three";

import { SceneLight } from "./scene-light";

/** How a tent's cloth is drawn (#314): how much of the light on it passes through; whether it's
 * a tent's inner tent, under its fly, which the sun doesn't reach; and whether each of many tents
 * drawn at once says for itself whether it's lit inside. */
export interface Cloth {
  readonly through: number;
  readonly underFly?: boolean;
  readonly glowEach?: boolean;
}

/**
 * A tent's cloth, the fly and the inner tent (#314): seen from outside it's lit as the climbers'
 * cloth is, by the sun, the sky and the snow's light, with a soft sheen and the weave and the
 * creases of ripstop; seen from inside it's lit by what comes through it, the sun's light on its
 * far side and the sky's, in its own colour, which makes the gold of a tent's day inside, and by
 * the tent's lantern. At night a tent lit inside glows through its fly, brightest round where the
 * lantern hangs. Each point has its own colour, given with the mesh, the gold of the room and
 * the grey of the vestibules. The scene's light, and its air.
 */
export class FlyMaterial extends ShaderMaterial {
  private static readonly VERTEX = /* glsl */ `
    in vec3 aColor;
    #ifdef GLOW_EACH
      in float aGlow;
    #endif
    uniform float uGlow;
    out vec3 vPoint; out vec3 vNormal; out vec3 vColor; out vec3 vOwn; out float vGlow;
    void main() {
      vec4 point = vec4(position, 1.0);
      vOwn = position;
      vec3 facing = normal;
      #ifdef USE_INSTANCING
        point = instanceMatrix * point;
        facing = mat3(instanceMatrix) * facing;
      #endif
      point = modelMatrix * point;
      vPoint = point.xyz;
      vNormal = normalize(mat3(modelMatrix) * facing);
      vColor = aColor;
      #ifdef GLOW_EACH
        vGlow = aGlow;
      #else
        vGlow = uGlow;
      #endif
      gl_Position = projectionMatrix * viewMatrix * point;
    }
  `;

  private static readonly FRAGMENT = /* glsl */ `
    precision highp float;
    uniform float uThrough; uniform vec3 uLampOwn; uniform vec3 uGlowColor; uniform sampler2D uFolds;
    in vec3 vPoint; in vec3 vNormal; in vec3 vColor; in vec3 vOwn; in float vGlow;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    void main() {
      vec3 outward = normalize(vNormal);
      vec3 normal = gl_FrontFacing ? outward : -outward;
      // Ripstop's weave and the creases of cloth pulled over poles, in the tent's own space.
      vec4 folds = texture(uFolds, vOwn.xz * 1.9 + vOwn.y * 0.7 + 0.13);
      vec4 weave = texture(uFolds, vOwn.xz * 17.0 + vOwn.y * 11.0);
      vec3 aside = normalize(cross(normal, vec3(0.0, 1.0, 0.0)) + vec3(1e-4, 0.0, 0.0));
      vec3 upFace = cross(aside, normal);
      vec2 tilt = (folds.rg - 0.5) * 0.3 + (weave.rg - 0.5) * 0.08;
      normal = normalize(normal + aside * tilt.x + upFace * tilt.y);
      vec3 colour = vColor * (1.0 - 0.07 * (1.0 - folds.b) - 0.03 * (1.0 - weave.b));
      vec3 toEye = normalize(cameraPosition - vPoint);
      float lit = sunlit(vPoint, outward);
      // A lantern inside shows through the cloth, brightest where it hangs.
      vec3 fromLamp = vOwn - uLampOwn;
      float nearLamp = 1.0 / (1.0 + dot(fromLamp, fromLamp) * 1.4);
      vec3 glow = uGlowColor * uLanterns * vGlow * nearLamp;
      vec3 toLamp;
      vec3 lamp = lamplight(vPoint, normal, toLamp);
      vec3 shaded;
      if (gl_FrontFacing) {
        #ifdef UNDER_FLY
          shaded = colour * (indoors(vPoint, normal) + lamp);
        #else
          float towards = dot(normal, uSunDir);
          float diffuse = max(towards * 0.88 + 0.12, 0.0) * lit;
          vec3 ambient = mix(uBounceColor * 0.85, uSkyColor, normal.y * 0.5 + 0.5);
          float shine = pow(max(dot(normal, normalize(toEye + uSunDir)), 0.0), 22.0) * 0.14 * lit;
          float edge = pow(1.0 - max(dot(normal, toEye), 0.0), 3.0);
          // The sun on its far side shows through it, as the light does through a fly.
          float behind = max(-dot(outward, uSunDir), 0.0) * 0.2 * uThrough;
          shaded = colour * (ambient + uSunColor * (diffuse + behind) + lamp)
                 + uSunColor * shine + (uSkyColor + uSunColor * 0.1 * lit) * edge * 0.1
                 + colour * glow * uThrough;
        #endif
      } else {
        // Inside: what comes through the cloth from outside, and the lantern's light on it.
        float sun = max(dot(outward, uSunDir), 0.0) * lit;
        vec3 through = uSunColor * sun * 0.9 + uSkyColor * (0.5 + 0.3 * outward.y) + uBounceColor * 0.35;
        shaded = colour * (through * uThrough + lanternOn(vPoint, normal) + lamp);
      }
      fragment = vec4(toScreen(throughAir(shaded, vPoint)), 1.0);
    }
  `;

  /** The lantern's light through a fly at night: warm, as a camp's tents glow. */
  private static readonly GLOW = new Color(1, 0.76, 0.42);

  constructor(
    light: SceneLight,
    folds: Texture,
    { through, underFly = false, glowEach = false }: Cloth,
  ) {
    super({
      glslVersion: GLSL3,
      side: DoubleSide,
      defines: {
        ...(underFly ? { UNDER_FLY: 1 } : {}),
        ...(glowEach ? { GLOW_EACH: 1 } : {}),
      },
      uniforms: {
        ...light.uniforms,
        uThrough: { value: through },
        uGlow: { value: 0 },
        uLampOwn: { value: new Vector3() },
        uGlowColor: { value: FlyMaterial.GLOW.clone().multiplyScalar(2.6) },
        uFolds: { value: folds },
      },
      vertexShader: FlyMaterial.VERTEX,
      fragmentShader: FlyMaterial.FRAGMENT,
    });
  }

  /** Whether the tent this cloth is is lit inside, 0 to 1, and where its lantern hangs in its
   * own frame. */
  lantern(lit: number, at: Vector3): void {
    const { uniforms } = this;
    (uniforms.uGlow as { value: number }).value = lit;
    (uniforms.uLampOwn as { value: Vector3 }).value.copy(at);
  }
}
