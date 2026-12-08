import {
  LinearFilter,
  LinearMipmapLinearFilter,
  Mesh,
  OrthographicCamera,
  PlaneGeometry,
  RepeatWrapping,
  Scene,
  ShaderMaterial,
  WebGLRenderTarget,
} from "three";
import type { Texture, WebGLRenderer } from "three";

/**
 * Draws the patterns of snow and ice once, into textures, when the level loads. Each is worked
 * out by a shader from noise that repeats exactly at the texture's edges, so it tiles over the
 * glacier with no seam; after that a surface reads its pattern with a look-up, which a laptop's
 * built-in graphics does a hundred times faster than working the noise out at every pixel of
 * every frame (#311). These patterns are code; what code can't draw as well, such as the
 * climbers' faces and the threads of their cloth, is loaded (`HeadModel`, `ClothMaps`).
 */
export class TextureBaker {
  /** Noise that repeats every `period` cells, for the shaders that draw the patterns. */
  private static readonly NOISE = /* glsl */ `
    float corner(vec2 cell, float period) {
      cell = mod(cell, period);
      return fract(sin(dot(cell, vec2(127.1, 311.7))) * 43758.5453);
    }
    float lumps(vec2 at, float period) {
      vec2 cell = floor(at); vec2 share = fract(at);
      share = share * share * (3.0 - 2.0 * share);
      return mix(mix(corner(cell, period), corner(cell + vec2(1.0, 0.0), period), share.x),
                 mix(corner(cell + vec2(0.0, 1.0), period), corner(cell + vec2(1.0, 1.0), period), share.x),
                 share.y);
    }
    /** Layers of lumps, the first with periods.x cells across and periods.y up. */
    float fractal(vec2 uv, vec2 periods, int octaves) {
      float sum = 0.0; float strength = 0.5; float total = 0.0;
      for (int octave = 0; octave < octaves; octave++) {
        // Each layer keeps a whole number of cells each way, so it still meets itself.
        vec2 at = uv * periods;
        vec2 cell = floor(at); vec2 share = fract(at);
        share = share * share * (3.0 - 2.0 * share);
        float a = fract(sin(dot(mod(cell, periods) + float(octave) * 7.3, vec2(127.1, 311.7))) * 43758.5453);
        float b = fract(sin(dot(mod(cell + vec2(1.0, 0.0), periods) + float(octave) * 7.3, vec2(127.1, 311.7))) * 43758.5453);
        float c = fract(sin(dot(mod(cell + vec2(0.0, 1.0), periods) + float(octave) * 7.3, vec2(127.1, 311.7))) * 43758.5453);
        float d = fract(sin(dot(mod(cell + vec2(1.0, 1.0), periods) + float(octave) * 7.3, vec2(127.1, 311.7))) * 43758.5453);
        sum += strength * mix(mix(a, b, share.x), mix(c, d, share.x), share.y);
        total += strength; strength *= 0.5; periods *= 2.0;
      }
      return sum / total;
    }
    /** The cell of \`cells\` each way a point is in: how far its middle is, how far the next
     * cell's is, and the cell's own number. */
    vec3 cellAt(vec2 uv, float cells) {
      vec2 at = uv * cells; vec2 cell = floor(at); vec2 share = fract(at);
      float nearest = 9.0; float next = 9.0; vec2 own = vec2(0.0);
      for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) {
        vec2 step = vec2(float(i), float(j));
        vec2 other = mod(cell + step, cells);
        vec2 centre = vec2(corner(other, cells), corner(other + 17.3, cells));
        vec2 off = step + centre - share; float distance = dot(off, off);
        if (distance < nearest) { next = nearest; nearest = distance; own = other; }
        else if (distance < next) { next = distance; }
      }
      return vec3(sqrt(nearest), sqrt(next), corner(own + 5.7, cells));
    }
  `;

  /** A boot's print, as the patterns draw it: the double boot's sole that `ClimberBody` sculpts,
   * 31.6 cm long and 12.4 cm across at the ball, narrower at the heel, and under it a crampon's
   * points, two rows of five down the sole. One shape for the trench the route's boots have packed
   * down the trail (`TRACKS`) and for each print a climber presses as they walk (`PRINT`). Each
   * about the print's middle, in metres, its toe to +y. */
  private static readonly BOOT = /* glsl */ `
    /** 1 well inside the print, falling to 0 over \`edge\` of the way out to its outline. */
    float bootPrint(vec2 at, float edge) {
      // Narrower at the heel than at the ball.
      float half_ = 0.05 + 0.012 * smoothstep(-0.12, 0.06, at.y);
      float round_ = length(vec2(at.x / half_, at.y / 0.155));
      return 1.0 - smoothstep(1.05 - edge, 1.05, round_);
    }
    /** How far into a crampon point's hole a point is: two rows of five down the sole. */
    float points(vec2 at) {
      vec2 cell = vec2(abs(at.x) - 0.034, mod(at.y + 0.135, 0.056) - 0.028);
      float inSole = step(abs(at.y), 0.135);
      return (1.0 - smoothstep(0.004, 0.011, length(cell))) * inSole;
    }
  `;

