import { Color, Matrix4, Vector3, Vector4 } from "three";
import type { Texture } from "three";

import type { Atmosphere } from "../rendering/atmosphere";

/** A uniform as three.js keeps one. */
interface Uniform<T> {
  value: T;
}

/** What every surface of the picture is lit by, as its shaders read it. */
export interface LightUniforms {
  readonly [name: string]: Uniform<unknown>;
  readonly uSunDir: Uniform<Vector3>;
  readonly uSunColor: Uniform<Color>;
  readonly uSkyColor: Uniform<Color>;
  readonly uBounceColor: Uniform<Color>;
  readonly uFogColor: Uniform<Color>;
  readonly uFogGlow: Uniform<Color>;
  readonly uFogDensity: Uniform<number>;
  readonly uLampPos: Uniform<Vector3>;
  readonly uLampDir: Uniform<Vector3>;
  readonly uLampColor: Uniform<Color>;
  readonly uExposure: Uniform<number>;
  readonly uShadowMap: Uniform<Texture | null>;
  readonly uShadowMatrix: Uniform<Matrix4>;
  readonly uNearShadowMap: Uniform<Texture | null>;
  readonly uNearShadowMatrix: Uniform<Matrix4>;
  readonly uSeconds: Uniform<number>;
  /** The tent the eye is in or at the door of (#314): the world into its own frame, its fly's
   * half-width, length and height, and whether there's one (1) or none (0); the daylight that
   * comes through its fly onto what's inside; its lantern, where it hangs and how bright; and
   * how bright the camps' lanterns are tonight, through their flies. */
  readonly uShelter: Uniform<Matrix4>;
  readonly uShelterSize: Uniform<Vector4>;
  readonly uShelterLight: Uniform<Color>;
  readonly uLanternAt: Uniform<Vector3>;
  readonly uLanternColor: Uniform<Color>;
  readonly uLanterns: Uniform<number>;
}

/**
 * The light of the 3D picture: the sun where the mountain's clock has it, its colour by how high
 * it stands, the sky's light and the snow's own thrown back up, the haze, and the climber's
 * headlamp. One set of numbers every surface's shader reads, so the ground, the ice, the ladders
 * and the people stand in the same light. The hour and the weather come from the 2D picture's
 * `Atmosphere`, so both pictures tell the same time.
 */
export class SceneLight {
  /** How high the sun stands over Everest at noon in May, in radians. */
  private static readonly NOON = (78 * Math.PI) / 180;
  /** The moon: a fixed light high behind the climber's right shoulder, for the night's shadows. */
  private static readonly MOON = new Vector3(0.45, 0.62, 0.64).normalize();

  /** An exposed colour as the screen shows it. Snow in the sun is the brightest thing there
   * is, and a curve that flattens the bright end makes one white of every slope: this one keeps
   * a slope turned from the sun a clear step darker than one turned to it, and burns out only
   * at the glints, a quarter brighter than the snow. */
  static readonly FILM = /* glsl */ `
    vec3 filmed(vec3 x) {
      vec3 mapped = x * (1.0 + x / 2.56) / (1.0 + x);
      return pow(clamp(mapped, 0.0, 1.0), vec3(1.0 / 2.2));
    }
  `;

