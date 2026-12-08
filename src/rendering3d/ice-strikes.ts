import {
  BufferAttribute,
  BufferGeometry,
  DynamicDrawUsage,
  Float32BufferAttribute,
  GLSL3,
  Group,
  InstancedBufferAttribute,
  InstancedMesh,
  Matrix4,
  PlaneGeometry,
  Points,
  Quaternion,
  Raycaster,
  ShaderMaterial,
  Vector3,
} from "three";
import type { Material, Object3D, Texture } from "three";

import type { Blade, StrikeSink } from "./climber-tools";
import { SceneLight } from "./scene-light";
import { Solid } from "./solid";
import { SunShadows } from "./sun-shadows";

/** What a mark on the ice is: where a pick bit soundly, where it bit poorly and a plate of ice
 * broke off round it, or where a boot's front points kicked in. */
type MarkKind = "sound" | "poor" | "kick";

/** A piece of ice knocked off a face: a chip, a shard of a plate, or a plate. Where it is and how
 * fast it goes, in the world; how it's turned and how it spins, in radians a second about the
 * world's axes; how it's drawn out each way of its own, its own shape; how big it is; how long
 * it has flown, or lain, and how long it may; a point of
 * the face it came off and the way out of that face, which it doesn't go back into; how high the
 * ground is under it, where it lands; whether it lies there, how many times it has bounced, and
 * whether the player's own pick knocked it off. */
interface Piece {
  readonly at: Vector3;
  readonly speed: Vector3;
  readonly turn: Quaternion;
  readonly spin: Vector3;
  readonly face: Vector3;
  readonly out: Vector3;
  readonly shape: Vector3;
  size: number;
  age: number;
  life: number;
  ground: number;
  lain: boolean;
  bounces: number;
  own: boolean;
}

/** How a burst of chips flies off the ice: how many, how fast, how big, each between two bounds,
 * and how much faster upwards; how far they spread from straight out of the ice, in radians; and
 * how many puffs of powder go with them. */
interface Burst {
  readonly chips: number;
  readonly speed: readonly [number, number];
  readonly size: readonly [number, number];
  readonly lift: number;
  readonly spread: number;
  readonly puffs: number;
}

/** Ice come down where it can be heard (#372): a plate of it shattering on the ground under the
 * face it broke off, where, how big it was across, in metres, and whether the player's own pick
 * broke it off. */
export interface IceFall {
  readonly at: Vector3;
  readonly size: number;
  readonly own: boolean;
}

/**
 * What picks and boots do to a face of ice in the 3D picture (#344, #372). Where a pick bites
 * soundly it leaves a crater: the slot its blade cut, deepest, the ice round it crushed white and
 * spalled off in shallow scoops, and the cracks running out from it, grown out in a tenth of a
 * second; where it bites poorly, into brittle ice, a plate of it breaks off round the pick, a
 * hand's breadth across, and leaves a shallow, glassy bowl with a crisp white rim; where a boot's
 * front points kick in, two small slots side by side. Each is a hole in the ice, not a picture on
 * it: drawn on a quad laid on the face from a texture of eight marks baked once
 * (`TextureBaker.CRATERS`: how deep, how white, the cracks, how far from where it was struck),
 * the eye's ray followed down into it to where it meets the relief, so a slot is seen into from
 * the side and its walls hide its bottom, and lit by the scene's light as its own slopes face it,
 * clear and blue down in it, white where the ice is crushed. The marks stay half an hour and
 * fade. The plate falls, tumbling, off the face and shatters on the ground under it; the chips
 * spin off the face, flakes of it, flat where they were its surface and domed where they broke
 * out, glinting, and fall, bounce and lie on the ground under the face, where they stay a few
 * minutes; a puff of powder drifts and thins. Each mark is laid on the ice where the pick's blade
 * went in, found on the ground's mesh along the blade's own line, so it sits on whatever facet
 * the face has there, its slot along the blade's flat as the blade cut it, into a face or down
 * into the ground over its lip; a boot's ahead of its toe, upright. Pools of so many, the oldest
 * taken again, so a strike allocates nothing; the player's own strikes also jolt their eyes
 * (`StrikeKick`).
 */