  /** Snow: its surface's slopes in red and green (wind-packed drifts, sastrugi and grain), the
   * blotches of old and new snow in blue, and the crystals that catch the light in alpha. */
  static readonly SNOW = /* glsl */ `
    float height(vec2 uv) {
      float drifts = fractal(uv, vec2(5.0, 5.0), 4);
      float sastrugi = fractal(uv + drifts * 0.05, vec2(4.0, 22.0), 4);
      float grain = fractal(uv, vec2(96.0, 96.0), 3);
      return drifts * 0.55 + sastrugi * 0.3 + grain * 0.07;
    }
    vec4 pattern(vec2 uv) {
      float step = 1.0 / 1024.0;
      float here = height(uv);
      vec2 slope = vec2(height(uv + vec2(step, 0.0)) - here, height(uv + vec2(0.0, step)) - here) / step;
      float blotch = fractal(uv + 0.31, vec2(3.0, 3.0), 5);
      float crystal = corner(floor(uv * 1024.0), 1024.0);
      return vec4(clamp(0.5 - slope * 0.06, 0.0, 1.0), blotch, crystal);
    }
  `;

  /** How much a crust's slopes are scaled when baked, so the ground's shader can lay them back
   * in metres a metre (`CRUST`). */
  static readonly CRUST_SLOPES = 0.5;

  /** The glacier's snow as the sun and the wind have worked it, 4 m of it across the texture,
   * for the ground near the eye. In patches the sun has hollowed it into cups, 20 to 50 cm
   * across and a few centimetres deep, with sharp rims between them (suncups: "two cm to half a
   * meter in size", Betterton 2001, Physical Review E 63, 056129); between them the wind has
   * packed it smoother and rippled it, the ripples 12.5 cm apart and 5 mm tall with their crests
   * across the wind (snow ripples: 0.5 to 2 cm tall, 10 to 25 cm apart, Kochanski, Anderson &
   * Tucker 2019, The Cryosphere 13, 1267), gentle on the side it comes from and steep on the
   * other, wandering and broken; and over all of it the snow's grain. Its slopes in red and
   * green, in metres a metre times `CRUST_SLOPES`; blotches a metre or so across in blue, where
   * snow lies deeper or the ice shows through; and in alpha how far the sun has worked it, 0
   * where the wind has packed it smooth. */
  static readonly CRUST = /* glsl */ `
    float worked(vec2 uv) {
      return fractal(uv + 0.57, vec2(3.0, 3.0), 5);
    }
    float height(vec2 uv) {
      float wander = fractal(uv, vec2(4.0, 4.0), 3) + (fractal(uv + 0.4, vec2(16.0, 16.0), 2) - 0.5) * 0.5;
      vec2 bent = uv + (wander - 0.5) * 0.06;
      vec3 cups = cellAt(bent, 9.0);
      vec3 small = cellAt(bent + 0.37, 21.0);
      float sun = smoothstep(0.25, 0.55, worked(uv));
      float cup = cups.x * cups.x * 0.1 + small.x * small.x * 0.02;
      // The ripples' crests run along x, across a wind down the valley (along z).
      float phase = uv.y * 32.0 + (fractal(uv, vec2(6.0, 3.0), 3) - 0.5) * 5.0;
      float rise = fract(phase);
      float ripple = smoothstep(0.0, 0.75, rise) * (1.0 - smoothstep(0.75, 1.0, rise));
      ripple *= smoothstep(0.4, 0.65, fractal(uv + 0.21, vec2(8.0, 16.0), 3));
      float grain = fractal(uv, vec2(160.0, 160.0), 2);
      return cup * mix(0.25, 1.0, sun) + ripple * 0.005 * (1.0 - sun) + grain * 0.004;
    }
    vec4 pattern(vec2 uv) {
      float step = 1.0 / 1024.0;
      float here = height(uv);
      // The slopes in metres a metre: the texture is 4 m across.
      vec2 slope = vec2(height(uv + vec2(step, 0.0)) - here, height(uv + vec2(0.0, step)) - here) / (step * 4.0);
      float blotch = fractal(uv + 0.31, vec2(3.0, 3.0), 5);
      return vec4(clamp(0.5 - slope * ${TextureBaker.CRUST_SLOPES.toFixed(2)}, 0.0, 1.0), blotch, worked(uv));
    }
  `;

