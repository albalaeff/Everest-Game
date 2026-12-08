import { GLSL3, ShaderMaterial } from "three";
import type { Texture } from "three";

import { SceneLight } from "./scene-light";
import { TextureBaker } from "./texture-baker";

/** The textures the ground is drawn with, each baked once (`TextureBaker`). */
export interface GroundTextures {
  readonly snow: Texture;
  /** The snow's surface near the eye, the sun's cups and the wind's ripples
   * (`TextureBaker.CRUST`). */
  readonly crust: Texture;
  readonly ice: Texture;
  /** Bare ice seen from above (`TextureBaker.GLAZE`). */
  readonly glaze: Texture;
  readonly stone: Texture;
  readonly tracks: Texture;
}

/**
 * How the glacier is drawn: snow where the ground lies back and bare ice where it stands up, the
 * ice bluer the deeper into a crevasse it goes, rubble on the moraine. Every pattern is a
 * texture look-up, the snow's drifts and its crust of sun cups and wind ripples and the ice's
 * layers and veins among them, save the snow's glitter, a hash of each 5 mm of it near the eye;
 * and the light is the scene's (`SceneLight`): the sun or the moon with its shadows, the sky, the
 * snow's own light thrown back, the headlamp, the haze. Written to cost a laptop's built-in
 * graphics a few milliseconds a frame at full screen (#311): a dozen look-ups and no loops.
 *
 * Each pattern is read off the one of the world's three planes the surface faces most, and
 * blended with the next where the surface turns between them (#352): read off a plane it doesn't
 * face, a pattern is drawn out into streaks, and switched from one plane to another at once, it
 * meets itself in a seam. The snow lies on what faces up, so its patterns are read from above;
 * the ice's walls are read off the two upright planes, its layers level across them; and bare
 * ice that faces up has its own pattern from above (`TextureBaker.GLAZE`), not the walls' layers
 * laid flat.
 */
export class GroundMaterial extends ShaderMaterial {
  private static readonly VERTEX = /* glsl */ `
    in float aDepth; in float aKind; in float aStone; in float aOpen; in float aSide;
    out vec3 vPoint; out vec3 vNormal; out float vDepth; out float vKind; out float vOpen;
    out float vSide; out float vStone;
    void main() {
      vec4 point = vec4(position, 1.0);
      vNormal = normal;
      #ifdef USE_INSTANCING
        point = instanceMatrix * point;
        vNormal = normalize(transpose(inverse(mat3(instanceMatrix))) * normal);
      #endif
      vPoint = point.xyz; vDepth = aDepth; vKind = aKind; vOpen = aOpen; vSide = aSide;
      vStone = aStone;
      gl_Position = projectionMatrix * viewMatrix * point;
    }
  `;