export class IceStrikes implements StrikeSink {
  /** How many marks of picks and of boots there are at most, how many chips, plates and puffs
   * of powder. */
  private static readonly MARKS = { picks: 96, kicks: 64 };
  private static readonly CHIPS = 256;
  private static readonly PLATES = 6;
  private static readonly PUFFS = 160;
  /** How far a chip is drawn out or squeezed each way across it, at random, so no two chips are
   * the same shape. */
  private static readonly CHIP_SHAPE: readonly [number, number] = [0.55, 1.25];
  /** How wide a mark is, in metres: a sound strike's crater, a poor one's bowl, the slots a
   * boot's front points leave; each made a little bigger or smaller at random, by up to this
   * share. */
  private static readonly MARK: Readonly<Record<MarkKind, number>> = {
    sound: 0.18,
    poor: 0.34,
    kick: 0.07,
  };
  private static readonly MARK_SPREAD = 0.15;
  /** How deep each goes into the ice at its deepest, the bottom of the slot, in metres. */
  private static readonly DEPTH: Readonly<Record<MarkKind, number>> = {
    sound: 0.035,
    poor: 0.06,
    kick: 0.02,
  };
  /** How many marks the texture has across and up, and how many of its columns are picks'. */
  private static readonly CELLS = { across: 4, up: 2, picks: 3 };
  /** How long a mark stays, and how long of that it takes to fade, in seconds. */
  private static readonly LIFE = { stays: 1800, fades: 60 };
  /** How long a mark's cracks take to grow out to their ends, in seconds. */
  private static readonly GROW = 0.09;
  /** How many steps the eye's ray is followed down into a mark in, and how many times the last
   * is halved to where it met the relief. */
  private static readonly STEPS = { march: 14, halvings: 4 };
  /** How far over the ice a mark is drawn, so it never sinks into it, in metres. */
  private static readonly OVER = 0.003;
  /** How far back along the blade from the point of it out of the ice the ice is looked for, and
   * how far past its point. */
  private static readonly SEEK = { before: 0.35, past: 0.35 };
  /** Where a boot's front points are looked for on the ice: from how far behind the middle of
   * its sole and how far up from it, to how far ahead of it, in metres. */
  private static readonly KICK = { back: 0.1, up: 0.03, reach: 0.45 };
  /** How far a mark is turned its own way about the blade's cut, at most, in radians. */
  private static readonly WANDER = 0.06;
  private static readonly BURSTS: Readonly<
    Record<"sound" | "poor" | "pulled" | "kick" | "shatter", Burst>
  > = {
    sound: {
      chips: 10,
      speed: [0.8, 2.3],
      size: [0.006, 0.016],
      lift: 0.6,
      spread: 0.9,
      puffs: 12,
    },
    poor: { chips: 16, speed: [0.5, 1.7], size: [0.008, 0.022], lift: 0.6, spread: 1.2, puffs: 20 },
    pulled: { chips: 4, speed: [0.3, 0.9], size: [0.004, 0.01], lift: 0.6, spread: 1.0, puffs: 6 },
    kick: { chips: 3, speed: [0.3, 0.9], size: [0.003, 0.008], lift: 0.3, spread: 1.0, puffs: 4 },
    shatter: {
      chips: 10,
      speed: [0.5, 1.8],
      size: [0.01, 0.032],
      lift: 0.2,
      spread: 1.2,
      puffs: 10,
    },
  };
  /** A plate of brittle ice broken off by a pick: how wide it is from its middle, in metres; how
   * fast it comes away from the face and up, in metres a second; how fast it tumbles over, in
   * radians a second; each between two bounds. */
  private static readonly PLATE: Readonly<
    Record<"size" | "away" | "up" | "tumble", readonly [number, number]>
  > = { size: [0.085, 0.11], away: [0.3, 0.9], up: [0, 0.4], tumble: [4, 9] };
  /** How fast a piece falls, in metres a second each second, and how much of its speed it keeps
   * each second through the air: a chip, and a plate, heavier for its size. */
  private static readonly GRAVITY = 9.8;
  private static readonly DRAG = { chip: 0.4, plate: 0.85 };
  /** How long a piece may fly before it's gone, if it never comes down on anything; how long it
   * lies where it came down; and how long it takes to shrink away at the end of either, in
   * seconds. */
  private static readonly FLIES = 3;
  private static readonly LIES = 240;
  private static readonly SHRINKS = { flying: 0.3, lain: 2 };
  /** A piece coming down: faster than this, in metres a second, it bounces, at most so many
   * times, keeping this much of its speed up and along, and of its spin; off the face it came
   * from, it keeps this much of its speed back out. */
  private static readonly BOUNCE = { fast: 0.9, most: 2, up: 0.3, along: 0.5, off: 0.3 };
  /** Where the ground under a face is looked for: how far out from the face, how far up from
   * where the pick went in and how far down at most, in metres. */
  private static readonly FALL = { out: 0.3, up: 0.05, far: 40 };
  /** How far over the ground a piece lies, so it never sinks into it, in metres. */
  private static readonly LYING = 0.002;
  /** A puff of powder: how fast it goes out, how wide it is at its start, and how long it lives,
   * each between two bounds. */
  private static readonly PUFF: Readonly<
    Record<"speed" | "size" | "life", readonly [number, number]>
  > = { speed: [0.15, 0.55], size: [0.025, 0.06], life: [0.7, 1.4] };
  /** A flake of ice turned over to lie on the face it broke along, which is its flat side. */
  private static readonly FACE_DOWN = new Quaternion().setFromUnitVectors(
    new Vector3(0, 0, 1),
    new Vector3(0, -1, 0),
  );
  private static readonly DOWN = new Vector3(0, -1, 0);
  private static readonly UP = new Vector3(0, 1, 0);

  private static readonly MARK_VERTEX = /* glsl */ `
    in vec2 aCell; in float aBorn; in float aDeep;
    uniform float uNow;
    out vec2 vUv; out vec2 vCell; out vec3 vPoint; out vec3 vAcross; out vec3 vUp; out vec3 vNormal;
    out float vAge; out float vDeep;
    void main() {
      mat3 turned = mat3(modelMatrix) * mat3(instanceMatrix);
      vec4 point = modelMatrix * instanceMatrix * vec4(position, 1.0);
      vAcross = turned * vec3(1.0, 0.0, 0.0);
      vUp = turned * vec3(0.0, 1.0, 0.0);
      vNormal = turned * vec3(0.0, 0.0, 1.0);
      vPoint = point.xyz;
      vUv = uv;
      vCell = aCell;
      vAge = uNow - aBorn;
      vDeep = aDeep;
      gl_Position = projectionMatrix * viewMatrix * point;
    }
  `;