  /** Ice: its surface's slopes in red and green, the scallops the sun and the wind melt into a
   * face with sharp rims between them, the runnels down it and its grain, cut by the cracks
   * it broke along; the year's layers in blue, running across the texture;
   * and the cracks themselves in alpha. */
  static readonly ICE = /* glsl */ `
    /** The cracks at a point, 0 to 1: ice cleaves upright, along the crevasses, and level,
     * along its layers, so its cracks are wandering lines of those two kinds, each showing
     * for a stretch and closing again. */
    float cracks(vec2 uv) {
      float wander = fractal(uv, vec2(3.0, 3.0), 3) - 0.5;
      float u = uv.x * 3.0 + wander * 0.9 + (fractal(uv, vec2(2.0, 5.0), 2) - 0.5) * 0.5;
      float upright = 1.0 - smoothstep(0.0, 0.02, abs(fract(u) - 0.5));
      upright *= smoothstep(0.55, 0.66, fractal(uv + vec2(0.0, 0.3), vec2(3.0, 2.0), 2));
      float v = uv.y * 3.0 + wander * 0.5 + (fractal(uv + 0.5, vec2(4.0, 2.0), 2) - 0.5) * 0.4;
      float level = 1.0 - smoothstep(0.0, 0.018, abs(fract(v) - 0.5));
      level *= smoothstep(0.56, 0.66, fractal(uv + vec2(0.4, 0.0), vec2(2.0, 4.0), 2));
      return max(upright, level * 0.7);
    }
    float height(vec2 uv) {
      float wander = fractal(uv, vec2(3.0, 3.0), 3);
      vec2 bent = uv + (wander - 0.5) * 0.05;
      float cups = 1.0 - abs(2.0 * fractal(bent, vec2(11.0, 9.0), 3) - 1.0);
      float runnels = fractal(bent, vec2(34.0, 4.0), 3);
      float grain = fractal(uv, vec2(80.0, 80.0), 3);
      return cups * cups * 0.3 + runnels * 0.2 + grain * 0.06 - cracks(uv) * 0.25;
    }
    vec4 pattern(vec2 uv) {
      float step = 1.0 / 1024.0;
      float here = height(uv);
      vec2 slope = vec2(height(uv + vec2(step, 0.0)) - here, height(uv + vec2(0.0, step)) - here) / step;
      float wander = fractal(uv, vec2(3.0, 3.0), 3);
      float layers = fractal(uv + vec2(0.0, wander * 0.08), vec2(2.0, 26.0), 4);
      return vec4(clamp(0.5 - slope * 0.035, 0.0, 1.0), layers, cracks(uv));
    }
  `;

  /** The boots' tracks along the trail, 0.8 m across the texture and 1.25 m along it, a
   * stride: the trench hundreds of boots have packed down the trail's middle, a left print and
   * a right one in it, each with the marks of a crampon's points. The snow's slopes in red and
   * green, how deep it is trodden in blue. */
  static readonly TRACKS = /* glsl */ `
    ${TextureBaker.BOOT}
    float height(vec2 uv) {
      // Whole strides repeat along the texture: the left print, and the right half a stride on.
      vec2 at = vec2(uv.x * 0.8 - 0.4, uv.y * 1.25);
      vec2 left = vec2(at.x + 0.1, mod(at.y + 0.3125, 1.25) - 0.625);
      vec2 right = vec2(at.x - 0.1, mod(at.y + 0.9375, 1.25) - 0.625);
      float trench = exp(-(at.x * at.x) / 0.05);
      float churned = fractal(uv, vec2(9.0, 14.0), 3) * 0.6 + fractal(uv, vec2(40.0, 60.0), 2) * 0.4;
      // Trodden over and over, a print's walls have slumped.
      float prints = max(bootPrint(left, 0.55), bootPrint(right, 0.55));
      float spikes = max(points(left), points(right));
      return -0.035 * trench * (0.3 + churned) - 0.032 * prints - 0.01 * spikes * prints;
    }
    vec4 pattern(vec2 uv) {
      float step = 1.0 / 512.0;
      float here = height(uv);
      // The slopes in metres a metre: the texture is 0.8 m one way and 1.25 m the other.
      vec2 slope = vec2((height(uv + vec2(step, 0.0)) - here) / (step * 0.8),
                        (height(uv + vec2(0.0, step)) - here) / (step * 1.25));
      return vec4(clamp(0.5 - slope * 0.35, 0.0, 1.0), clamp(-here / 0.09, 0.0, 1.0), 1.0);
    }
  `;

