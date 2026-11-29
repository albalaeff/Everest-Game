import { Color, GLSL3, ShaderMaterial, Vector3 } from "three";

import type { Outfit } from "./climber-body";
import { ClimberRig } from "./climber-rig";
import type { GarmentModels } from "./garment-models";
import { SceneLight } from "./scene-light";

/**
 * How a climber's real garments are drawn (`GarmentModels`), bent with the figure's bones: the
 * jacket in the outfit's colour, its nylon with a sheen at its edges and its quilting's stitches
 * from its normal map, its lining darker, its cuffs and hem a dark rib knit; the trousers in their
 * own worn and patched colours, turned to the outfit's, their creases from their normal map. The
 * normal maps are laid along the garments' texture places, read off the screen, so no tangents
 * are needed. The scene's light does the rest, as for the sculpted figure (`FigureMaterial`).
 */
export class GarmentMaterial extends ShaderMaterial {
  /** The trousers' colour map's mean, in linear light (`.agent-runs/garments/bake.mjs`): the
   * outfit's colour for the legs over it is the tint they're drawn with. */
  private static readonly TROUSERS_MEAN = new Vector3(0.0149, 0.01377, 0.0202);
  /** The pack's shoulder straps' and chest strap's webbing, as the sculpt's (`ClimberBody`). */
  private static readonly STRAP = 0x16171c;

  private static readonly VERTEX = /* glsl */ `
    #include <skinning_pars_vertex>
    in float aRole; in float aOpen;
    out vec3 vPoint; out vec3 vNormal; out vec2 vUv; out vec3 vOwn; out float vOpen; flat out int vRole;
    void main() {
      vec3 objectNormal = normal;
      vec3 transformed = position;
      #ifdef USE_SKINNING
        #include <skinbase_vertex>
        #include <skinnormal_vertex>
        #include <skinning_vertex>
      #endif
      vec4 point = modelMatrix * vec4(transformed, 1.0);
      vPoint = point.xyz;
      vNormal = normalize(mat3(modelMatrix) * objectNormal);
      vUv = uv;
      vOwn = position;
      vRole = int(aRole + 0.5);
      vOpen = aOpen;
      gl_Position = projectionMatrix * viewMatrix * point;
    }
  `;