  private static readonly MARK_FRAGMENT = /* glsl */ `
    precision highp float;
    uniform sampler2D uCraters;
    in vec2 vUv; in vec2 vCell; in vec3 vPoint; in vec3 vAcross; in vec3 vUp; in vec3 vNormal;
    in float vAge; in float vDeep;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    const vec2 CELLS = vec2(${IceStrikes.CELLS.across.toFixed(1)}, ${IceStrikes.CELLS.up.toFixed(1)});
    const int STEPS = ${IceStrikes.STEPS.march};
    const int HALVINGS = ${IceStrikes.STEPS.halvings};
    /** The mark's relief at a point of its own cell, 0 to 1 across it and up it, read at level of
     * detail \`lod\`: how deep, how white, the cracks, and how far out from where it was struck. */
    vec4 craterAt(vec2 uv, float lod) {
      return textureLod(uCraters, (vCell + clamp(uv, 0.004, 0.996)) / CELLS, lod);
    }
    void main() {
      vec3 across = normalize(vAcross);
      vec3 up = normalize(vUp);
      vec3 normal = normalize(vNormal);
      vec3 toEye = normalize(cameraPosition - vPoint);
      // The level the cell is read at, by how many of its texels a pixel covers, once for every
      // read, out of any branch.
      vec2 texels = vec2(textureSize(uCraters, 0)) / CELLS;
      vec2 dx = dFdx(vUv * texels);
      vec2 dy = dFdy(vUv * texels);
      float lod = max(0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 1e-8)), 0.0);
      vec4 top = craterAt(vUv, lod);
      // The cracks grow out from where it was struck; the hole and the crushed ice are there at
      // once.
      float grown = clamp(vAge / ${IceStrikes.GROW.toFixed(3)}, 0.0, 1.0) * 1.05;
      float fade = 1.0 - smoothstep(${(IceStrikes.LIFE.stays - IceStrikes.LIFE.fades).toFixed(1)},
        ${IceStrikes.LIFE.stays.toFixed(1)}, vAge);
      float cracked = top.b * (1.0 - smoothstep(grown - 0.06, grown, top.a));
      float alpha = max(max(smoothstep(0.0, 0.04, top.r), min(top.g * 1.15, 1.0)), cracked * 0.85) * fade;
      if (alpha < 0.01) {
        discard;
      }
      // Down into the hole along the eye's ray, step by step, to where it meets the relief, and
      // the last step halved a few times to where it crossed it.
      vec3 seen = vec3(dot(-toEye, across), dot(-toEye, up), dot(-toEye, normal));
      vec2 uv = vUv;
      float depth = top.r;
      if (top.r > 0.004) {
        vec2 shift = seen.xy / max(-seen.z, 0.25) * vDeep / float(STEPS);
        float layer = 0.0;
        float surface = top.r;
        vec2 last = uv;
        float lastLayer = 0.0;
        for (int k = 0; k < STEPS; k++) {
          if (layer >= surface) {
            break;
          }
          last = uv;
          lastLayer = layer;
          layer += 1.0 / float(STEPS);
          uv += shift;
          surface = craterAt(uv, lod).r;
        }
        for (int k = 0; k < HALVINGS; k++) {
          vec2 middle = (last + uv) * 0.5;
          float middleLayer = (lastLayer + layer) * 0.5;
          if (craterAt(middle, lod).r > middleLayer) {
            last = middle;
            lastLayer = middleLayer;
          } else {
            uv = middle;
            layer = middleLayer;
          }
        }
        uv = (last + uv) * 0.5;
        depth = (lastLayer + layer) * 0.5;
      }
      // The relief's own slope there, a texel each way, as the light falls on it.
      vec2 texel = exp2(lod) / texels;
      float slopeX = craterAt(uv + vec2(texel.x, 0.0), lod).r - craterAt(uv - vec2(texel.x, 0.0), lod).r;
      float slopeY = craterAt(uv + vec2(0.0, texel.y), lod).r - craterAt(uv - vec2(0.0, texel.y), lod).r;
      vec3 bent = normalize(vec3(slopeX / (2.0 * texel.x), slopeY / (2.0 * texel.y), 0.0) * vDeep
        + vec3(0.0, 0.0, 1.0));
      vec3 facing = normalize(across * bent.x + up * bent.y + normal * bent.z);
      vec4 mark = craterAt(uv, lod);
      float crack = mark.b * (1.0 - smoothstep(grown - 0.06, grown, mark.a));
      // Down a slot the crushed ice is out of the light: dark, not white.
      float white = mark.g * (1.0 - 0.7 * smoothstep(0.45, 0.9, depth));
      // A fresh break in glacier ice is clear and glassy, bluer the deeper into it; crushed and
      // fractured ice is white, and so is a crack, its faces mirrors inside the ice.
      vec3 colour = mix(vec3(0.24, 0.5, 0.66), vec3(0.95, 0.97, 0.99), white);
      colour = mix(colour, vec3(0.05, 0.22, 0.34), smoothstep(0.3, 1.0, depth) * (1.0 - 0.6 * white));
      colour = mix(colour, vec3(0.92, 0.96, 0.99), crack * 0.8);
      float lit = sunlit(vPoint, normal);
      // Down in the hole less of the sky reaches it, and the sun only from straight over it.
      float open = 1.0 - 0.7 * depth;
      float overHole = mix(1.0, smoothstep(0.3, 0.9, dot(normal, uSunDir)), smoothstep(0.15, 0.7, depth));
      // The sky and the snow's light come in through the hole's mouth: less of it the deeper,
      // more onto the walls that face up out of it than those that face down into it. Crushed
      // ice scatters back more of it than the weathered face round it.
      float skyward = dot(facing, up) - dot(normal, up) * bent.z;
      vec3 ambient = mix(uBounceColor, uSkyColor, normal.y * 0.5 + 0.5) * open
        * (1.0 + 0.45 * skyward) * mix(0.8, 1.35, white);
      float diffuse = max(dot(facing, uSunDir), 0.0) * lit * overHole;
      vec3 toLamp;
      vec3 lamp = lamplight(vPoint, facing, toLamp);
      // Glassy ice shines tight and bright; crushed ice, dull and wide.
      float gloss = mix(80.0, 14.0, white);
      float sheen = mix(0.85, 0.12, white);
      float shine = pow(max(dot(facing, normalize(toEye + uSunDir)), 0.0), gloss) * sheen * lit * overHole;
      float lampShine = pow(max(dot(facing, normalize(toEye + toLamp)), 0.0), gloss) * sheen;
      float edge = pow(1.0 - max(dot(facing, toEye), 0.0), 5.0);
      vec3 shaded = colour * (ambient + uSunColor * diffuse + lamp)
        + uSunColor * shine + lamp * lampShine
        + skyIn(reflect(-toEye, facing), lit) * (0.04 + 0.96 * edge) * sheen * 0.5 * open;
      // The light that has gone into the ice comes back out of it blue-green.
      shaded += vec3(0.05, 0.29, 0.36) * (uSkyColor + uBounceColor + uSunColor * 0.25)
        * (1.0 - white) * 0.22 * open;
      fragment = vec4(toScreen(throughAir(shaded, vPoint)), alpha);
    }
  `;

  private static readonly PUFF_VERTEX = /* glsl */ `
    in vec3 aSpeed; in float aBorn; in float aLife; in float aSize;
    uniform float uNow; uniform float uPixels;
    out float vAlpha; out vec3 vPoint;
    void main() {
      float age = uNow - aBorn;
      float share = age / aLife;
      bool alive = share >= 0.0 && share < 1.0;
      // Slowed by the air, settling.
      vec3 point = position + aSpeed * (1.0 - exp(-3.0 * age)) / 3.0 - vec3(0.0, 0.18 * age * age, 0.0);
      vec4 world = modelMatrix * vec4(point, 1.0);
      vPoint = world.xyz;
      vec4 seen = viewMatrix * world;
      float size = aSize * (0.6 + 1.8 * sqrt(clamp(share, 0.0, 1.0)));
      gl_PointSize = alive ? uPixels * size / max(-seen.z, 0.05) : 0.0;
      vAlpha = alive ? 0.5 * (1.0 - share) * smoothstep(0.0, 0.06, share) : 0.0;
      gl_Position = projectionMatrix * seen;
    }
  `;