  /** A boot's print in the snow (#352): a right boot's, its toe up the texture, which is 0.24 m
   * across and 0.4 m along. How its floor and walls slope across and along it in red and green,
   * for a print a metre deep, so the shader that lays it scales them by the print's own depth; how
   * far down into it a point is in blue, 0 at the snow's surface and 1 on its floor; and the holes
   * of the crampon's points in alpha. The snow it pushed aside rises in a low rim round it. */
  static readonly PRINT = /* glsl */ `
    ${TextureBaker.BOOT}
    vec2 onPrint(vec2 uv) {
      vec2 at = vec2((uv.x - 0.5) * 0.24, (uv.y - 0.5) * 0.4);
      // A right boot's forefoot reaches a little in, towards its big toe on the left.
      at.x += 0.007 * smoothstep(-0.04, 0.1, at.y);
      return at;
    }
    float height(vec2 uv) {
      vec2 at = onPrint(uv);
      float floor_ = bootPrint(at, 0.6);
      float rim = max(bootPrint(at * 0.84, 0.9) - floor_, 0.0);
      // The heel and the ball of the foot press in deepest, the arch between them less, and the
      // floor is a little uneven.
      float arch = exp(-pow((at.y + 0.015) / 0.035, 2.0));
      float tread = 1.0 - 0.15 * arch + 0.08 * (fractal(uv, vec2(12.0, 20.0), 2) - 0.5);
      return -floor_ * tread + rim * 0.08;
    }
    vec4 pattern(vec2 uv) {
      float step = 1.0 / 256.0;
      float here = height(uv);
      // The slopes in metres a metre: the texture is 0.24 m one way and 0.4 m the other.
      vec2 slope = vec2((height(uv + vec2(step, 0.0)) - here) / (step * 0.24),
                        (height(uv + vec2(0.0, step)) - here) / (step * 0.4));
      vec2 at = onPrint(uv);
      float spikes = points(at) * bootPrint(at, 0.6);
      return vec4(clamp(0.5 + slope * 0.006, 0.0, 1.0), clamp(-here, 0.0, 1.0), spikes);
    }
  `;

  /** Bare ice seen from above, as the trail's blue ice and the tops of the blocks the wind has
   * swept clear are (#352): swelling a little and hollowed into shallow cups by the sun, soft
   * rims between them, a fine grain, and here and there a hairline fracture, white where it has
   * opened, wandering for a stretch and closing again. Its slopes in red and green; in blue how
   * clear the ice is, bubbly white at 0.2 to clear blue at 1, and below 0.15 the dust in a
   * cryoconite hole, the dark grit the wind leaves that melts its way in; and the fractures in
   * alpha. Nothing in it runs one way more than another, so it reads the same however the trail
   * turns. */
  static readonly GLAZE = /* glsl */ `
    /** A hairline fracture: a line where two of the ice's big crystals meet, wandering, showing
     * for a stretch and closing again. */
    float fractures(vec2 uv) {
      float wander = fractal(uv + 0.13, vec2(3.0, 3.0), 3) - 0.5;
      vec3 crystal = cellAt(uv + wander * 0.14, 4.0);
      float line = 1.0 - smoothstep(0.0, 0.018, crystal.y - crystal.x);
      return line * smoothstep(0.64, 0.74, fractal(uv + 0.71, vec2(5.0, 5.0), 3));
    }
    /** A cryoconite hole: 1 in its dark middle. */
    float hole(vec2 uv) {
      vec3 pit = cellAt(uv + 0.29, 23.0);
      return step(0.975, pit.z) * (1.0 - smoothstep(0.05, 0.15, pit.x));
    }
    float height(vec2 uv) {
      float wander = fractal(uv, vec2(4.0, 4.0), 3);
      vec2 bent = uv + (wander - 0.5) * 0.12;
      vec3 cups = cellAt(bent, 7.0);
      vec3 small = cellAt(bent + 0.37, 17.0);
      float rims = 1.0 - smoothstep(0.0, 0.3, cups.y - cups.x);
      float swell = fractal(uv + 0.2, vec2(6.0, 6.0), 4);
      float grain = fractal(uv, vec2(64.0, 64.0), 3);
      return cups.x * cups.x * 0.12 + rims * 0.01 + small.x * small.x * 0.03 + swell * 0.25
        + grain * 0.03 - fractures(uv) * 0.006 - hole(uv) * 0.02;
    }
    vec4 pattern(vec2 uv) {
      float step = 1.0 / 1024.0;
      float here = height(uv);
      vec2 slope = vec2(height(uv + vec2(step, 0.0)) - here, height(uv + vec2(0.0, step)) - here) / step;
      // Clear ice in patches, white and bubbly between them, and whiter along a fracture.
      float clear = 0.2 + 0.8 * smoothstep(0.38, 0.66, fractal(uv + 0.53, vec2(3.0, 3.0), 4));
      float fracture = fractures(uv);
      clear = mix(clear, 0.2, fracture * 0.6);
      return vec4(clamp(0.5 - slope * 0.05, 0.0, 1.0), mix(clear, 0.05, hole(uv)), fracture);
    }
  `;

