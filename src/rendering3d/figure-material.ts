import { GLSL3, ShaderMaterial } from "three";
import type { Texture } from "three";

import { SceneLight } from "./scene-light";

/**
 * How a climber's figure is drawn: one mesh bent by its skeleton (three.js's own skinning), each
 * point with the colour and the stuff its sculpt gave it (`Sculpt.KINDS`). The light knows what
 * it falls on: a down suit's nylon has a sheen at its edges, a softshell and webbing show their
 * weave, a helmet's plastic and steel shine, a lens mirrors the sky, skin lets a little light
 * through. The shade of the figure's own hollows, worked out when it was sculpted, darkens the
 * sky's light; creases, weave and wear come from a baked pattern (`TextureBaker.FABRIC`) laid on
 * the figure in its rest pose, so they move with the cloth.
 */
export class FigureMaterial extends ShaderMaterial {
  private static readonly VERTEX = /* glsl */ `
    #include <skinning_pars_vertex>
    in vec3 aColor; in vec3 aColor2; in float aKind; in float aKind2; in float aSide; in float aOcclusion;
    out vec3 vPoint; out vec3 vNormal; out vec3 vColor; out vec3 vOwn; out vec3 vOwnNormal;
    out float vOpen; out float vBend; out vec3 vColor2; out float vSide; flat out int vKind; flat out int vKind2;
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
    uniform sampler2D uFabric; uniform sampler2D uWeave;
    in vec3 vPoint; in vec3 vNormal; in vec3 vColor; in vec3 vOwn; in vec3 vOwnNormal;
    in float vOpen; in float vBend; in vec3 vColor2; in float vSide; flat in int vKind; flat in int vKind2;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    void main() {
      vec3 normal = normalize(vNormal);
      // Which of the two looks met here this point is: a straight edge through the triangle.
      float second = smoothstep(-0.0012, 0.0012, vSide);
      vec3 colour = mix(vColor, vColor2, second);
      int kind = second < 0.5 ? vKind : vKind2;
      // What the light makes of each stuff: the glint's tightness and strength, the sheen at the
      // edges, the weave, how creased, how much it mirrors, and light wrapping round its edge.
      float gloss = 12.0; float shine = 0.05; float sheen = 0.0; float weave = 0.0;
      float creased = 0.0; float mirror = 0.0; float metal = 0.0; float wrap = 0.12;
      if (kind == 0) { gloss = 22.0; shine = 0.14; sheen = 0.5; weave = 0.8; creased = 0.14; }
      else if (kind == 1) { gloss = 9.0; shine = 0.04; sheen = 0.18; weave = 0.9; creased = 0.25; }
      else if (kind == 2) { gloss = 10.0; shine = 0.05; weave = 1.3; creased = 0.1; }
      else if (kind == 3) { gloss = 90.0; shine = 0.6; mirror = 0.12; }
      else if (kind == 4) { gloss = 55.0; shine = 1.1; mirror = 0.6; metal = 1.0; }
      else if (kind == 5) { gloss = 180.0; shine = 1.6; mirror = 0.92; }
      else if (kind == 6) { gloss = 16.0; shine = 0.08; wrap = 0.5; creased = 0.08; }
      else if (kind == 7) { gloss = 8.0; shine = 0.03; creased = 0.25; }
      else { gloss = 8.0; shine = 0.03; weave = 0.9; creased = 0.3; }

      // The cloth's creases and weave, looked up in its rest pose on the side it faces there.
      vec3 facing = abs(vOwnNormal);
      vec2 on = facing.y > max(facing.x, facing.z) ? vOwn.xz : (facing.x > facing.z ? vOwn.zy : vOwn.xy);
      vec4 cloth = texture(uFabric, on * 1.3 + 0.13);
      creased *= 0.6 + 4.0 * vBend;
      // The threads, close: a down suit's ripstop, a softshell's twill, a strap's coarser ribs.
      float scale = kind == 0 ? 10.4 : (kind == 2 ? 2.6 : (kind == 8 ? 2.0 : 5.2));
      vec4 threads = texture(uWeave, on * scale + 0.37);
      vec2 woven = kind == 0 ? threads.rg - 0.5 : threads.ba - 0.5;
      vec3 aside = normalize(cross(normal, vec3(0.0, 1.0, 0.0)) + vec3(1e-4, 0.0, 0.0));
      vec3 upFace = cross(aside, normal);
      vec2 tilt = (cloth.rg - 0.5) * creased + woven * weave;
      normal = normalize(normal + aside * tilt.x + upFace * tilt.y);
      colour *= 1.0 - 0.18 * weave * length(woven);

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
      vec3 seen = mix(uBounceColor * 1.3, uSkyColor * 1.7, smoothstep(-0.25, 0.35, bounced.y))
                + uSunColor * pow(max(dot(bounced, uSunDir), 0.0), gloss) * lit * 2.0;
      float mirrored = mirror * (metal > 0.5 ? 1.0 : 0.05 + 0.95 * fresnel) * (0.4 + 0.6 * vOpen);
      vec3 toLamp;
      vec3 lamp = lamplight(vPoint, normal, toLamp);
      vec3 base = colour * (1.0 - 0.75 * metal);
      vec3 tint = mix(vec3(1.0), colour * 1.6, metal);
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

  /** `fabric` is the baked pattern of the cloth's creases and wear, `weave` its threads'. */
  constructor(light: SceneLight, fabric: Texture | null, weave: Texture | null) {
    super({
      glslVersion: GLSL3,
      uniforms: { ...light.uniforms, uFabric: { value: fabric }, uWeave: { value: weave } },
      vertexShader: FigureMaterial.VERTEX,
      fragmentShader: FigureMaterial.FRAGMENT,
    });
  }
}