  private static readonly PUFF_FRAGMENT = /* glsl */ `
    precision highp float;
    in float vAlpha; in vec3 vPoint;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    void main() {
      float far = length(gl_PointCoord - 0.5) * 2.0;
      float alpha = vAlpha * (1.0 - smoothstep(0.2, 1.0, far));
      if (alpha < 0.004) {
        discard;
      }
      // Fine ice in the air, lit by the sky and the sun through it, and the headlamp.
      vec3 toLamp;
      vec3 light = uSkyColor + uSunColor * 0.55 * sunlit(vPoint, uSunDir)
        + lamplight(vPoint, normalize(uLampPos - vPoint), toLamp);
      fragment = vec4(toScreen(throughAir(vec3(0.9, 0.94, 0.98) * light, vPoint)), alpha);
    }
  `;

  readonly group = new Group();
  private readonly picks: MarkPool;
  private readonly kicks: MarkPool;
  private readonly chipMesh: InstancedMesh;
  private readonly chips: readonly Piece[];
  private readonly plateMesh: InstancedMesh;
  private readonly plates: readonly Piece[];
  private readonly puffs: Points;
  /** The strikes' own clock, which the marks' cracks grow by and the powder drifts by, in
   * seconds; and how many pixels a metre is, a metre from the eyes. */
  private readonly clock = { value: 0 };
  private readonly pixels = { value: 800 };
  private readonly falls: ((fall: IceFall) => void)[] = [];
  private nextChip = 0;
  private nextPlate = 0;
  private nextPuff = 0;
  private picksOn = 0;
  private kicksOn = 0;
  private now = 0;
  /** A seeded generator of the strikes' own chance: the same strikes mark the same. */
  private seed = 0x2f6e2b1;
  private readonly ray = new Raycaster();
  private readonly found = new Vector3();
  private readonly normal = new Vector3();
  /** The way the blade cut the ice, along its flat, on the face. */
  private readonly cut = new Vector3();
  private readonly along = new Vector3();
  private readonly start = new Vector3();
  private readonly up = new Vector3();
  private readonly aside = new Vector3();
  private readonly matrix = new Matrix4();
  private readonly basis = new Matrix4();
  private readonly turn = new Quaternion();
  private readonly scale = new Vector3();
  private readonly way = new Vector3();
  private readonly drift = new Vector3();

  /** Marks drawn from the baked `craters` (`TextureBaker.CRATERS`), lit by `light`, laid on the
   * meshes of `ice`, where the chips land too; chips and plates drawn in `chipMaterial`, which
   * takes a point's colour with its mesh; `kick` jolts the player's eyes at their own strikes. */
  constructor(
    light: SceneLight,
    craters: Texture,
    private readonly ice: Object3D,
    chipMaterial: Material,
    private readonly kick: StrikeKick | null = null,
  ) {
    const marks = new ShaderMaterial({
      glslVersion: GLSL3,
      transparent: true,
      depthWrite: false,
      polygonOffset: true,
      polygonOffsetFactor: -2,
      polygonOffsetUnits: -4,
      uniforms: { ...light.uniforms, uCraters: { value: craters }, uNow: this.clock },
      vertexShader: IceStrikes.MARK_VERTEX,
      fragmentShader: IceStrikes.MARK_FRAGMENT,
    });
    this.picks = new MarkPool(IceStrikes.MARKS.picks, marks, "picks");
    this.kicks = new MarkPool(IceStrikes.MARKS.kicks, marks, "kicks");

    const chip = new Solid();
    IceStrikes.flake(chip, { corners: 7, long: 0.75, dome: 0.3, edge: 0.08 }, 7);
    this.chipMesh = IceStrikes.pieces(chip.build(), chipMaterial, IceStrikes.CHIPS, "chips");
    this.chips = IceStrikes.pool(IceStrikes.CHIPS);
    const plate = new Solid();
    IceStrikes.flake(plate, { corners: 11, long: 0.8, dome: 0.24, edge: 0.14 }, 3);
    this.plateMesh = IceStrikes.pieces(plate.build(), chipMaterial, IceStrikes.PLATES, "plates");
    this.plates = IceStrikes.pool(IceStrikes.PLATES);

    const puffs = new BufferGeometry();
    const count = IceStrikes.PUFFS;
    puffs.setAttribute("position", new BufferAttribute(new Float32Array(count * 3), 3));
    puffs.setAttribute("aSpeed", new BufferAttribute(new Float32Array(count * 3), 3));
    puffs.setAttribute("aBorn", new BufferAttribute(new Float32Array(count).fill(-1e6), 1));
    puffs.setAttribute("aLife", new BufferAttribute(new Float32Array(count).fill(1), 1));
    puffs.setAttribute("aSize", new BufferAttribute(new Float32Array(count), 1));
    const puffMaterial = new ShaderMaterial({
      glslVersion: GLSL3,
      transparent: true,
      depthWrite: false,
      uniforms: { ...light.uniforms, uNow: this.clock, uPixels: this.pixels },
      vertexShader: IceStrikes.PUFF_VERTEX,
      fragmentShader: IceStrikes.PUFF_FRAGMENT,
    });
    this.puffs = new Points(puffs, puffMaterial);
    this.puffs.name = "puffs";
    this.puffs.frustumCulled = false;
    // Seen, but throwing no shadow: the sky's layer.
    for (const drawn of [
      this.picks.mesh,
      this.kicks.mesh,
      this.chipMesh,
      this.plateMesh,
      this.puffs,
    ]) {
      drawn.layers.set(SunShadows.SKY);
      this.group.add(drawn);
    }
  }

  /** How many picks' marks are on the ice. */
  get count(): number {
    return this.picksOn;
  }

  /** How many boots' marks are on the ice. */
  get kicked(): number {
    return this.kicksOn;
  }

  /** Has `heard` told of every plate of ice that shatters where it lands from now on. */
  whenFallen(heard: (fall: IceFall) => void): void {
    this.falls.push(heard);
  }

  /** A pick struck the ice along `blade`: a crater where its blade went in, or the bowl of a
   * plate broken off where it bit poorly and the plate coming away; chips and powder off it; and
   * a jolt of the eyes if it's the player's. */
  struck(blade: Blade, poor: boolean, own: boolean): void {
    const { found, normal, cut } = this;
    this.surface(blade);
    this.mark(poor ? "poor" : "sound", found, normal, cut);
    const ground = this.groundUnder(found, normal);
    this.burst(found, normal, poor ? IceStrikes.BURSTS.poor : IceStrikes.BURSTS.sound, ground);
    if (poor) {
      this.plate(found, normal, ground, own);
    }
    if (own) {
      this.kick?.strike(poor);
    }
  }