  /**
   * What picks and front points do to a face of ice (#344, #372), eight to the texture, four
   * across and two up, each its own: above, three craters a pick leaves where it bit soundly,
   * and the two slots a boot's front points leave; below, three bowls a pick leaves where it bit
   * poorly and a plate of ice broke off round it, and another boot's slots. A crater is the slot
   * the blade cut, upright and deepest, the ice crushed white round it and spalled off in
   * shallow scoops, their edges white with fractures, and the cracks running out from it,
   * wandering and branching. A plate's bowl is shallow and glassy, rippled round where the pick
   * struck a little off its middle, its rim a crisp white step, cracks running on out of it. The
   * depth in red, from the face's surface at 0 to the bottom of the slot at 1; how white the ice
   * is, crushed or fractured, in green; the cracks in blue; and how far out from where it was
   * struck a point is in alpha, which a crack grows out to. Each fades out before its cell's edge.
   */
  static readonly CRATERS = /* glsl */ `
    float craterHash(float n) { return fract(sin(n) * 43758.5453); }
    /** One crack from the middle, at a point \`r\` out and turned \`angle\`: how much the point
     * is on it, between \`from\` and \`reach\` out. */
    float craterCrack(float r, float angle, float base, float from, float reach, float wide, float seed) {
      float wander = (lumps(vec2(r * 5.0 + seed * 5.3, seed * 3.1), 64.0) - 0.5) * 0.55;
      float along = base + wander / max(r, 0.12) * 0.22;
      float off = atan(sin(angle - along), cos(angle - along)) * r;
      float width = mix(wide, 0.003, clamp((r - from) / max(reach - from, 0.01), 0.0, 1.0));
      float out_ = (1.0 - smoothstep(reach * 0.8, reach, r)) * smoothstep(from, from + 0.05, r);
      return (1.0 - smoothstep(width * 0.45, width, abs(off))) * out_;
    }
    /** Cracks out from the middle, \`count\` of them, each from \`from\` out to a reach between
     * \`near\` and \`far\`, with a branch off each partway. */
    float craterCracks(vec2 p, float seed, float count, float from, float near, float far, float wide) {
      float r = length(p);
      float angle = atan(p.y, p.x);
      float crack = 0.0;
      for (int k = 0; k < 9; k++) {
        float fk = float(k);
        if (fk >= count) { break; }
        float base = 6.2831853 * (fk + 0.7 * craterHash(seed * 13.1 + fk * 7.7)) / count;
        float reach = mix(near, far, craterHash(seed * 3.7 + fk * 1.31));
        float one = craterCrack(r, angle, base, from, reach, wide, seed + fk);
        float start = mix(from + 0.1, reach * 0.6, craterHash(seed * 5.9 + fk * 2.3));
        float turn = (craterHash(seed * 9.1 + fk) - 0.5) * 1.3;
        float branch = craterCrack(r, angle, base + turn * start / max(r, start), start, reach * 0.8,
          wide * 0.5, seed + fk + 0.5) * smoothstep(start, start + 0.04, r);
        crack = max(crack, max(one, branch * 0.8));
      }
      return crack;
    }
    /** Lumps round a circle, \`way\` the way out from its middle, a length of 1, \`many\` of
     * them round it: the same all the way round, with no seam where the angle turns over. */
    float craterRound(vec2 way, float many, float seed) {
      return lumps(way * many * 0.16 + vec2(seed * 5.3, seed * 2.9), 64.0);
    }
    /** A flake of ice spalled off, about an ellipse round \`c\` with \`radii\`, turned \`turn\`,
     * its outline ragged, \`h\` deep: how deep it is at \`p\`, a shallow shell with a sharp edge,
     * and how near \`p\` is to that edge, the step the flake broke off along. */
    vec2 craterScoop(vec2 p, vec2 c, vec2 radii, float turn, float h, float seed) {
      vec2 d = p - c;
      float cs = cos(turn); float sn = sin(turn);
      vec2 q = vec2(cs * d.x + sn * d.y, -sn * d.x + cs * d.y) / radii;
      float r = length(q) * (1.0 + (craterRound(q / max(length(q), 1e-4), 9.0, seed) - 0.5) * 0.35);
      float inside = 1.0 - smoothstep(0.92, 1.0, r);
      float depth = h * pow(max(1.0 - r * r, 0.0), 0.35) * inside;
      float edge = (1.0 - smoothstep(0.0, 0.05, abs(r - 0.95))) * smoothstep(0.3, 0.6, h * 3.0);
      return vec2(depth, edge);
    }
    /** Where a pick bit soundly: its slot, deepest, the ice knocked in round it, a few flakes
     * spalled off beside it, most above, where the shaft levered, the ice round it starred
     * white, whitest by the slot, and the cracks. */
    vec4 craterStrike(vec2 p, float seed) {
      float r = length(p);
      vec2 way = p / max(r, 1e-4);
      float slot = (1.0 - smoothstep(0.026, 0.046, abs(p.x)))
        * (1.0 - smoothstep(0.16, 0.24, abs(p.y + 0.02)));
      float depth = slot * (0.85 + 0.15 * (1.0 - smoothstep(0.0, 0.2, abs(p.y + 0.02))));
      float funnel = 0.24 * pow(max(1.0 - length(p * vec2(1.4, 0.8)) / 0.22, 0.0), 1.5);
      depth = max(depth, funnel);
      float edges = 0.0;
      float floors = 0.0;
      float count = 1.0 + floor(craterHash(seed * 1.3) * 2.99);
      for (int k = 0; k < 4; k++) {
        float fk = float(k);
        if (fk >= count) { break; }
        float a = 1.5708 + (craterHash(seed * 3.1 + fk * 1.7) - 0.5) * 4.4 + fk * 2.1;
        float off = mix(0.06, 0.18, craterHash(seed * 5.3 + fk * 2.9));
        vec2 radii = vec2(mix(0.08, 0.2, craterHash(seed * 7.1 + fk)),
          mix(0.06, 0.13, craterHash(seed * 9.7 + fk * 3.3)));
        vec2 scoop = craterScoop(p, vec2(cos(a), sin(a)) * off, radii,
          a + (craterHash(seed * 4.1 + fk) - 0.5) * 1.2, mix(0.1, 0.28, craterHash(seed * 11.3 + fk * 0.7)),
          seed + fk * 7.0);
        depth = max(depth, scoop.x);
        edges = max(edges, scoop.y);
        floors = max(floors, smoothstep(0.0, 0.03, scoop.x));
      }
      // Starred white round it, ragged, whitest by the slot, and fine feathers of white out of it.
      float ragged = (craterRound(way, 6.0, seed) - 0.5) * 0.2 + (craterRound(way, 18.0, seed + 3.0) - 0.5) * 0.08;
      float reach = mix(0.32, 0.46, craterHash(seed * 2.7)) + ragged;
      float far = length(p * vec2(1.1, 0.85));
      float starred = 1.0 - smoothstep(reach * 0.45, reach, far);
      float feathers = smoothstep(0.58, 0.82, craterRound(way, 40.0, seed + 9.0))
        * (1.0 - smoothstep(reach * 0.6, reach * 1.35, far)) * smoothstep(0.05, 0.12, far);
      float grains = lumps(p * 38.0 + seed * 17.0, 64.0);
      depth = max(depth - starred * grains * 0.03, 0.0);
      float crack = craterCracks(p, seed, 7.0, 0.12, 0.42, 0.92, 0.014);
      float white = starred * (0.8 + 0.2 * grains) * (1.0 - 0.3 * smoothstep(0.08, reach, far));
      // The flakes' floors are fresh ice, clear: only their edges are white.
      white = max(white * (1.0 - 0.75 * floors), max(edges * 0.8, feathers * 0.6));
      white = max(white, 1.0 - smoothstep(0.05, 0.11, length(p * vec2(1.6, 0.7))));
      return vec4(depth, white, crack, clamp(r, 0.0, 1.0));
    }
    /** Where a pick bit poorly: the bowl a plate of ice left as it broke off way where it was
     * struck, glassy, rippled faintly way the blow and streaked out from it, its rim a crisp
     * white step; the pick's slot, the ice crushed white round it, and cracks running on out of
     * the rim. */
    vec4 craterPlate(vec2 p, float seed) {
      vec2 hit = (vec2(craterHash(seed * 2.1), craterHash(seed * 4.3)) - 0.5) * 0.22;
      vec2 from = p - hit;
      float out_ = length(from);
      vec2 way = from / max(out_, 1e-4);
      float outline = 0.6 + (craterRound(way, 5.0, seed) - 0.5) * 0.28
        + (craterRound(way, 16.0, seed + 1.7) - 0.5) * 0.08;
      float r = out_ / outline;
      float inside = 1.0 - smoothstep(0.97, 1.0, r);
      float bowl = 0.3 * pow(max(1.0 - r * r, 0.0), 0.4);
      float wobble = (craterRound(way, 7.0, seed + 4.0) - 0.5) * 2.5;
      float ripples = 0.018 * sin(r * 21.0 + wobble + seed * 2.0) * (1.0 - r);
      float hackles = (craterRound(way, 30.0, seed + 6.0) - 0.5) * 0.04 * smoothstep(0.15, 0.6, r);
      float depth = (bowl + ripples + hackles + 0.1) * inside;
      float slot = (1.0 - smoothstep(0.022, 0.04, abs(from.x)))
        * (1.0 - smoothstep(0.08, 0.12, abs(from.y)));
      depth = max(depth, slot);
      float rim = (1.0 - smoothstep(0.0, 0.035, abs(r - 0.985))) * smoothstep(0.5, 0.9, r)
        * (0.5 + 0.5 * smoothstep(0.3, 0.7, craterRound(way, 12.0, seed + 2.0)));
      float milky = smoothstep(0.55, 0.85, lumps(p * 6.0 + seed * 3.0, 64.0)) * 0.25 * inside;
      float crushed = 1.0 - smoothstep(0.05, 0.13, length(from * vec2(1.3, 0.8)));
      float white = max(max(rim * 0.9, milky), crushed);
      float crack = craterCracks(from, seed, 6.0, outline * 0.9, outline * 1.15, outline * 1.6, 0.012);
      return vec4(depth, white, max(crack * (1.0 - inside * 0.8), rim * 0.4), clamp(out_, 0.0, 1.0));
    }
    /** A boot's front points kicked in: two slots side by side, the ice crushed way each, and a
     * crack or two off them. */
    vec4 craterKick(vec2 p, float seed) {
      float depth = 0.0;
      float white = 0.0;
      for (int k = 0; k < 2; k++) {
        vec2 at = p - vec2(k == 0 ? -0.5 : 0.5, (craterHash(seed + float(k)) - 0.5) * 0.12);
        float slot = (1.0 - smoothstep(0.07, 0.12, abs(at.x)))
          * (1.0 - smoothstep(0.22, 0.32, abs(at.y)));
        depth = max(depth, slot * (0.8 + 0.2 * (1.0 - smoothstep(0.0, 0.3, abs(at.y)))));
        float rough = (craterRound(at / max(length(at), 1e-4), 5.0, seed + float(k)) - 0.5) * 0.1;
        white = max(white, 1.0 - smoothstep(0.16 + rough, 0.3 + rough, length(at * vec2(1.0, 0.6))));
      }
      float crack = craterCracks(p, seed, 4.0, 0.35, 0.6, 0.9, 0.02);
      return vec4(depth, white * 0.9, crack, clamp(length(p) * 0.8, 0.0, 1.0));
    }
    vec4 pattern(vec2 uv) {
      vec2 cell = floor(uv * vec2(4.0, 2.0));
      vec2 p = fract(uv * vec2(4.0, 2.0)) * 2.0 - 1.0;
      float seed = cell.x + cell.y * 4.0 + 1.0;
      vec4 mark = cell.x > 2.5
        ? craterKick(p, seed)
        : cell.y > 0.5 ? craterStrike(p, seed) : craterPlate(p, seed);
      float border = 1.0 - smoothstep(0.84, 0.97, max(abs(p.x), abs(p.y)));
      return mark * vec4(border, border, border, 1.0);
    }
  `;
  /** High cloud: the thin streaks of ice that cross a clear Himalayan sky in red, drawn out
   * along the wind, and the heavier cloud that an overcast day closes it with in green. */
  static readonly CLOUD = /* glsl */ `
    vec4 pattern(vec2 uv) {
      float wander = fractal(uv, vec2(3.0, 3.0), 3);
      vec2 bent = uv + (wander - 0.5) * 0.14;
      float streaks = fractal(bent, vec2(3.0, 15.0), 5);
      float patches = fractal(uv + 0.4, vec2(2.0, 2.0), 3);
      float wisps = smoothstep(0.52, 0.8, streaks * 0.62 + patches * 0.5);
      float heavy = fractal(uv + 0.2, vec2(4.0, 4.0), 5);
      return vec4(wisps, heavy, patches, 1.0);
    }
  `;