  /** The GLSL every lit surface shares: the uniforms, the shadows, the light and the air. */
  static readonly GLSL = /* glsl */ `
    ${SceneLight.FILM}
    uniform vec3 uSunDir; uniform vec3 uSunColor; uniform vec3 uSkyColor; uniform vec3 uBounceColor;
    uniform vec3 uFogColor; uniform vec3 uFogGlow; uniform float uFogDensity;
    uniform vec3 uLampPos; uniform vec3 uLampDir; uniform vec3 uLampColor;
    uniform float uExposure; uniform float uSeconds;
    uniform highp sampler2DShadow uShadowMap; uniform mat4 uShadowMatrix;
    uniform highp sampler2DShadow uNearShadowMap; uniform mat4 uNearShadowMatrix;

    /** The share of the sun a point gets: 1 in the open, 0 in shadow. */
    float sunlit(vec3 point, vec3 normal) {
      vec3 lifted = point + normal * 0.06;
      vec4 far = uShadowMatrix * vec4(lifted, 1.0);
      vec3 at = far.xyz / far.w;
      float lit = 1.0;
      if (at.x > 0.0 && at.x < 1.0 && at.y > 0.0 && at.y < 1.0 && at.z < 1.0) {
        vec2 texel = 1.0 / vec2(textureSize(uShadowMap, 0));
        at.z -= 0.0003;
        lit = (texture(uShadowMap, at + vec3(-0.6, -0.6, 0.0) * texel.xyx)
             + texture(uShadowMap, at + vec3(0.6, -0.6, 0.0) * texel.xyx)
             + texture(uShadowMap, at + vec3(-0.6, 0.6, 0.0) * texel.xyx)
             + texture(uShadowMap, at + vec3(0.6, 0.6, 0.0) * texel.xyx)) * 0.25;
      }
      vec4 near = uNearShadowMatrix * vec4(lifted, 1.0);
      vec3 by = near.xyz / near.w;
      if (by.x > 0.0 && by.x < 1.0 && by.y > 0.0 && by.y < 1.0 && by.z < 1.0) {
        by.z -= 0.0015;
        lit = min(lit, texture(uNearShadowMap, by));
      }
      return lit;
    }

    /** The headlamp's light on a point: its cone, fading with distance. */
    vec3 lamplight(vec3 point, vec3 normal, out vec3 toLamp) {
      vec3 away = uLampPos - point;
      float distance = length(away);
      toLamp = away / distance;
      float cone = smoothstep(0.80, 0.96, dot(-toLamp, uLampDir));
      float spill = smoothstep(0.2, 0.9, dot(-toLamp, uLampDir)) * 0.06;
      float reach = 1.0 / (1.0 + distance * distance * 0.02);
      return uLampColor * (cone + spill) * reach * max(dot(normal, toLamp), 0.0);
    }

    /** What a glossy surface mirrors the way \`bounced\` goes from it, a length of 1: the snow's
     * light thrown back below, the sky above, brighter round the sun, as much of that glow as
     * \`lit\` lets through and some of it in shade, the sky round the sun being wide. No sun's
     * glint: each surface's own is as tight as it is glossy. */
    vec3 skyIn(vec3 bounced, float lit) {
      float above = smoothstep(-0.25, 0.35, bounced.y);
      float glow = pow(max(dot(bounced, uSunDir), 0.0), 3.0) * above;
      return mix(uBounceColor * 1.3, uSkyColor * 1.7, above)
        + uSunColor * glow * (0.07 + 0.13 * lit);
    }

    /** The air between the eye and a point: haze by distance, lit towards the sun. */
    vec3 throughAir(vec3 colour, vec3 point) {
      vec3 ray = point - cameraPosition;
      float distance = length(ray);
      float haze = 1.0 - exp(-distance * uFogDensity);
      float towardSun = pow(max(dot(ray / distance, uSunDir), 0.0), 12.0);
      return mix(colour, uFogColor + uFogGlow * towardSun, haze);
    }

    uniform mat4 uShelter; uniform vec4 uShelterSize; uniform vec3 uShelterLight;
    uniform vec3 uLanternAt; uniform vec3 uLanternColor; uniform float uLanterns;

    /** How far a point is under the fly of the tent the eye is at (#314): 1 inside, out of the
     * sun and the sky, 0 outside; near enough its dome, from stake to stake. */
    float sheltered(vec3 point) {
      if (uShelterSize.w < 0.5) {
        return 0.0;
      }
      vec3 own = (uShelter * vec4(point, 1.0)).xyz;
      float span = uShelterSize.y;
      float along = -own.z / span;
      if (along < 0.0 || along > 1.0) {
        return 0.0;
      }
      float u = along * 2.0 - 1.0;
      float reach = uShelterSize.x * clamp((1.0 - abs(u)) * 2.6, 0.0, 1.0);
      float across = abs(own.x) / max(reach, 0.001);
      float crest = uShelterSize.z * pow(max(1.0 - u * u, 0.0), 0.35);
      float roof = crest * pow(max(1.0 - pow(min(across, 1.0), 2.2), 0.0), 0.55);
      return (1.0 - smoothstep(0.9, 1.0, across)) * (1.0 - smoothstep(roof - 0.04, roof + 0.01, own.y));
    }

    /** The tent's lantern's light on a point near it. */
    vec3 lanternOn(vec3 point, vec3 normal) {
      vec3 away = uLanternAt - point;
      float far = length(away);
      float facing = max(dot(normal, away / max(far, 0.001)), 0.0) * 0.85 + 0.15;
      return uLanternColor * facing / (0.25 + far * far * 2.5);
    }

    /** The light on a point inside the tent: the day through its fly, from all round above, and
     * its lantern's. */
    vec3 indoors(vec3 point, vec3 normal) {
      return uShelterLight * (0.62 + 0.38 * normal.y) + lanternOn(point, normal);
    }

    /** A lit colour as the screen shows it: the camera's exposure, a film's shoulder, sRGB. */
    vec3 toScreen(vec3 colour) {
      return filmed(colour * uExposure);
    }
  `;