  /** A pick pulled out of the ice along `blade`: a few crumbs off its mark. */
  pulled(blade: Blade): void {
    const { found, normal } = this;
    this.surface(blade);
    this.burst(found, normal, IceStrikes.BURSTS.pulled, this.groundUnder(found, normal));
  }

  /** A boot's front points kicked into the ice (#372): the middle of its sole at `sole`, the
   * boot pointing `heading` about the vertical, as a climber's heading has it, 0 up the valley.
   * Two slots on the ice ahead of its toe, upright, where they went in, and a few crumbs off
   * them; nothing where there's no ice there. */
  kickedIn(sole: Vector3, heading: number): void {
    const { KICK } = IceStrikes;
    const { found, normal, cut } = this;
    const ahead = this.along.set(-Math.sin(heading), 0, -Math.cos(heading));
    this.start.copy(sole).addScaledVector(ahead, -KICK.back);
    this.start.y += KICK.up;
    this.ray.set(this.start, ahead);
    this.ray.far = KICK.back + KICK.reach;
    const hit = this.ray.intersectObject(this.ice, true)[0];
    if (hit?.face === undefined || hit.face === null) {
      return;
    }
    found.copy(hit.point);
    normal.copy(hit.face.normal).transformDirection(hit.object.matrixWorld);
    if (normal.dot(ahead) > 0) {
      normal.negate();
    }
    // The slots up and down the face, or along the boot on ice that lies back.
    cut.copy(IceStrikes.UP).addScaledVector(normal, -normal.y);
    if (cut.lengthSq() < 1e-4) {
      cut.copy(ahead).addScaledVector(normal, -normal.dot(ahead));
    }
    cut.normalize();
    this.mark("kick", found, normal, cut);
    this.burst(found, normal, IceStrikes.BURSTS.kick, Number.NEGATIVE_INFINITY);
  }

  /** A frame, `seconds` after the last: the chips and plates flown on, fallen and come down, the
   * powder drifted, the cracks grown; `pixels` is how many pixels a metre is a metre away, for
   * the powder's size. */
  update(seconds: number, pixels: number): void {
    this.now += seconds;
    this.clock.value = this.now;
    this.pixels.value = pixels;
    this.fly(this.chips, this.chipMesh, seconds, IceStrikes.DRAG.chip, false);
    this.fly(this.plates, this.plateMesh, seconds, IceStrikes.DRAG.plate, true);
    this.picksOn = this.picks.on(this.now, IceStrikes.LIFE.stays);
    this.kicksOn = this.kicks.on(this.now, IceStrikes.LIFE.stays);
  }

  /** Each of `pieces` `seconds` on, as `mesh` draws them: flying, fallen onto the ground, lying
   * there or shrinking away; a plate, `shatters`, breaks up where it comes down. */
  private fly(
    pieces: readonly Piece[],
    mesh: InstancedMesh,
    seconds: number,
    drag: number,
    shatters: boolean,
  ): void {
    const kept = Math.pow(drag, seconds);
    const { SHRINKS } = IceStrikes;
    let moved = false;
    for (const [index, piece] of pieces.entries()) {
      if (piece.age >= piece.life) {
        continue;
      }
      piece.age += seconds;
      if (piece.lain) {
        // Lying where it came down, as drawn there, until it shrinks away.
        if (piece.life - piece.age > SHRINKS.lain + seconds) {
          continue;
        }
      } else if (this.fall(piece, seconds, kept) && shatters) {
        this.shatter(piece);
        piece.age = piece.life;
      }
      const shrinks = piece.lain ? SHRINKS.lain : SHRINKS.flying;
      const left = Math.min(Math.max((piece.life - piece.age) / shrinks, 0), 1);
      this.scale.copy(piece.shape).multiplyScalar(piece.age < piece.life ? piece.size * left : 0);
      mesh.setMatrixAt(index, this.matrix.compose(piece.at, piece.turn, this.scale));
      moved = true;
    }
    if (moved) {
      mesh.instanceMatrix.needsUpdate = true;
    }
  }

  /** A piece flying `seconds` on: slowed by the air (keeping `kept` of its speed), pulled down,
   * turned as it spins, kept out of the face it came off, and onto the ground under it, where
   * it bounces if it came down fast, else lies flat, its broken side down, turned its own way.
   * Whether it came down onto the ground. */
  private fall(piece: Piece, seconds: number, kept: number): boolean {
    const { BOUNCE } = IceStrikes;
    const { at, speed } = piece;
    speed.multiplyScalar(kept);
    speed.y -= IceStrikes.GRAVITY * seconds;
    at.addScaledVector(speed, seconds);
    const spin = piece.spin.length();
    if (spin > 1e-6) {
      this.turn.setFromAxisAngle(this.way.copy(piece.spin).divideScalar(spin), spin * seconds);
      piece.turn.premultiply(this.turn);
    }
    const into = this.way.copy(at).sub(piece.face).dot(piece.out);
    if (into < 0) {
      at.addScaledVector(piece.out, -into);
      const back = speed.dot(piece.out);
      if (back < 0) {
        speed.addScaledVector(piece.out, -back * (1 + BOUNCE.off));
      }
    }
    if (at.y > piece.ground) {
      return false;
    }
    at.y = piece.ground + IceStrikes.LYING;
    if (-speed.y > BOUNCE.fast && piece.bounces < BOUNCE.most) {
      speed.set(speed.x * BOUNCE.along, -speed.y * BOUNCE.up, speed.z * BOUNCE.along);
      piece.spin.multiplyScalar(BOUNCE.along);
      piece.bounces += 1;
      return true;
    }
    piece.lain = true;
    piece.turn
      .setFromAxisAngle(IceStrikes.UP, 2 * Math.PI * this.chance())
      .multiply(IceStrikes.FACE_DOWN);
    piece.age = 0;
    piece.life = IceStrikes.LIES;
    return true;
  }

