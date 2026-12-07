import { GLSL3, ShaderMaterial } from "three";
import type { Texture } from "three";

import type { ClothMaps } from "./cloth-maps";
import { SceneLight } from "./scene-light";

/**
 * How a climber's figure is drawn: one mesh bent by its skeleton (three.js's own skinning), each
 * point with the colour and the stuff its sculpt gave it (`Sculpt.KINDS`). The light knows what
 * it falls on: a down suit's nylon has a sheen at its edges, a softshell and webbing show their
 * weave, a helmet's plastic and steel shine, a lens mirrors the sky, skin lets a little light
 * through. The shade of the figure's own hollows, worked out when it was sculpted, darkens the
 * sky's light. Creases and wear come from a baked pattern (`TextureBaker.FABRIC`), the cloth's
 * threads and grain from scanned fabrics (`ClothMaps`): a suit's ripstop, a softshell's twill, a
 * pack's cordura, a palm's leather. Both are laid on the figure in its rest pose, so they move
 * with the cloth, and their relief leans the way the bones under it have turned the cloth.
 */
export class FigureMaterial extends ShaderMaterial {
  private static readonly VERTEX = /* glsl */ `
    #include <skinning_pars_vertex>
    in vec3 aColor; in vec3 aColor2; in float aKind; in float aKind2; in float aSide; in float aOcclusion;
    out vec3 vPoint; out vec3 vNormal; out vec3 vColor; out vec3 vOwn; out vec3 vOwnNormal;
    out float vOpen; out float vBend; out vec3 vColor2; out float vSide; flat out int vKind; flat out int vKind2;
    // The rest pose's three directions, as the bones have turned them here.
    out vec3 vAcross; out vec3 vUp; out vec3 vDepth;
    void main() {
      vec3 objectNormal = normal;
      vec3 transformed = position;
      #include <skinbase_vertex>
      #include <skinnormal_vertex>
      #include <skinning_vertex>
      vec4 point = modelMatrix * vec4(transformed, 1.0);
      vPoint = point.xyz;
      vNormal = normalize(mat3(modelMatrix) * objectNormal);
      vColor = aColor; vOwn = position; vOwnNormal = normal; vOpen = aOcclusion;
      vKind = int(aKind + 0.5); vKind2 = int(aKind2 + 0.5); vColor2 = aColor2; vSide = aSide;
      #ifdef USE_SKINNING
        mat3 turned = mat3(modelMatrix) * mat3(skinMatrix);
      #else
        mat3 turned = mat3(modelMatrix);
      #endif
      vAcross = turned[0]; vUp = turned[1]; vDepth = turned[2];
      // How much a point is shared between bones: cloth creases where a body bends.
      #ifdef USE_SKINNING
        vBend = 1.0 - max(max(skinWeight.x, skinWeight.y), max(skinWeight.z, skinWeight.w));
      #else
        vBend = 0.0;
      #endif
      gl_Position = projectionMatrix * viewMatrix * point;
    }
  `;