  private static readonly FRAGMENT = /* glsl */ `
    precision highp float;
    uniform sampler2D uJacketRelief; uniform sampler2D uTrouserColour; uniform sampler2D uTrouserRelief;
    uniform vec3 uShell; uniform vec3 uLining; uniform vec3 uRib; uniform vec3 uZip; uniform vec3 uTrouserTint;
    uniform vec3 uStrap; uniform vec3 uBelt; uniform vec3 uChest; uniform vec3 uPelvis;
    in vec3 vPoint; in vec3 vNormal; in vec2 vUv; in vec3 vOwn; in float vOpen; flat in int vRole;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    /** A normal map's normal, laid along the texture places as they run over the screen. */
    vec3 relief(vec3 normal, vec3 mapped) {
      vec3 dp1 = dFdx(vPoint); vec3 dp2 = dFdy(vPoint);
      vec2 duv1 = dFdx(vUv); vec2 duv2 = dFdy(vUv);
      vec3 dp2perp = cross(dp2, normal); vec3 dp1perp = cross(normal, dp1);
      vec3 t = dp2perp * duv1.x + dp1perp * duv2.x;
      vec3 b = dp2perp * duv1.y + dp1perp * duv2.y;
      float scale = inversesqrt(max(max(dot(t, t), dot(b, b)), 1e-12));
      return normalize(mat3(t * scale, b * scale, normal) * mapped);
    }
    /** How far inside the pack's straps a point of the rest pose is, in metres (less than nought:
     * outside), and which: 0 the shoulder straps and the chest strap, 1 the hip belt. The slabs
     * are those ClimberBody lays its sculpted straps in; the jacket is pressed into a channel under
     * them (.agent-runs/garments/fit.mjs). */
    float strapped(vec3 p, out int which) {
      float shoulders = -max(abs(abs(p.x) - 0.098) - 0.027, abs(p.y - (uChest.y + 0.06)) - 0.18);
      float sternum = p.z < uChest.z - 0.08
        ? -max(abs(p.y - (uChest.y + 0.085)) - 0.009, abs(p.x) - 0.1) : -1.0;
      // Round the hips only: in the rest pose the sleeves hang well clear of them.
      float belt = -max(abs(p.y - (uPelvis.y + 0.082)) - 0.022, abs(p.x) - 0.26);
      which = belt > max(shoulders, sternum) ? 1 : 0;
      return max(max(shoulders, sternum), belt);
    }
    void main() {
      vec3 surface = normalize(vNormal);
      if (!gl_FrontFacing) surface = -surface;
      vec3 colour; vec3 mapped;
      // What the light makes of each cloth: the glint's tightness and strength, the sheen at the
      // edges, and light wrapping round it.
      float gloss; float shine; float sheen; float wrap = 0.15;
      if (vRole == 4) {
        colour = texture(uTrouserColour, vUv).rgb * uTrouserTint;
        mapped = texture(uTrouserRelief, vUv).xyz * 2.0 - 1.0;
        gloss = 9.0; shine = 0.05; sheen = 0.14;
      } else {
        mapped = texture(uJacketRelief, vUv).xyz * 2.0 - 1.0;
        if (vRole == 0 || vRole == 5) { colour = uShell; gloss = 24.0; shine = 0.16; sheen = 0.55; }
        else if (vRole == 1) { colour = uLining; gloss = 16.0; shine = 0.08; sheen = 0.2; }
        else if (vRole == 2) { colour = uRib; gloss = 7.0; shine = 0.03; sheen = 0.1; wrap = 0.3; }
        else { colour = uZip; gloss = 10.0; shine = 0.06; sheen = 0.1; }
      }
      vec3 normal = relief(surface, mapped);
      // The pack's straps over the jacket: dark webbing, flat, their edges a little darker.
      if (vRole == 0 || vRole == 3) {
        int which;
        float inside = strapped(vOwn, which);
        float edge = max(fwidth(inside), 1e-5);
        float covered = smoothstep(-edge, edge, inside);
        if (covered > 0.0) {
          vec3 webbing = (which == 1 ? uBelt : uStrap) * (0.75 + 0.25 * smoothstep(0.0, 0.004, inside));
          colour = mix(colour, webbing, covered);
          normal = normalize(mix(normal, surface, covered));
          gloss = mix(gloss, 8.0, covered); shine = mix(shine, 0.04, covered); sheen = mix(sheen, 0.08, covered);
        }
      }
      // Grime low on the legs, from the snow and the moraine.
      float low = 1.0 - smoothstep(0.12, 0.6, vOwn.y);
      colour = mix(colour, colour * vec3(0.72, 0.69, 0.66), low * 0.5);

      vec3 toEye = normalize(cameraPosition - vPoint);
      float lit = sunlit(vPoint, surface);
      float towards = dot(normal, uSunDir);
      float diffuse = max((towards + wrap) / (1.0 + wrap), 0.0) * lit * (0.75 + 0.25 * vOpen);
      // The cloth's folds, the pack and its straps hide some of the sky (baked, aOpen); the
      // stitches' grooves in the normal map a little more.
      float open = vOpen * (0.7 + 0.3 * smoothstep(-0.4, 0.8, dot(surface, normal)));
      vec3 ambient = mix(uBounceColor, uSkyColor, normal.y * 0.5 + 0.5) * (0.25 + 0.75 * open);
      float spec = pow(max(dot(normal, normalize(toEye + uSunDir)), 0.0), gloss) * shine * lit;
      float grazing = 1.0 - max(dot(normal, toEye), 0.0);
      vec3 edgeLight = (uSkyColor * 0.7 + uSunColor * lit * max(towards + 0.35, 0.0) * 0.6)
                     * grazing * grazing * grazing * sheen * vOpen;
      vec3 toLamp;
      vec3 lamp = lamplight(vPoint, normal, toLamp);
      vec3 shaded = colour * (ambient + uSunColor * diffuse + lamp)
                  + uSunColor * spec
                  + edgeLight * (colour + 0.15);
      fragment = vec4(toScreen(throughAir(shaded, vPoint)), 1.0);
    }
  `;

  /** `garments` gives the maps; `outfit` the colours: the jacket's the suit's, its knit the dark
   * panels', the trousers turned to the legs'. */
  constructor(light: SceneLight, garments: GarmentModels, outfit: Outfit) {
    const shell = new Color(outfit.suit);
    const legs = new Color(outfit.legs);
    const { TROUSERS_MEAN } = GarmentMaterial;
    const rest = ClimberRig.rest();
    super({
      glslVersion: GLSL3,
      uniforms: {
        ...light.uniforms,
        uJacketRelief: { value: garments.jacketRelief },
        uTrouserColour: { value: garments.trouserColour },
        uTrouserRelief: { value: garments.trouserRelief },
        uShell: { value: shell },
        uLining: { value: shell.clone().multiplyScalar(0.55) },
        uRib: { value: new Color(outfit.panels).lerp(new Color(0x3a3b40), 0.35) },
        uZip: { value: new Color(outfit.panels) },
        uStrap: { value: new Color(GarmentMaterial.STRAP) },
        uBelt: { value: new Color(outfit.packTrim) },
        uChest: { value: rest.places[ClimberRig.BONES.chest]?.clone() ?? new Vector3() },
        uPelvis: { value: rest.places[ClimberRig.BONES.pelvis]?.clone() ?? new Vector3() },
        uTrouserTint: {
          value: new Vector3(
            legs.r / TROUSERS_MEAN.x,
            legs.g / TROUSERS_MEAN.y,
            legs.b / TROUSERS_MEAN.z,
          ),
        },
      },
      vertexShader: GarmentMaterial.VERTEX,
      fragmentShader: GarmentMaterial.FRAGMENT,
    });
  }
}