  /** A plate come down where it lands: broken into shards that fly up off the ground and come
   * down round it, a puff of powder, and told to those who hear it. */
  private shatter(plate: Piece): void {
    const { BURSTS, UP } = IceStrikes;
    this.burst(plate.at, UP, BURSTS.shatter, plate.ground, plate.face, plate.out);
    const fall: IceFall = { at: plate.at.clone(), size: plate.size * 2, own: plate.own };
    for (const heard of this.falls) {
      heard(fall);
    }
  }

  /** Where a blade went into the ice, found on its mesh: where the blade's line crosses it,
   * looked for from a way back along it, the face's own slope there, and the way the blade's flat
   * cut it, upwards; or the blade's point and straight back out along it, if the mesh isn't
   * found. Left in `found`, `normal` and `cut`. */
  private surface({ from, point, flat }: Blade): void {
    const { SEEK } = IceStrikes;
    const { along, found, normal, cut } = this;
    along.copy(point).sub(from);
    const reach = along.length();
    if (reach < 1e-6) {
      along.set(0, 0, -1);
    } else {
      along.divideScalar(reach);
    }
    this.ray.set(this.start.copy(from).addScaledVector(along, -SEEK.before), along);
    this.ray.far = SEEK.before + reach + SEEK.past;
    const hit = this.ray.intersectObject(this.ice, true)[0];
    if (hit?.face === undefined || hit.face === null) {
      found.copy(point);
      normal.copy(along).negate();
    } else {
      found.copy(hit.point);
      normal.copy(hit.face.normal).transformDirection(hit.object.matrixWorld);
      if (normal.dot(along) > 0) {
        normal.negate();
      }
    }
    // The blade's flat crosses the face along its cut; a blade lying flat on the ice, or none,
    // cut it upright.
    cut.crossVectors(flat, normal);
    if (cut.lengthSq() < 1e-4) {
      cut.set(0, 1, 0).addScaledVector(normal, -normal.y);
      if (cut.lengthSq() < 1e-4) {
        cut.set(0, 0, 1).addScaledVector(normal, -normal.z);
      }
    }
    cut.normalize();
    if (cut.y < 0) {
      cut.negate();
    }
  }

  /** How high the ground is that what's knocked off the ice at `at`, facing `normal`, falls
   * onto: found on the ground's mesh straight down from a little out from the face; none if
   * there's none there. */
  private groundUnder(at: Vector3, normal: Vector3): number {
    const { FALL } = IceStrikes;
    const out = this.drift.set(normal.x, 0, normal.z);
    const level = out.length();
    this.start.copy(at);
    if (level > 1e-3) {
      this.start.addScaledVector(out, FALL.out / level);
    }
    this.start.y += FALL.up;
    this.ray.set(this.start, IceStrikes.DOWN);
    this.ray.far = FALL.far;
    const hit = this.ray.intersectObject(this.ice, true)[0];
    return hit === undefined ? Number.NEGATIVE_INFINITY : hit.point.y;
  }

  /** A mark on the ice at `at`, facing `normal`: its slot along `cut`, the way the blade cut the
   * ice, turned a little its own way; a pick's mark one of the three drawn for how it bit, a
   * boot's one of the two. */
  private mark(kind: MarkKind, at: Vector3, normal: Vector3, cut: Vector3): void {
    const { up, aside } = this;
    const { CELLS } = IceStrikes;
    up.copy(cut).applyAxisAngle(normal, (this.chance() - 0.5) * 2 * IceStrikes.WANDER);
    aside.crossVectors(up, normal);
    const size = IceStrikes.MARK[kind] * (1 + (this.chance() * 2 - 1) * IceStrikes.MARK_SPREAD);
    this.basis.makeBasis(aside, up, normal);
    this.turn.setFromRotationMatrix(this.basis);
    this.matrix.compose(
      this.way.copy(at).addScaledVector(normal, IceStrikes.OVER),
      this.turn,
      this.scale.set(size, size, 1),
    );
    const deep = IceStrikes.DEPTH[kind] / size;
    if (kind === "kick") {
      this.kicks.lay(this.matrix, CELLS.picks, this.chance() < 0.5 ? 0 : 1, deep, this.now);
      return;
    }
    // Sound strikes the texture's upper row; poor ones its lower.
    const column = Math.min(Math.floor(this.chance() * CELLS.picks), CELLS.picks - 1);
    this.picks.lay(this.matrix, column, kind === "sound" ? 1 : 0, deep, this.now);
  }

  /** A plate of brittle ice broken off round where a pick went in at `at`, on a face facing
   * `normal`: lying in the face's bowl, turned its own way about it, coming away from the face,
   * tumbling over, to fall onto the ground `ground` high; not off ice that lies back, which a
   * plate stays on. */
  private plate(at: Vector3, normal: Vector3, ground: number, own: boolean): void {
    const { PLATE } = IceStrikes;
    if (normal.y > Math.SQRT1_2) {
      return;
    }
    const plate = this.plates[this.nextPlate];
    this.plateMesh.count = Math.max(this.plateMesh.count, this.nextPlate + 1);
    this.nextPlate = (this.nextPlate + 1) % IceStrikes.PLATES;
    if (plate === undefined) {
      return;
    }
    const { up, aside } = this;
    up.copy(IceStrikes.UP).addScaledVector(normal, -normal.y).normalize();
    up.applyAxisAngle(normal, 2 * Math.PI * this.chance());
    aside.crossVectors(up, normal);
    this.basis.makeBasis(aside, up, normal);
    plate.turn.setFromRotationMatrix(this.basis);
    plate.at.copy(at).addScaledVector(normal, IceStrikes.OVER * 2);
    plate.speed
      .copy(normal)
      .multiplyScalar(this.within(PLATE.away))
      .addScaledVector(IceStrikes.UP, this.within(PLATE.up));
    // Over and down, about its own width across the face, and a little every way.
    plate.spin
      .crossVectors(normal, IceStrikes.UP)
      .normalize()
      .multiplyScalar(-this.within(PLATE.tumble))
      .add(this.drift.set(this.chance() - 0.5, this.chance() - 0.5, this.chance() - 0.5));
    plate.face.copy(at);
    plate.out.copy(normal);
    plate.size = this.within(PLATE.size);
    plate.age = 0;
    plate.life = IceStrikes.FLIES * 2;
    plate.ground = ground;
    plate.lain = false;
    plate.bounces = 0;
    plate.own = own;
  }