  /** Cloth: the slopes of its creases in red and green, long folds running across the texture as
   * they run round a sleeve or a leg, softer ones between; the weave of its threads in blue; and
   * the blotches that wear and dirt leave in alpha. */
  static readonly FABRIC = /* glsl */ `
    float creases(vec2 uv) {
      float wander = fractal(uv, vec2(4.0, 4.0), 3);
      float folds = fractal(uv + vec2(0.0, wander * 0.08), vec2(5.0, 26.0), 4);
      float soft = fractal(uv + 0.23, vec2(9.0, 9.0), 3);
      return folds * 0.75 + soft * 0.25;
    }
    vec4 pattern(vec2 uv) {
      float dx = 1.0 / 1024.0;
      float here = creases(uv);
      vec2 slope = vec2(creases(uv + vec2(dx, 0.0)) - here, creases(uv + vec2(0.0, dx)) - here) / dx;
      vec2 thread = uv * 6.2831853 * 192.0;
      float weave = 0.5 + 0.5 * sin(thread.x) * sin(thread.y + 1.5707963 * step(0.0, sin(thread.x * 0.5)));
      float wear = fractal(uv + 0.37, vec2(6.0, 6.0), 5);
      return vec4(clamp(0.5 - slope * 0.012, 0.0, 1.0), weave, wear);
    }
  `;

