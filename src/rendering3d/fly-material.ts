import { Color, DoubleSide, GLSL3, ShaderMaterial, Vector3, Vector4 } from "three";
import type { Texture } from "three";

import { SceneLight } from "./scene-light";
import type { PoleShade } from "./tent-cloth";

/** How a tent's cloth is drawn (#314): how much of the light on it passes through; whether it's
 * a tent's inner tent, under its fly, which the sun doesn't reach, and the poles' shadows on it;
 * and whether each of many tents drawn at once says for itself whether it's lit inside. */
export interface Cloth {
  readonly through: number;
  readonly underFly?: boolean;
  readonly poles?: PoleShade;
  readonly tub?: Tub;
  readonly glowEach?: boolean;
}

/** An inner tent's bathtub floor, the grey that comes up its walls from the ground: its colour,
 * and how high it comes, in metres. */
export interface Tub {
  readonly colour: number;
  readonly height: number;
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
  /** How far the full gust moves the cloth well between the poles, in and out, in metres. */
  private static readonly SHIVER = 0.03;

  private static readonly VERTEX = /* glsl */ `
    in vec3 aColor;
    #ifdef GLOW_EACH
      in float aGlow;
    #endif
    #ifdef POLES
      in vec2 aOn;
      out vec2 vOn;
    #endif
    // How free each point is between the poles, and the gust on it, in the picture's seconds.
    in float aSlack;
    uniform float uGlow; uniform float uGust; uniform float uSeconds;
    out vec3 vPoint; out vec3 vNormal; out vec3 vColor; out vec3 vOwn; out float vGlow;
    void main() {
      #ifdef POLES
        vOn = aOn;
      #endif
      vec4 point = vec4(position, 1.0);
      // The cloth between the poles shivers on the gust, the most well between them.
      float shiver = sin(uSeconds * 7.0 + position.x * 4.0 + position.z * 2.3) * 0.65
                   + sin(uSeconds * 12.5 + position.z * 7.0 + position.y * 5.0) * 0.35;
      point.xyz += normal * uGust * ${FlyMaterial.SHIVER.toFixed(3)} * aSlack * shiver;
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
    uniform vec3 uFlyTint; uniform vec3 uAbove;
    in vec3 vPoint; in vec3 vNormal; in vec3 vColor; in vec3 vOwn; in float vGlow;
    #ifdef POLES
      uniform sampler2D uPoles; uniform vec3 uPolesOn;
      in vec2 vOn;
    #endif
    #ifdef TUB
      uniform vec4 uTub;
    #endif
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    void main() {
      vec3 outward = normalize(vNormal);
      vec3 normal = gl_FrontFacing ? outward : -outward;
      // Ripstop's weave and the creases of cloth pulled over poles, in the tent's own space.
      #ifdef POLES
        // Over the cloth itself, along it and across, in about metres: even on its end walls,
        // which stand square to the tent's length.
        vec2 onCloth = vec2(vOn.x, vOn.y * 1.7);
        vec4 folds = texture(uFolds, onCloth * 1.9 + 0.13);
        vec4 weave = texture(uFolds, onCloth * 17.0);
      #else
        vec4 folds = texture(uFolds, vOwn.xz * 1.9 + vOwn.y * 0.7 + 0.13);
        vec4 weave = texture(uFolds, vOwn.xz * 17.0 + vOwn.y * 11.0);
      #endif
      vec3 aside = normalize(cross(normal, vec3(0.0, 1.0, 0.0)) + vec3(1e-4, 0.0, 0.0));
      vec3 upFace = cross(aside, normal);
      vec2 tilt = (folds.rg - 0.5) * 0.3 + (weave.rg - 0.5) * 0.08;
      #ifdef UNDER_FLY
        // An inner tent hangs smooth from its clips: its creases are a fly's, softly.
        tilt *= 0.3;
      #endif
      normal = normalize(normal + aside * tilt.x + upFace * tilt.y);
      vec3 colour = vColor * (1.0 - 0.07 * (1.0 - folds.b) - 0.03 * (1.0 - weave.b));
      #ifdef TUB
        // The bathtub floor's grey up its walls, its edge clean however near the eye.
        colour = mix(uTub.rgb, colour, smoothstep(uTub.w - 0.006, uTub.w + 0.006, vOwn.y));
      #endif
      #ifdef POLES
        // The poles over it, their shadows through the fly sharp however near the eye.
        float pole = texture(uPoles, vec2(vOn.y * 0.5 + 0.5, (vOn.x - uPolesOn.x) / uPolesOn.y)).r;
        colour *= 1.0 - uPolesOn.z * pole;
      #endif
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
        // Inside: what comes through the cloth from outside, and the lantern's light on it; under
        // a fly, through the fly's gold first. Whether the sun is on the tent is asked over its
        // crest, so what's in it or in its vestibule casts no shadow of the sun on its inside.
        float outside = sunlit(uAbove, vec3(0.0, 1.0, 0.0));
        float sun = max(dot(outward, uSunDir), 0.0) * outside;
        vec3 through = uSunColor * sun * 0.9 + uSkyColor * (0.5 + 0.3 * outward.y) + uBounceColor * 0.35;
        shaded = colour * (through * uFlyTint * uThrough + lanternOn(vPoint, normal) + lamp);
      }
      fragment = vec4(toScreen(throughAir(shaded, vPoint)), 1.0);
    }
  `;

