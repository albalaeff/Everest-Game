import {
  CustomBlending,
  DstColorFactor,
  GLSL3,
  ShaderMaterial,
  SrcColorFactor,
  Vector2,
} from "three";
import type { Texture } from "three";

import { SceneLight } from "./scene-light";

/**
 * How a boot's print in the snow is drawn (#352): not a picture of a print laid over the snow,
 * but the light the snow there already has, made darker or brighter as a hollow of the print's
 * shape and depth would make it. Each point of the print takes its floor's and its walls' slopes
 * from the baked print (`TextureBaker.PRINT`), scaled by how deep this print is, and works out how
 * much of the sun, the sky and the headlamp a point so tilted, and so far down, gets against a
 * point of the flat snow beside it; the snow under it is multiplied by that. So a print's wall
 * turned to the sun is lit and the one turned from it in shade, its floor sees less of the sky,
 * the crampon's points are little dark holes, and in the shade or at night, a print is the same
 * snow as round it, darker. Nothing of the snow's own colour or pattern is drawn twice, so no
 * print has an edge. A print fades out far off, where it's smaller than its texture, and as it
 * gets among the oldest, before its place goes to a new one.
 */
export class FootprintMaterial extends ShaderMaterial {
  /** How much a print's texture's slopes are scaled when baked: back to metres a metre; and how
   * big the texture is, in metres (`TextureBaker.PRINT`). */
  static readonly SLOPES = 0.006;
  static readonly SIZE = { across: 0.24, along: 0.4 };

  private static readonly VERTEX = /* glsl */ `
    in vec2 aPrint;
    uniform float uNewest; uniform float uCount; uniform vec2 uFar;
    out vec2 vUv; out vec3 vPoint; out float vDepth; out float vMirror; out float vShown;
    out vec3 vRight; out vec3 vUp; out vec3 vBack;
    void main() {
      // A left boot's print is the right boot's, mirrored.
      vMirror = aPrint.y;
      vUv = vec2(0.5 + (uv.x - 0.5) * vMirror, uv.y);
      vDepth = aPrint.x;
      mat4 placed = modelMatrix * instanceMatrix;
      vec4 point = placed * vec4(position, 1.0);
      vPoint = point.xyz;
      vRight = normalize(mat3(placed) * vec3(1.0, 0.0, 0.0));
      vUp = normalize(mat3(placed) * vec3(0.0, 1.0, 0.0));
      vBack = normalize(mat3(placed) * vec3(0.0, 0.0, 1.0));
      // How many prints have been pressed since this one, of all those kept.
      float older = mod(uNewest - float(gl_InstanceID) + uCount, uCount) / uCount;
      float far = distance(point.xyz, cameraPosition);
      vShown = (1.0 - smoothstep(0.8, 1.0, older)) * (1.0 - smoothstep(uFar.x, uFar.y, far));
      gl_Position = projectionMatrix * viewMatrix * point;
    }
  `;

  private static readonly FRAGMENT = /* glsl */ `
    precision highp float;
    uniform sampler2D uPrint;
    in vec2 vUv; in vec3 vPoint; in float vDepth; in float vMirror; in float vShown;
    in vec3 vRight; in vec3 vUp; in vec3 vBack;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    float brightness(vec3 colour) {
      return dot(colour, vec3(0.2126, 0.7152, 0.0722));
    }
    void main() {
      vec4 print = texture(uPrint, vUv);
      vec2 slope = (print.rg - 0.5) / ${FootprintMaterial.SLOPES} * vDepth;
      slope.x *= vMirror;
      // The print's surface: across its width to the boot's right, and along it to the toe.
      vec3 normal = normalize(vUp - vRight * slope.x + vBack * slope.y);

      // The sun, from down in the print: its wall on the sun's side shades the floor under it, as
      // far across as the sun is low (a look-up halfway up the way to the sun).
      float down = print.b * vDepth;
      vec3 sunAt = vec3(dot(uSunDir, vRight) * vMirror, dot(uSunDir, vUp), -dot(uSunDir, vBack));
      vec2 across = sunAt.xz / max(sunAt.y, 0.25) * down * 0.5;
      float wall = texture(uPrint, vUv + across / vec2(${FootprintMaterial.SIZE.across}, ${FootprintMaterial.SIZE.along})).b * vDepth;
      float walled = smoothstep(0.0, 0.008, down * 0.5 - wall);

      float lit = sunlit(vPoint, vUp);
      float sun = brightness(uSunColor) * lit;
      vec3 away = uLampPos - vPoint;
      float lampFar = length(away);
      vec3 toLamp = away / lampFar;
      float cone = smoothstep(0.80, 0.96, dot(-toLamp, uLampDir))
                 + smoothstep(0.2, 0.9, dot(-toLamp, uLampDir)) * 0.07;
      float lamp = brightness(uLampColor) * cone / (1.0 + lampFar * lampFar * 0.02);
      float sky = brightness(uSkyColor) + 0.5 * brightness(uBounceColor);
      // Down in a deep print a point sees less of the sky; a shallow one hides hardly any.
      float hollow = print.b * smoothstep(0.0, 0.15, vDepth);
      float here = sky * (1.0 - 0.4 * hollow)
                 + sun * max(dot(normal, uSunDir), 0.0) * (1.0 - walled)
                 + lamp * max(dot(normal, toLamp), 0.0);
      float flat_ = sky + sun * max(dot(vUp, uSunDir), 0.0) + lamp * max(dot(vUp, toLamp), 0.0);
      float shade = here / max(flat_, 1e-4);
      // Snow throws most of the light back: what its walls throw into the print lifts its shade.
      shade = mix(shade, 1.0, 0.25);
      // The snow pressed into its floor is a little greyer, and the crampon's points went in
      // deeper than the boot, into its hard floor.
      shade *= (1.0 - 0.1 * smoothstep(0.2, 0.9, print.b)) * (1.0 - print.a * 0.6);
      shade = mix(1.0, clamp(shade, 0.0, 2.0), vShown);
      // What the sun doesn't reach is lit by the sky: the deeper the shade, the bluer.
      vec3 tint = mix(vec3(1.0), vec3(0.84, 0.93, 1.1), clamp(1.0 - shade, 0.0, 1.0) * 0.9);
      // Drawn over the snow, which is multiplied by twice this: half is the snow as it was. The
      // screen's colour is the light's to the power of 1 / 2.2, so the shade is too.
      fragment = vec4(0.5 * pow(shade * tint, vec3(1.0 / 2.2)), 1.0);
    }
  `;

  constructor(light: SceneLight, print: Texture) {
    super({
      glslVersion: GLSL3,
      uniforms: {
        ...light.uniforms,
        uPrint: { value: print },
        uNewest: { value: 0 },
        uCount: { value: 1 },
        uFar: { value: new Vector2(18, 32) },
      },
      vertexShader: FootprintMaterial.VERTEX,
      fragmentShader: FootprintMaterial.FRAGMENT,
      transparent: true,
      depthWrite: false,
      blending: CustomBlending,
      blendSrc: DstColorFactor,
      blendDst: SrcColorFactor,
      polygonOffset: true,
      polygonOffsetFactor: -2,
      polygonOffsetUnits: -4,
    });
  }

  /** Which of the `count` prints kept was pressed last: the next to fade is the one after it. */
  newest(index: number, count: number): void {
    const { uNewest, uCount } = this.uniforms;
    if (uNewest !== undefined && uCount !== undefined) {
      uNewest.value = index;
      uCount.value = count;
    }
  }
}