  /** A kernmantle rope's sheath, once round it (across) and as far along it (up), for the fixed
   * lines and the cowstails (#329): sixteen yarns each way wound round the core at 45°, braided
   * two over and two under, as a static line's sheath is. The slopes of the yarn on top in red and
   * green, along the rope and round it; which yarn is a tracer of another colour in blue, a light
   * one at 0.5 and a dark one at 1; and how high the yarn stands in alpha, for the grooves' shade. */
  static readonly ROPE = /* glsl */ `
    float yarn(vec2 uv) {
      float a = (uv.x + uv.y) * 16.0;
      float b = (uv.x - uv.y) * 16.0;
      bool aOnTop = mod(floor(a) + floor(b), 4.0) < 2.0;
      float across = aOnTop ? fract(a) : fract(b);
      float along = aOnTop ? fract(b) : fract(a);
      return pow(sin(3.14159265 * across), 0.7) * (0.72 + 0.28 * sin(3.14159265 * along));
    }
    vec4 pattern(vec2 uv) {
      float dx = 1.0 / 512.0;
      float here = yarn(uv);
      vec2 slope = vec2(yarn(uv + vec2(0.0, dx)) - here, yarn(uv + vec2(dx, 0.0)) - here) / dx;
      float a = floor((uv.x + uv.y) * 16.0);
      float b = floor((uv.x - uv.y) * 16.0);
      bool aOnTop = mod(a + b, 4.0) < 2.0;
      float carrier = mod(aOnTop ? a : b + 5.0, 16.0);
      float tracer = carrier == 3.0 || carrier == 11.0 ? 0.5 : (carrier == 7.0 ? 1.0 : 0.0);
      return vec4(clamp(0.5 - slope * 0.004, 0.0, 1.0), tracer, here);
    }
  `;