  /** Chips and powder off the ice at `at`, flying out about `toward`, to come down on the ground
   * `ground` high; kept out of the face they came off, which `face` is a point of and `out` the
   * way out of, by default the one `toward` faces from `at`. */
  private burst(
    at: Vector3,
    toward: Vector3,
    burst: Burst,
    ground: number,
    face: Vector3 = at,
    out: Vector3 = toward,
  ): void {
    for (let made = 0; made < burst.chips; made += 1) {
      const chip = this.chips[this.nextChip];
      this.chipMesh.count = Math.max(this.chipMesh.count, this.nextChip + 1);
      this.nextChip = (this.nextChip + 1) % IceStrikes.CHIPS;
      if (chip === undefined) {
        continue;
      }
      chip.at.copy(at).addScaledVector(toward, 0.01);
      this.spray(toward, burst.spread, chip.speed).multiplyScalar(this.within(burst.speed));
      chip.speed.y += burst.lift;
      chip.turn.setFromAxisAngle(
        this.way.set(this.chance(), this.chance(), 0.5).normalize(),
        6 * this.chance(),
      );
      chip.spin
        .set(this.chance() - 0.5, this.chance() - 0.5, this.chance() - 0.5)
        .multiplyScalar(60);
      chip.face.copy(face);
      chip.out.copy(out);
      chip.shape.set(this.within(IceStrikes.CHIP_SHAPE), this.within(IceStrikes.CHIP_SHAPE), 1);
      chip.size = this.within(burst.size);
      chip.age = 0;
      chip.life = IceStrikes.FLIES;
      chip.ground = ground;
      chip.lain = false;
      chip.bounces = 0;
      chip.own = false;
    }
    const geometry = this.puffs.geometry;
    const position = geometry.getAttribute("position") as BufferAttribute;
    const speed = geometry.getAttribute("aSpeed") as BufferAttribute;
    const born = geometry.getAttribute("aBorn") as BufferAttribute;
    const life = geometry.getAttribute("aLife") as BufferAttribute;
    const size = geometry.getAttribute("aSize") as BufferAttribute;
    const { PUFF } = IceStrikes;
    for (let made = 0; made < burst.puffs; made += 1) {
      const puff = this.nextPuff;
      this.nextPuff = (puff + 1) % IceStrikes.PUFFS;
      const start = this.way.copy(at).addScaledVector(toward, 0.015);
      position.setXYZ(puff, start.x, start.y, start.z);
      const going = this.spray(toward, 1.4, this.drift).multiplyScalar(this.within(PUFF.speed));
      speed.setXYZ(puff, going.x, going.y, going.z);
      born.setX(puff, this.now);
      life.setX(puff, this.within(PUFF.life));
      size.setX(puff, this.within(PUFF.size));
    }
    for (const attribute of [position, speed, born, life, size]) {
      attribute.needsUpdate = true;
    }
  }

  /** A way out of the ice, `spread` radians about `normal` at most, a length of 1. */
  private spray(normal: Vector3, spread: number, into: Vector3): Vector3 {
    const { up, aside } = this;
    up.set(0, 1, 0).addScaledVector(normal, -normal.y);
    if (up.lengthSq() < 1e-4) {
      up.set(1, 0, 0);
    }
    up.normalize();
    aside.crossVectors(up, normal);
    const off = spread * Math.sqrt(this.chance());
    const round = 2 * Math.PI * this.chance();
    return into
      .copy(normal)
      .multiplyScalar(Math.cos(off))
      .addScaledVector(up, Math.sin(off) * Math.sin(round))
      .addScaledVector(aside, Math.sin(off) * Math.cos(round))
      .normalize();
  }

  private within([low, high]: readonly [number, number]): number {
    return low + (high - low) * this.chance();
  }

  /** The next of the strikes' own chances, 0 to 1 (a xorshift). */
  private chance(): number {
    let x = this.seed;
    x ^= x << 13;
    x ^= x >>> 17;
    x ^= x << 5;
    this.seed = x >>> 0;
    return this.seed / 4294967296;
  }

  /** Pieces of ice of one shape, `most` of them, drawn as one mesh named `name`, each out of
   * sight at no size until it's thrown. */
  private static pieces(
    shape: BufferGeometry,
    material: Material,
    most: number,
    name: string,
  ): InstancedMesh {
    const mesh = new InstancedMesh(shape, material, most);
    mesh.name = name;
    mesh.count = 0;
    mesh.frustumCulled = false;
    mesh.instanceMatrix.setUsage(DynamicDrawUsage);
    const none = new Matrix4().makeScale(0, 0, 0);
    for (let piece = 0; piece < most; piece += 1) {
      mesh.setMatrixAt(piece, none);
    }
    return mesh;
  }

  /** `most` pieces, none thrown yet. */
  private static pool(most: number): readonly Piece[] {
    return Array.from({ length: most }, () => ({
      at: new Vector3(),
      speed: new Vector3(),
      turn: new Quaternion(),
      spin: new Vector3(),
      face: new Vector3(),
      out: new Vector3(),
      shape: new Vector3(1, 1, 1),
      size: 0,
      age: 0,
      life: 0,
      ground: Number.NEGATIVE_INFINITY,
      lain: false,
      bounces: 0,
      own: false,
    }));
  }