  /** The lantern's light through a fly at night: warm, as a camp's tents glow. */
  private static readonly GLOW = new Color(1, 0.76, 0.42);

  constructor(
    light: SceneLight,
    folds: Texture,
    { through, underFly = false, poles, tub, glowEach = false }: Cloth,
  ) {
    super({
      glslVersion: GLSL3,
      side: DoubleSide,
      defines: {
        ...(underFly ? { UNDER_FLY: 1 } : {}),
        ...(poles === undefined ? {} : { POLES: 1 }),
        ...(tub === undefined ? {} : { TUB: 1 }),
        ...(glowEach ? { GLOW_EACH: 1 } : {}),
      },
      uniforms: {
        ...light.uniforms,
        uThrough: { value: through },
        uFlyTint: { value: underFly ? SceneLight.THROUGH_FLY.clone() : new Color(1, 1, 1) },
        uPoles: { value: poles?.texture ?? null },
        uTub: { value: FlyMaterial.tub(tub) },
        uPolesOn: {
          value: new Vector3(poles?.from ?? 0, poles?.length ?? 1, poles?.dark ?? 0),
        },
        uGlow: { value: 0 },
        uGust: { value: 0 },
        uLampOwn: { value: new Vector3() },
        // Far off the shadows' maps, where the sun is always on it, until a tent says.
        uAbove: { value: new Vector3(0, 1e5, 0) },
        uGlowColor: { value: FlyMaterial.GLOW.clone().multiplyScalar(2.6) },
        uFolds: { value: folds },
      },
      vertexShader: FlyMaterial.VERTEX,
      fragmentShader: FlyMaterial.FRAGMENT,
    });
  }

  /** A bathtub floor's colour, in the working space, and its height, for the shader. */
  private static tub(tub: Tub | undefined): Vector4 {
    const colour = new Color(tub?.colour ?? 0);
    return new Vector4(colour.r, colour.g, colour.b, tub?.height ?? 0);
  }

  /** The gust on the cloth now, 0 still to 1 the full gust. */
  shiver(gust: number): void {
    (this.uniforms.uGust as { value: number }).value = gust;
  }

  /** Where over the tent this cloth is its inside asks whether the sun is on it, in the world:
   * over its crest, clear of it. */
  above(point: Vector3): void {
    (this.uniforms.uAbove as { value: Vector3 }).value.copy(point);
  }

  /** Whether the tent this cloth is is lit inside, 0 to 1, and where its lantern hangs in its
   * own frame. */
  lantern(lit: number, at: Vector3): void {
    const { uniforms } = this;
    (uniforms.uGlow as { value: number }).value = lit;
    (uniforms.uLampOwn as { value: Vector3 }).value.copy(at);
  }
}