  /** Stone: the moraine's rubble under Base Camp, stones of every size lying against one
   * another. Each stone's rounded top in red and green, its own shade in blue, and the dark gaps
   * between the stones in alpha. */
  static readonly STONE = /* glsl */ `
    /** The stone a point is on, among \`cells\` each way: the way to its middle, its own number,
     * and how near its edge. */
    vec4 stoneAt(vec2 uv, float cells) {
      vec2 at = uv * cells; vec2 cell = floor(at); vec2 share = fract(at);
      float nearest = 9.0; float next = 9.0; vec2 own = vec2(0.0); vec2 toMiddle = vec2(0.0);
      for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) {
        vec2 step = vec2(float(i), float(j));
        vec2 other = mod(cell + step, cells);
        vec2 centre = vec2(corner(other, cells), corner(other + 17.3, cells));
        vec2 off = step + centre - share; float distance = dot(off, off);
        if (distance < nearest) { next = nearest; nearest = distance; own = other; toMiddle = off; }
        else if (distance < next) { next = distance; }
      }
      return vec4(toMiddle, corner(own + 3.1, cells), sqrt(next) - sqrt(nearest));
    }
    vec4 pattern(vec2 uv) {
      float wander = fractal(uv, vec2(4.0, 4.0), 3) - 0.5;
      vec4 big = stoneAt(uv + wander * 0.03, 7.0);
      vec4 small = stoneAt(uv + 0.41 + wander * 0.02, 23.0);
      // A big stone here and there, small ones between.
      float isBig = step(0.62, big.z) * smoothstep(0.02, 0.1, big.w);
      vec4 stone = mix(small, big, isBig);
      float gap = 1.0 - smoothstep(0.0, 0.09, stone.w);
      float grit = fractal(uv, vec2(90.0, 90.0), 3);
      // Rounded: the top tips away from the middle, more towards the edge.
      vec2 tilt = -stone.xy * (0.5 + 1.2 * (1.0 - smoothstep(0.0, 0.35, stone.w))) + (grit - 0.5) * 0.25;
      float shade = stone.z * 0.65 + fractal(uv + 0.7, vec2(5.0, 5.0), 3) * 0.25 + grit * 0.1;
      return vec4(clamp(0.5 + tilt * 0.5, 0.0, 1.0), shade, gap);
    }
  `;

  private readonly scene = new Scene();
  private readonly camera = new OrthographicCamera(-1, 1, 1, -1, 0, 1);

  constructor(private readonly renderer: WebGLRenderer) {}

  /** A pattern drawn into a texture `size` pixels across and `high` up, which repeats. */
  bake(pattern: string, size = 1024, high = size): Texture {
    const target = new WebGLRenderTarget(size, high, {
      generateMipmaps: true,
      minFilter: LinearMipmapLinearFilter,
      magFilter: LinearFilter,
      wrapS: RepeatWrapping,
      wrapT: RepeatWrapping,
      depthBuffer: false,
      anisotropy: Math.min(4, this.renderer.capabilities.getMaxAnisotropy()),
    });
    const material = new ShaderMaterial({
      vertexShader:
        "varying vec2 vUv; void main() { vUv = uv; gl_Position = vec4(position.xy, 0.0, 1.0); }",
      fragmentShader: `varying vec2 vUv;\n${TextureBaker.NOISE}\n${pattern}\nvoid main() { gl_FragColor = pattern(vUv); }`,
    });
    const quad = new Mesh(new PlaneGeometry(2, 2), material);
    this.scene.add(quad);
    this.renderer.setRenderTarget(target);
    this.renderer.render(this.scene, this.camera);
    this.renderer.setRenderTarget(null);
    this.scene.remove(quad);
    quad.geometry.dispose();
    material.dispose();
    return target.texture;
  }
}