  readonly uniforms: LightUniforms = {
    uSunDir: { value: new Vector3(0, 1, 0) },
    uSunColor: { value: new Color(1, 1, 1) },
    uSkyColor: { value: new Color(0.3, 0.4, 0.6) },
    uBounceColor: { value: new Color(0.2, 0.2, 0.25) },
    uFogColor: { value: new Color(0.5, 0.6, 0.8) },
    uFogGlow: { value: new Color(0, 0, 0) },
    uFogDensity: { value: 0.0015 },
    uLampPos: { value: new Vector3() },
    uLampDir: { value: new Vector3(0, 0, -1) },
    uLampColor: { value: new Color(0, 0, 0) },
    uExposure: { value: 1 },
    uShadowMap: { value: null },
    uShadowMatrix: { value: new Matrix4() },
    uNearShadowMap: { value: null },
    uNearShadowMatrix: { value: new Matrix4() },
    uSeconds: { value: 0 },
    uShelter: { value: new Matrix4() },
    uShelterSize: { value: new Vector4(0, 1, 1, 0) },
    uShelterLight: { value: new Color(0, 0, 0) },
    uLanternAt: { value: new Vector3() },
    uLanternColor: { value: new Color(0, 0, 0) },
    uLanterns: { value: 0 },
  };

  /** The sky's colours, for the dome: overhead, at the horizon, and round the sun. */
  readonly zenith = new Color();
  readonly horizon = new Color();
  readonly sunGlow = new Color();
  /** How bright the stars are and the sun's disc, 0 to 1. */
  stars = 0;
  disc = 0;
  /** How much of the sky the weather's cloud closes, 0 to 1. */
  overcast = 0;
  /** Where the sun itself is, whichever light casts the shadows. */
  readonly sunAt = new Vector3(0, 1, 0);
  /** How much of the day's light there is, 0 at night to 1. */
  private day = 1;
  /** What a gold fly lets through of the light on it, each colour (#314). */
  static readonly THROUGH_FLY = new Color(1, 0.76, 0.36);