  /**
   * A flake of ice as it spalls off a face, into `solid`: a ragged rim of `corners` points round
   * its middle, a unit out at most across it and `long` up it, each at its own distance (from
   * `seed`); flat on its front, which was the face's surface, white with weathering; domed
   * behind, `dome` deep in its middle, where it broke out of the ice, clear; and an edge `edge`
   * thick round it, white where it broke. Its front faces along `z`. Facets each lit flat, as a
   * shard of ice is.
   */
  private static flake(
    solid: Solid,
    shape: {
      readonly corners: number;
      readonly long: number;
      readonly dome: number;
      readonly edge: number;
    },
    seed: number,
  ): void {
    const { corners, long, dome, edge } = shape;
    const hash = (n: number): number => {
      const x = Math.sin(n * 127.1 + seed * 311.7) * 43758.5453;
      return x - Math.floor(x);
    };
    const rim = Array.from({ length: corners }, (_, k) => {
      const angle = (2 * Math.PI * (k + 0.35 * (hash(k) - 0.5))) / corners;
      const out = 0.45 + 0.55 * hash(k + 17);
      return { x: Math.cos(angle) * out, y: Math.sin(angle) * out * long };
    });
    const front: number[] = [];
    const back: number[] = [];
    const sides: number[] = [];
    const middle = { x: (hash(31) - 0.5) * 0.2, y: (hash(37) - 0.5) * 0.2 * long };
    const BEVEL = 0.92;
    for (let k = 0; k < corners; k += 1) {
      const a = rim[k];
      const b = rim[(k + 1) % corners];
      if (a === undefined || b === undefined) {
        continue;
      }
      front.push(0, 0, 0, a.x, a.y, 0, b.x, b.y, 0);
      back.push(
        middle.x,
        middle.y,
        -dome,
        b.x * BEVEL,
        b.y * BEVEL,
        -edge,
        a.x * BEVEL,
        a.y * BEVEL,
        -edge,
      );
      sides.push(
        a.x,
        a.y,
        0,
        a.x * BEVEL,
        a.y * BEVEL,
        -edge,
        b.x * BEVEL,
        b.y * BEVEL,
        -edge,
        a.x,
        a.y,
        0,
        b.x * BEVEL,
        b.y * BEVEL,
        -edge,
        b.x,
        b.y,
        0,
      );
    }
    for (const [points, colour] of [
      [front, 0xd4e6ef],
      [back, 0x9fd0e4],
      [sides, 0xe8f2f8],
    ] as const) {
      const geometry = new BufferGeometry();
      geometry.setAttribute("position", new Float32BufferAttribute(points, 3));
      geometry.computeVertexNormals();
      solid.piece(geometry, colour);
    }
  }
}

/** Marks on the ice of one kind, drawn as one mesh: so many at most, the oldest taken again for
 * a new one, so a mark allocates nothing. Each is a quad laid on the ice, with the cell of the
 * baked texture it's drawn from, when it was made and how deep it goes for its width. */
class MarkPool {
  readonly mesh: InstancedMesh;
  private readonly cells: InstancedBufferAttribute;
  private readonly born: InstancedBufferAttribute;
  private readonly deep: InstancedBufferAttribute;
  private next = 0;

  /** `most` marks at most, drawn in `material`, the mesh named `name`. */
  constructor(
    private readonly most: number,
    material: Material,
    name: string,
  ) {
    const plane = new PlaneGeometry(1, 1);
    this.cells = new InstancedBufferAttribute(new Float32Array(most * 2), 2);
    this.born = new InstancedBufferAttribute(new Float32Array(most).fill(-1e6), 1);
    this.deep = new InstancedBufferAttribute(new Float32Array(most), 1);
    plane.setAttribute("aCell", this.cells);
    plane.setAttribute("aBorn", this.born);
    plane.setAttribute("aDeep", this.deep);
    this.mesh = new InstancedMesh(plane, material, most);
    this.mesh.name = name;
    this.mesh.count = 0;
    this.mesh.frustumCulled = false;
    this.mesh.instanceMatrix.setUsage(DynamicDrawUsage);
  }

  /** A new mark, laid by `place`, drawn from the texture's cell `column` across and `row` up, as
   * deep at its deepest as `deep` of its width, made `now`. */
  lay(place: Matrix4, column: number, row: number, deep: number, now: number): void {
    const index = this.next;
    this.next = (index + 1) % this.most;
    this.mesh.count = Math.max(this.mesh.count, index + 1);
    this.mesh.setMatrixAt(index, place);
    this.mesh.instanceMatrix.needsUpdate = true;
    this.cells.setXY(index, column, row);
    this.born.setX(index, now);
    this.deep.setX(index, deep);
    for (const attribute of [this.cells, this.born, this.deep]) {
      attribute.needsUpdate = true;
    }
  }

  /** How many marks are on the ice `now`: made less than `stays` seconds before. */
  on(now: number, stays: number): number {
    let live = 0;
    for (let mark = 0; mark < this.mesh.count; mark += 1) {
      if (now - this.born.getX(mark) < stays) {
        live += 1;
      }
    }
    return live;
  }
}

/**
 * The jolt a pick of the player's own gives their eyes as it strikes the ice (#344, #372): the
 * head nods towards the ice and back, tips a little to the side of the hand that swung, and is
 * thrown a centimetre or so at the ice with the blow, a little more on brittle ice that
 * shatters, over a few tenths of a second, so the strike is felt as much as seen. Radians, to
 * add to the camera's own turn, and metres, to move it along the way it looks. With motion
 * reduced (`prefers-reduced-motion`), the eyes stay still. Pure, for the tests.
 */
export class StrikeKick {
  /** How far the head nods, and tips, at a sound strike, in radians; how far it's thrown at the
   * ice, in metres; how many times a second it swings back and forth, and how fast that dies
   * away; how much harder a poor strike jolts. */
  private static readonly NOD = 0.028;
  private static readonly TIP = 0.01;
  private static readonly PUSH = 0.012;
  private static readonly HZ = 7;
  private static readonly DIES = 0.075;
  private static readonly POOR = 1.5;
  /** How long after a strike its jolt is over, and how long the blow takes to land, in seconds. */
  private static readonly OVER = 0.45;
  private static readonly LANDS = 0.015;

  private age = Infinity;
  private strength = 0;
  private side = 1;

  /** `still`: whether motion is reduced, so a strike jolts nothing. */
  constructor(private readonly still = false) {}

  /** A strike, poor or sound. */
  strike(poor: boolean): void {
    this.age = 0;
    this.strength = this.still ? 0 : poor ? StrikeKick.POOR : 1;
    this.side = -this.side;
  }

  /** `seconds` on. */
  advance(seconds: number): void {
    this.age += seconds;
  }

  /** How far the eyes are nodded now, up positive. */
  get pitch(): number {
    return -StrikeKick.NOD * this.shake();
  }

  /** How far the eyes are tipped now, about the way they look. */
  get roll(): number {
    return StrikeKick.TIP * this.side * this.shake();
  }

  /** How far the eyes are thrown along the way they look now, in metres. */
  get push(): number {
    const { age } = this;
    if (age >= StrikeKick.OVER) {
      return 0;
    }
    const landed = Math.min(age / StrikeKick.LANDS, 1);
    return StrikeKick.PUSH * this.strength * landed * Math.exp(-age / StrikeKick.DIES);
  }

  /** The jolt's swing now, a share of its most. */
  private shake(): number {
    const { age } = this;
    if (age >= StrikeKick.OVER) {
      return 0;
    }
    return (
      this.strength * Math.exp(-age / StrikeKick.DIES) * Math.sin(2 * Math.PI * StrikeKick.HZ * age)
    );
  }
}