  private static readonly FRAGMENT = /* glsl */ `
    precision highp float;
    uniform sampler2D uFabric; uniform sampler2DArray uCloth; uniform vec4 uClothGain; uniform vec4 uClothScale;
    in vec3 vPoint; in vec3 vNormal; in vec3 vColor; in vec3 vOwn; in vec3 vOwnNormal;
    in float vOpen; in float vBend; in vec3 vColor2; in float vSide; flat in int vKind; flat in int vKind2;
    in vec3 vAcross; in vec3 vUp; in vec3 vDepth;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    /** Where a point is on a side of the rest pose (0 facing across, 1 up, 2 forward or back). */
    vec2 onSide(int side, vec3 at) { return side == 0 ? at.zy : (side == 1 ? at.xz : at.xy); }
    void main() {
      vec3 normal = normalize(vNormal);
      // Which of the two looks met here this point is: a straight edge through the triangle.
      float second = smoothstep(-0.0012, 0.0012, vSide);
      vec3 colour = mix(vColor, vColor2, second);
      int kind = second < 0.5 ? vKind : vKind2;
      // What the light makes of each stuff: the glint's tightness and strength, the sheen at the
      // edges, how creased, how much it mirrors, and light wrapping round its edge; and which of
      // the scanned cloths it is (ClothMaps), how much finer than scanned, and how strong its
      // relief (weave) and its own light and dark (grain).
      float gloss = 12.0; float shine = 0.05; float sheen = 0.0; float weave = 0.0;
      float creased = 0.0; float mirror = 0.0; float metal = 0.0; float wrap = 0.12;
      int layer = 0; float finer = 1.0; float grain = 0.0;
      if (kind == 0) { gloss = 22.0; shine = 0.14; sheen = 0.5; creased = 0.14; weave = 0.45; grain = 0.6; }
      else if (kind == 1) { gloss = 9.0; shine = 0.04; sheen = 0.18; creased = 0.25; layer = 1; finer = 1.5; weave = 1.0; grain = 0.2; }
      else if (kind == 2) { gloss = 10.0; shine = 0.05; creased = 0.1; layer = 1; finer = 0.6; weave = 1.2; grain = 0.3; }
      else if (kind == 3) { gloss = 90.0; shine = 0.6; mirror = 0.12; }
      else if (kind == 4) { gloss = 32.0; shine = 0.8; mirror = 0.45; metal = 1.0; }
      else if (kind == 5) { gloss = 180.0; shine = 1.6; mirror = 0.92; }
      else if (kind == 6) { gloss = 16.0; shine = 0.08; wrap = 0.5; creased = 0.08; }
      else if (kind == 7) { gloss = 8.0; shine = 0.03; creased = 0.25; }
      else if (kind == 8) { gloss = 8.0; shine = 0.03; creased = 0.3; layer = 1; finer = 0.4; weave = 1.0; grain = 0.3; }
      else if (kind == 9) { gloss = 11.0; shine = 0.06; sheen = 0.12; creased = 0.18; layer = 2; weave = 1.4; grain = 0.6; }
      else { gloss = 28.0; shine = 0.16; sheen = 0.1; creased = 0.3; layer = 3; finer = 2.0; weave = 1.0; grain = 0.7; }

      // The cloth's creases and threads, looked up in its rest pose on the two sides it faces most
      // there, blended where they meet so that no seam shows; each side's relief leans along its
      // two directions, as the bones have turned them. The sizes to read them at come from the
      // rest pose too, which runs on smoothly where the sides change.
      vec3 facing = abs(vOwnNormal);
      int first = facing.y > max(facing.x, facing.z) ? 1 : (facing.x > facing.z ? 0 : 2);
      int other = first == 1 ? (facing.x > facing.z ? 0 : 2)
                : (first == 0 ? (facing.y > facing.z ? 1 : 2) : (facing.x > facing.y ? 0 : 1));
      float most = pow(facing[first], 16.0);
      float next = pow(facing[other], 16.0);
      float share = next / (most + next);
      // Steel, plastic, a lens or skin have no threads to read.
      bool woven = weave > 0.0 || grain > 0.0;
      vec3 ownX = dFdx(vOwn); vec3 ownY = dFdy(vOwn);
      creased *= 0.6 + 4.0 * vBend;
      float repeat = uClothScale[layer] * finer;
      vec3 lean = vec3(0.0); vec4 cloth = vec4(0.0); float shade = 0.0;
      for (int pass = 0; pass < 2; pass++) {
        int side = pass == 0 ? first : other;
        float weight = pass == 0 ? 1.0 - share : share;
        // Most points face one side clearly: one look-up does.
        if (weight < 0.004) {
          continue;
        }
        vec2 on = onSide(side, vOwn);
        vec2 dx = onSide(side, ownX); vec2 dy = onSide(side, ownY);
        vec3 alongU = side == 0 ? vDepth : vAcross;
        vec3 alongV = side == 1 ? vDepth : vUp;
        vec3 towardsU = normalize(alongU - normal * dot(normal, alongU) + vec3(1e-5, 0.0, 0.0));
        vec3 towardsV = normalize(alongV - normal * dot(normal, alongV) + vec3(0.0, 1e-5, 0.0));
        vec4 folds = textureGrad(uFabric, on * 1.3 + 0.13, dx * 1.3, dy * 1.3);
        vec4 threads = woven
          ? textureGrad(uCloth, vec3(on * repeat + 0.37, float(layer)), dx * repeat, dy * repeat)
          : vec4(0.5, 0.5, 0.5, 1.0);
        vec2 tilt = (folds.rg - 0.5) * creased + (threads.rg * 2.0 - 1.0) / uClothGain[layer] * weave;
        lean += (towardsU * tilt.x + towardsV * tilt.y) * weight;
        cloth += folds * weight;
        shade += threads.b * weight;
      }
      normal = normalize(normal + lean);
      colour *= mix(1.0, shade * 2.0, grain);

      // Wear: grime and scuffs low on the legs, blotchy; snow caked on the boots and crampons.
      float low = 1.0 - smoothstep(0.12, 0.75, vOwn.y);
      float grime = low * smoothstep(0.35, 0.8, cloth.a) * (1.0 - mirror);
      colour = mix(colour, colour * vec3(0.6, 0.57, 0.53) + vec3(0.012, 0.01, 0.008), grime * 0.6);
      float caked = (1.0 - smoothstep(0.0, 0.05, vOwn.y)) * smoothstep(0.3, 0.8, normal.y) * smoothstep(0.5, 0.7, cloth.a);
      colour = mix(colour, vec3(0.78, 0.82, 0.88), caked * 0.7);

      vec3 toEye = normalize(cameraPosition - vPoint);
      float lit = sunlit(vPoint, normal);
      float towards = dot(normal, uSunDir);
      float diffuse = max((towards + wrap) / (1.0 + wrap), 0.0) * lit * (0.75 + 0.25 * vOpen);
      vec3 ambient = mix(uBounceColor, uSkyColor, normal.y * 0.5 + 0.5) * (0.25 + 0.75 * vOpen);
      float spec = pow(max(dot(normal, normalize(toEye + uSunDir)), 0.0), gloss) * shine * lit;
      float grazing = 1.0 - max(dot(normal, toEye), 0.0);
      float fresnel = grazing * grazing * grazing * grazing * grazing;
      vec3 edgeLight = (uSkyColor * 0.7 + uSunColor * lit * max(towards + 0.35, 0.0) * 0.6)
                     * grazing * grazing * grazing * sheen * vOpen;
      vec3 bounced = reflect(-toEye, normal);
      vec3 seen = skyIn(bounced, lit)
                + uSunColor * pow(max(dot(bounced, uSunDir), 0.0), gloss) * lit * 2.0;
      float mirrored = mirror * (metal > 0.5 ? 1.0 : 0.05 + 0.95 * fresnel) * (0.4 + 0.6 * vOpen);
      vec3 toLamp;
      vec3 lamp = lamplight(vPoint, normal, toLamp);
      vec3 base = colour * (1.0 - 0.75 * metal);
      // Metal mirrors in its own colour, and white where it's seen edge-on.
      vec3 tint = mix(vec3(1.0), mix(colour * 1.6, vec3(1.0), fresnel), metal);
      vec3 shaded = base * (ambient + uSunColor * diffuse + lamp)
                  + uSunColor * spec * tint
                  + seen * mirrored * tint
                  + edgeLight * (colour + 0.15);
      if (kind == 6) {
        // Light through the edge of an ear or a cheek, warm.
        shaded += colour * vec3(0.9, 0.35, 0.22) * uSunColor * max(0.25 - towards, 0.0) * 0.12 * lit;
      }
      fragment = vec4(toScreen(throughAir(shaded, vPoint)), 1.0);
    }
  `;

  /** `fabric` is the baked pattern of the cloth's creases and wear; `cloth`, the scanned
   * fabrics' threads and grain (`ClothMaps`). */
  constructor(light: SceneLight, fabric: Texture | null, cloth: ClothMaps) {
    super({
      glslVersion: GLSL3,
      uniforms: {
        ...light.uniforms,
        uFabric: { value: fabric },
        uCloth: { value: cloth.texture },
        uClothGain: { value: cloth.gains },
        uClothScale: { value: cloth.repeats },
      },
      vertexShader: FigureMaterial.VERTEX,
      fragmentShader: FigureMaterial.FRAGMENT,
    });
  }
}