  /** The light at an hour: `timeOfDay` in seconds since midnight, through the 2D picture's
   * atmosphere for how much daylight there is and what the weather does to it. */
  set(timeOfDay: number, atmosphere: Atmosphere, lampLit: boolean, seconds: number): void {
    const { light, look } = atmosphere;
    const { uniforms } = this;
    const hours = (((timeOfDay / 3600) % 24) + 24) % 24;
    const height = light.sun * SceneLight.NOON;
    const turn = ((hours - 6) / 12) * Math.PI;
    this.sunAt
      .set(Math.sin(turn) * Math.cos(height), Math.sin(height), -Math.cos(turn) * Math.cos(height))
      .normalize();
    const up = Math.max(Math.sin(height), 0);
    const day = SceneLight.smooth(-0.02, 0.2, light.sun);
    const night = 1 - SceneLight.smooth(-0.14, -0.01, light.sun);
    const overcast = Math.min(look.overcast + 0.6 * look.fog + 0.5 * look.veil, 1);
    const open = 1 - 0.88 * overcast;
    this.overcast = overcast;
    // Low, the sun's light has crossed more air: warmer and weaker.
    const low = 1 - SceneLight.smooth(0.02, 0.45, up);
    const sunStrength = 2.3 * day * open * (1 - 0.55 * low);
    if (night > 0.02 && day < 0.02) {
      uniforms.uSunDir.value.copy(SceneLight.MOON);
      uniforms.uSunColor.value.setRGB(0.32, 0.42, 0.62).multiplyScalar(0.11 * night * open);
    } else {
      uniforms.uSunDir.value.copy(this.sunAt);
      uniforms.uSunColor.value
        .setRGB(1, 0.96 - 0.38 * low, 0.9 - 0.62 * low)
        .multiplyScalar(sunStrength);
    }
    const grey = 0.55 * overcast;
    this.zenith
      .setRGB(0.05 + 0.12 * grey, 0.13 + 0.14 * grey, 0.42 - 0.08 * grey)
      .multiplyScalar(0.02 + 0.98 * light.daylight);
    this.horizon
      .setRGB(0.36 + 0.2 * grey, 0.55 + 0.08 * grey, 0.86 - 0.14 * grey)
      .multiplyScalar(0.012 + 0.99 * light.daylight);
    this.sunGlow.setRGB(1, 0.5, 0.22).multiplyScalar(light.glow * open * 0.9);
    this.horizon.r += 0.35 * light.glow * open;
    this.horizon.g += 0.12 * light.glow * open;
    this.stars = light.stars * (1 - overcast);
    this.disc = day * open;
    const sky = 0.02 + 0.98 * light.daylight;
    uniforms.uSkyColor.value
      .setRGB(0.3 + 0.3 * grey, 0.44 + 0.2 * grey, 0.74 - 0.05 * grey)
      .multiplyScalar(0.72 * sky + 0.012 * night);
    // What the snow all round throws back up: about half of the sun's light on it and a
    // little of the sky's, so a face in shade on a glacier is far from dark.
    uniforms.uBounceColor.value
      .setRGB(0.46, 0.52, 0.62)
      .multiplyScalar(0.3 * sky + 0.5 * sunStrength * up + 0.004 * night);
    const haze = 0.00007 + 0.004 * look.haze + 0.03 * look.fog + 0.012 * look.mist;
    uniforms.uFogDensity.value = haze;
    uniforms.uFogColor.value
      .setRGB(0.42 + 0.25 * grey, 0.56 + 0.14 * grey, 0.8 - 0.06 * grey)
      .multiplyScalar(0.01 + 0.9 * light.daylight);
    uniforms.uFogGlow.value.setRGB(1, 0.62, 0.34).multiplyScalar(0.5 * light.glow * open);
    const lamp = lampLit ? light.lamps : 0;
    uniforms.uLampColor.value.setRGB(1, 0.93, 0.8).multiplyScalar(1.1 * lamp);
    uniforms.uExposure.value = 0.59 + 1.6 * night + 0.6 * (1 - day) * (1 - night);
    uniforms.uSeconds.value = seconds;
    uniforms.uLanterns.value = light.lamps;
    this.day = day;
  }

  /** The tent the eye is in or at the door of, or none (#314): the world into its own frame, its
   * fly's size, how far in the eye is, 0 at the door to 1 inside, its lantern, and how far shut
   * the eyes are, asleep. What comes through its fly onto what's inside is the sun's light and
   * the sky's, passed through the gold cloth; the eyes open to the dimmer light inside, as eyes
   * do, and shut, see nothing. Call after `set`. */
  shelter(
    tent: {
      readonly frame: Matrix4;
      readonly half: number;
      readonly span: number;
      readonly tall: number;
    } | null,
    inside: number,
    lantern: { readonly at: Vector3; readonly lit: boolean },
    shut: number,
  ): void {
    const { uniforms } = this;
    if (tent === null) {
      uniforms.uShelterSize.value.w = 0;
      return;
    }
    uniforms.uShelter.value.copy(tent.frame);
    uniforms.uShelterSize.value.set(tent.half, tent.span, tent.tall, 1);
    const sun = uniforms.uSunColor.value;
    const sky = uniforms.uSkyColor.value;
    const up = Math.max(uniforms.uSunDir.value.y, 0);
    const { r, g, b } = SceneLight.THROUGH_FLY;
    uniforms.uShelterLight.value.setRGB(
      r * (sun.r * (0.2 + 0.25 * up) + sky.r * 0.5),
      g * (sun.g * (0.2 + 0.25 * up) + sky.g * 0.5),
      b * (sun.b * (0.2 + 0.25 * up) + sky.b * 0.5),
    );
    uniforms.uLanternAt.value.copy(lantern.at);
    uniforms.uLanternColor.value.setRGB(1, 0.84, 0.6).multiplyScalar(lantern.lit ? 0.55 : 0);
    const adapted = 1 + 1.9 * inside * this.day;
    uniforms.uExposure.value *= adapted * (1 - Math.min(Math.max(shut, 0), 1));
  }

  /** Whether the light that casts the shadows has moved since `before`, enough to draw them
   * again: half a degree. */
  movedFrom(before: Vector3): boolean {
    return this.uniforms.uSunDir.value.dot(before) < 0.99996;
  }

  private static smooth(from: number, to: number, value: number): number {
    const share = Math.min(Math.max((value - from) / (to - from), 0), 1);
    return share * share * (3 - 2 * share);
  }
}