  private static readonly FRAGMENT = /* glsl */ `
    precision highp float;
    uniform sampler2D uSnow; uniform sampler2D uCrust; uniform sampler2D uIce;
    uniform sampler2D uGlaze; uniform sampler2D uStone; uniform sampler2D uTracks;
    in vec3 vPoint; in vec3 vNormal; in float vDepth; in float vKind; in float vOpen;
    in float vSide; in float vStone;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    /** A number for each crystal of the snow, the same every frame (Wellons' lowbias32). */
    uint crystalHash(uvec2 cell) {
      uint h = cell.x * 0x9e3779b9u ^ (cell.y + 0x632be5abu) * 0x85ebca6bu;
      h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
      return h;
    }
    void main() {
      vec3 normal = normalize(vNormal);
      vec3 toEye = cameraPosition - vPoint;
      float distance = length(toEye);
      toEye /= distance;
      float near = exp(-distance / 30.0);
      // How much of a pattern is read off each of the world's planes: the one facing x, the one
      // facing up and the one facing z, blended over the turn from one to the next.
      vec3 facing = normal * normal;
      facing *= facing;
      facing /= facing.x + facing.y + facing.z;
      float upright = facing.x + facing.z;

      // The snow's patterns, from above: its drifts; the wide patches of old and new snow; and its
      // crust near, the sun's cups and the wind's ripples, shifted a little from drift to drift
      // so that no two stretches of it 4 m apart are the same.
      vec4 drift = texture(uSnow, vPoint.xz * 0.029 + 0.37);
      float aged = texture(uSnow, vPoint.xz * 0.0043 + 0.61).b;
      vec4 crust = texture(uCrust, vPoint.xz * 0.25 + vec2(drift.b, -drift.b) * 0.37);

      // Snow lies where the ground lies back, in drifts on a slope, and thins out down a
      // crevasse's wall; it clings in patches to a slope too steep to hold it whole.
      float lying = normal.y + (drift.b - 0.5) * 0.5 + (crust.b - 0.5) * 0.12;
      float snow = smoothstep(0.42, 0.7, lying) * (1.0 - smoothstep(0.3, 1.8, vDepth));
      snow = max(snow, smoothstep(0.62, 0.8, drift.b + normal.y * 0.3) * smoothstep(0.25, 0.5, normal.y) * (1.0 - smoothstep(0.0, 1.0, vDepth)) * 0.8);
      float bare = clamp(vKind, 0.0, 1.0);
      snow *= 1.0 - 0.85 * bare * smoothstep(0.35, 0.6, crust.b + drift.b * 0.4);
      // Rubble lies on ice that lies back: down a face too steep to hold it, the ice is bare.
      float bedrock = clamp(vStone - 1.0, 0.0, 1.0);
      float stone = clamp(vStone, 0.0, 1.0) * (1.0 - bedrock) * smoothstep(0.5, 0.74, normal.y);
      float trodden = clamp(-vKind, 0.0, 1.0);
      // The ice's walls, off the two upright planes: the scallops, runnels and cracks near, the
      // year's layers level across a face, each plane's slopes along its own two ways. Read at
      // every point, as the snow's are: read in a branch, a pattern needs its size for the pixel
      // given it (textureGrad), and that costs a frame more than the reads it saves (#352).
      const vec2 LAYERS = vec2(0.041, 0.047);
      vec4 chipsX = texture(uIce, vPoint.zy * 0.31);
      vec4 chipsZ = texture(uIce, vPoint.xy * 0.31);
      vec4 layersX = texture(uIce, vPoint.zy * LAYERS + 0.5);
      vec4 layersZ = texture(uIce, vPoint.xy * LAYERS + 0.5);
      float relief = 0.35 + 0.9 * near;
      vec2 tiltX = (chipsX.rg - 0.5) * relief + (layersX.rg - 0.5) * 0.8;
      vec2 tiltZ = (chipsZ.rg - 0.5) * relief + (layersZ.rg - 0.5) * 0.8;
      vec3 iceTilt = facing.x * vec3(0.0, tiltX.y, tiltX.x) + facing.z * vec3(tiltZ.x, tiltZ.y, 0.0);
      float sideways = facing.x / max(upright, 1e-4);
      vec4 chips = mix(chipsZ, chipsX, sideways);
      vec4 layers = mix(layersZ, layersX, sideways);
      // Bare ice that faces up, from above: the sun's cups, the fractures and the dust's holes.
      vec4 glaze = texture(uGlaze, vPoint.xz * 0.25);
      iceTilt += facing.y * vec3(glaze.r - 0.5, 0.0, glaze.g - 0.5) * (0.5 + 1.2 * near);

      // The boots' tracks down the trail's middle: two sets of strides out of step with one
      // another, so no stretch of it repeats, the deeper print showing.
      vec3 prints = vec3(0.5, 0.5, 0.0);
      if (trodden > 0.01) {
        vec2 along = vec2(vSide * 1.25 + 0.5, -vPoint.z * 0.8);
        vec3 one = texture(uTracks, along).rgb;
        vec3 other = texture(uTracks, vec2(1.0 - along.x, along.y * 0.87 + 0.31)).rgb;
        prints = one.b > other.b ? one : other;
        // One lane of them, down the middle: the texture would lay another beside it.
        prints = mix(vec3(0.5, 0.5, 0.0), prints, 1.0 - smoothstep(0.28, 0.4, abs(vSide)));
      }
      // The crust's slopes as they are, in metres a metre, trampled flatter down the trail; far
      // off, where a pixel takes in many cups, the mean of theirs, which lies flat. Read from
      // above, they'd be drawn out down a face too steep to hold them: there the snow lies smooth.
      vec2 crustSlope = (crust.rg - 0.5) / ${TextureBaker.CRUST_SLOPES.toFixed(2)};
      float holds = smoothstep(0.55, 0.8, normal.y) * (1.0 - 0.9 * trodden);
      vec3 flatTilt = vec3(crustSlope.x, 0.0, crustSlope.y) * holds
                    + vec3(prints.r - 0.5, 0.0, -(prints.g - 0.5)) * 1.7 * exp(-distance / 60.0)
                    + vec3(drift.r - 0.5, 0.0, drift.g - 0.5) * 0.35;
      vec3 snowNormal = normalize(normal + flatTilt);
      vec3 iceNormal = normalize(normal + iceTilt);
      vec3 surface = normalize(mix(iceNormal, snowNormal, snow));

      float deep = smoothstep(0.5, 9.0, vDepth);
      // Old ice weathers white and grainy; where a block has broken off lately it is bare and
      // blue, a face at a time; its layers show as fainter and darker bands, and its cracks as
      // lines. Bare ice that faces up is clear and blue in patches, white and bubbly between,
      // crossed by white fractures and pitted with the dust's dark holes.
      float wallClear = smoothstep(0.42, 0.7, aged * 0.55 + layers.b * 0.55 + (1.0 - normal.y) * 0.12);
      float flatClear = smoothstep(0.2, 0.8, glaze.b) * (0.8 + 0.4 * drift.b);
      float clear = mix(wallClear, flatClear, facing.y);
      // Clear ice up to the surface is bluer on a flat than down a wall, where the light comes
      // back out of it sooner.
      vec3 blue = mix(vec3(0.46, 0.76, 0.86), vec3(0.36, 0.64, 0.8), facing.y);
      vec3 ice = mix(vec3(0.82, 0.91, 0.94), blue, clear * mix(0.75, 0.9, facing.y));
      float band = smoothstep(0.50, 0.56, layers.b) * (1.0 - smoothstep(0.60, 0.68, layers.b));
      ice *= 1.0 - 0.1 * band * upright;
      float crack = max(chips.a * near, layers.a) * upright;
      ice = mix(ice, vec3(0.12, 0.44, 0.6), crack * 0.6);
      ice = mix(ice, vec3(0.9, 0.94, 0.97), glaze.a * facing.y * (0.2 + 0.3 * near));
      float dust = (1.0 - smoothstep(0.05, 0.16, glaze.b)) * facing.y;
      ice = mix(ice, vec3(0.2, 0.17, 0.14), dust * 0.8);
      // Frost and wind-blown snow cling to a face in patches, more where it leans back, and
      // lie in a flat's hollows here and there.
      float onWall = smoothstep(0.5, 0.78, chips.b * 0.25 + layers.b * 0.45 + aged * 0.3 + normal.y * 0.25);
      float inHollows = smoothstep(0.62, 0.85, crust.b * 0.6 + drift.b * 0.4) * 0.6;
      float frost = mix(onWall, inHollows, facing.y) * (1.0 - smoothstep(0.5, 3.0, vDepth));
      ice = mix(ice, vec3(0.92, 0.95, 0.97), frost * 0.55 * (1.0 - crack));
      ice = mix(ice, vec3(0.03, 0.24, 0.42), deep);
      ice = mix(ice, vec3(0.003, 0.028, 0.075), smoothstep(6.0, 24.0, vDepth));
      // New snow is whiter than old, in drifts, and a glacier's snow greyer in wide patches.
      vec3 white = mix(vec3(0.80, 0.85, 0.91), vec3(0.94, 0.96, 0.975), 0.25 + 0.75 * drift.b) * (0.9 + 0.1 * aged)
                 * (1.0 - 0.26 * prints.b) * (1.0 - 0.12 * trodden * (0.4 + crust.b) * (1.0 - smoothstep(0.2, 0.5, abs(vSide))))
                 + vec3(-0.02, 0.0, 0.02) * prints.b;
      vec3 colour = mix(ice, white, snow);
      if (stone > 0.0) {
        vec4 rubble = texture(uStone, vPoint.xz * 0.55);
        vec4 scree = texture(uStone, vPoint.xz * 0.19 + 0.2);
        float shade = rubble.b * 0.6 + scree.b * 0.4;
        vec3 rock = mix(vec3(0.06, 0.058, 0.06), vec3(0.3, 0.27, 0.245), shade) * (0.72 + 0.5 * aged);
        rock = mix(rock, vec3(0.27, 0.19, 0.13), smoothstep(0.75, 0.95, scree.b) * 0.6);
        rock *= 1.0 - 0.75 * max(rubble.a * near, scree.a * 0.8);
        float patches = smoothstep(0.62, 0.74, drift.b * 0.45 + aged * 0.55 + (1.0 - stone) * 0.6);
        float kept = max(patches, 1.0 - stone);
        colour = mix(rock, colour, kept);
        vec3 rockNormal = normalize(normal + vec3(rubble.r - 0.5, 0.0, rubble.g - 0.5) * (0.4 + 2.2 * near)
                                           + vec3(scree.r - 0.5, 0.0, scree.g - 0.5) * 2.0);
        surface = normalize(mix(rockNormal, surface, kept));
        snow *= kept;
      }
      // The rock of the valley's walls, as the far walls' own mesh draws it (ValleyWalls), so the
      // two meet with no seam: dark, banded as the Himalaya's faces are, and under snow wherever
      // it lies back.
      if (bedrock > 0.0) {
        vec4 broad = texture(uStone, vPoint.xz * 0.0011);
        vec4 fine = texture(uStone, vec2(vPoint.x + vPoint.z, vPoint.y) * 0.006);
        vec4 grain = texture(uStone, mix(vPoint.xy, vPoint.zy, sideways) * 0.21);
        float strata = texture(uStone, vec2(vPoint.x * 0.0004, vPoint.y * 0.004 + broad.b * 0.3)).b;
        vec3 rock = mix(vec3(0.06, 0.056, 0.058), vec3(0.23, 0.19, 0.16), strata * 0.7 + fine.b * 0.3);
        rock = mix(rock, vec3(0.34, 0.28, 0.19), 0.6 * smoothstep(0.62, 0.72, strata) * (1.0 - smoothstep(0.78, 0.86, strata)));
        rock *= 1.0 - 0.5 * grain.a * near - 0.25 * (grain.b - 0.5);
        float lies = smoothstep(0.6, 0.7, normal.y + (broad.b - 0.5) * 0.36 + (fine.b - 0.5) * 0.2);
        vec3 face = normalize(normal + vec3(fine.r - 0.5, 0.0, fine.g - 0.5) * 0.35 + vec3(grain.r - 0.5, grain.g - 0.5, grain.r - 0.5) * 0.5 * near);
        colour = mix(colour, mix(rock, white, lies), bedrock);
        surface = normalize(mix(surface, mix(face, snowNormal, lies), bedrock));
        snow = mix(snow, lies, bedrock);
        stone = max(stone, bedrock * (1.0 - lies));
      }

      float lit = sunlit(vPoint, normal);
      // The sky a point sees (SkyShare), and less again far down a crevasse.
      float open = vOpen * (1.0 - 0.6 * smoothstep(1.0, 9.0, vDepth)) * (0.8 + 0.2 * drift.b);
      // The snow's own light, thrown back up, reaches under a lip the sky is hidden from.
      vec3 ambient = mix(uBounceColor * (0.3 + 0.7 * open), uSkyColor * open, surface.y * 0.5 + 0.5);
      float towards = dot(surface, uSunDir);
      // Snow passes light on under its surface: the edge of a shadow is soft and a little warm.
      float diffuse = mix(max(towards, 0.0), max(towards * 0.92 + 0.08, 0.0), snow) * lit;

      vec3 half_ = normalize(toEye + uSunDir);
      // Clear ice is glazed and shines; ice weathered white and grainy shines less, and wider.
      float gloss = mix(mix(40.0, 110.0, clear), 16.0, max(snow, stone));
      float sheen = mix(mix(0.5, 0.9, clear), 0.1, snow) * (1.0 - 0.95 * stone);
      float shine = pow(max(dot(surface, half_), 0.0), gloss) * sheen * lit;
      float edge = pow(1.0 - max(dot(surface, toEye), 0.0), 5.0);
      // Ice mirrors what's round it: the sky off a facet that tips up, the lit snow off one
      // that tips down, so each facet of a broken face has its own light.
      vec3 bounced = reflect(-toEye, surface);
      vec3 mirrored = mix(uBounceColor, uSkyColor * 1.5, smoothstep(-0.3, 0.5, bounced.y));

      vec3 toLamp;
      vec3 away = uLampPos - vPoint;
      float lampFar = length(away);
      toLamp = away / lampFar;
      float cone = smoothstep(0.80, 0.96, dot(-toLamp, uLampDir)) + smoothstep(0.2, 0.9, dot(-toLamp, uLampDir)) * 0.07;
      vec3 lamp = uLampColor * cone / (1.0 + lampFar * lampFar * 0.02);
      float lampOn = max(dot(surface, toLamp), 0.0);
      vec3 lampHalf = normalize(toEye + toLamp);
      float lampShine = pow(max(dot(surface, lampHalf), 0.0), gloss) * sheen * 1.4;

      // The snow's glitter: one crystal in two is a tiny mirror, 5 mm across and turned its own
      // way, that flashes where it's turned just between the sun and the eye, and another as the
      // eye moves on; at night the moon's and the headlamp's light flash in them too, but not
      // light through cloud. Laid off the plane the snow faces most, as its patterns are, so
      // none is drawn out down a slope; worked out only near the eye, from a hash of its cell.
      float glint = 0.0;
      float crystals = snow * (1.0 - 0.6 * trodden) * near;
      if (crystals > 0.15) {
        vec2 plane = facing.y >= max(facing.x, facing.z) ? vPoint.xz : (facing.x > facing.z ? vPoint.zy : vPoint.xy);
        uint hashed = crystalHash(uvec2(ivec2(floor(plane * 200.0))));
        vec3 facet = normalize(surface + (vec3(uvec3(hashed, hashed >> 10, hashed >> 20) & 0x3ffu) / 1023.0 - 0.5) * 1.4);
        float mirror = hashed >> 31 == 0u ? crystals * 6.0 : 0.0;
        // Under cloud the sun is no disc to flash; the moon's flashes are fainter to the eye.
        float sun = dot(uSunColor, vec3(1.0));
        float direct = smoothstep(1.5, 4.0, sun / max(dot(uSkyColor, vec3(1.0)), 1e-4)) * mix(0.4, 1.0, smoothstep(0.2, 1.5, sun));
        glint = mirror * smoothstep(0.996, 0.999, dot(facet, half_)) * lit * direct;
        lampShine += mirror * smoothstep(0.996, 0.999, dot(facet, lampHalf));
      }

      vec3 shaded = colour * (ambient + uSunColor * diffuse + lamp * lampOn)
                  + uSunColor * (shine + glint)
                  + lamp * lampShine
                  + mirrored * (0.04 + 0.96 * edge) * sheen * 0.75 * open;
      // Thin ice with the sun behind it glows from inside; and the light that has gone into a
      // block of ice comes back out of its shaded faces blue-green, as the photographs of the
      // Khumbu's seracs show them, never grey (#366).
      float through = pow(max(dot(-toEye, uSunDir), 0.0), 3.0) * (1.0 - snow) * (1.0 - deep);
      shaded += vec3(0.07, 0.34, 0.46) * uSunColor * through * 0.1;
      float within = (1.0 - snow) * (1.0 - stone) * (1.0 - 0.7 * deep) * (0.35 + 0.65 * clear);
      shaded += vec3(0.05, 0.29, 0.36) * (uSkyColor + uBounceColor + uSunColor * 0.25) * within * 0.22;
      // The ground in a tent's vestibule (#314): lit through its fly and by its lantern.
      float under = sheltered(vPoint);
      if (under > 0.0) {
        shaded = mix(shaded, colour * (indoors(vPoint, surface) + lamp * lampOn) + lamp * lampShine, under);
      }
      fragment = vec4(toScreen(throughAir(shaded, vPoint)), 1.0);
    }
  `;

  constructor(light: SceneLight, textures: GroundTextures) {
    super({
      glslVersion: GLSL3,
      uniforms: {
        ...light.uniforms,
        uSnow: { value: textures.snow },
        uCrust: { value: textures.crust },
        uIce: { value: textures.ice },
        uGlaze: { value: textures.glaze },
        uStone: { value: textures.stone },
        uTracks: { value: textures.tracks },
      },
      vertexShader: GroundMaterial.VERTEX,
      fragmentShader: GroundMaterial.FRAGMENT,
    });
  }
}
