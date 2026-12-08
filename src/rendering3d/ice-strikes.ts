import {
  BufferAttribute,
  BufferGeometry,
  DynamicDrawUsage,
  GLSL3,
  Group,
  InstancedBufferAttribute,
  InstancedMesh,
  Matrix4,
  OctahedronGeometry,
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

/** A chip of ice in the air: where it is and how fast it goes, in the world, how it spins, how
 * big it is and how long it lives, in metres and seconds. */
interface Chip {
  readonly at: Vector3;
  readonly speed: Vector3;
  readonly turn: Quaternion;
  readonly spin: Vector3;
  size: number;
  age: number;
  life: number;
}

/** How a burst of chips flies off the ice: how many, how fast, how big and how long they live,
 * each between two bounds, how far they spread from straight out of the ice, in radians; and how
 * many puffs of powder go with them. */
interface Burst {
  readonly chips: number;
  readonly speed: readonly [number, number];
  readonly size: readonly [number, number];
  readonly life: readonly [number, number];
  readonly spread: number;
  readonly puffs: number;
}

/**
 * What a pick does to a face of ice in the 3D picture (#344): where it strikes, the scar it
 * leaves, the slot its blade cut with the ice crushed white round it and the cracks running out
 * from it, grown out in a tenth of a second (`TextureBaker.SCARS`); a spray of chips that spin
 * and fall, and a puff of powder that drifts and thins. Brittle ice, where a pick bites poorly,
 * breaks off in a plate: a bigger scar, the plate's rim cracked round it, and more chips, bigger.
 * A pick pulled out knocks a few crumbs off. Each scar lies on the ice where the pick's blade
 * went in, found on the ground's mesh along the blade's own line, so it sits on whatever facet
 * the face has there, its slot along the blade's flat as the blade cut it, into a face or down
 * into the ground over its lip; it stays a couple of minutes and fades. Pools of so many, the
 * oldest taken again, so a strike allocates nothing; the player's own strikes also jolt their
 * eyes (`StrikeKick`).
 */
export class IceStrikes implements StrikeSink {
  /** How many scars, chips and puffs of powder there are at most. */
  private static readonly SCARS = 32;
  private static readonly CHIPS = 96;
  private static readonly PUFFS = 128;
  /** How wide a scar is where a pick bit soundly, and poorly, in metres. */
  private static readonly SCAR = { sound: 0.12, poor: 0.24 };
  /** How long a scar stays, and how long of that it takes to fade, in seconds. */
  private static readonly LIFE = { stays: 150, fades: 30 };
  /** How long a scar's cracks take to grow out to their ends, in seconds. */
  private static readonly GROW = 0.09;
  /** How far over the ice a scar is drawn, so it never sinks into it, in metres. */
  private static readonly OVER = 0.003;
  /** How far back along the blade from the point of it out of the ice the ice is looked for, and
   * how far past its point. */
  private static readonly SEEK = { before: 0.35, past: 0.35 };
  /** How far a scar is turned its own way about the blade's cut, at most, in radians. */
  private static readonly WANDER = 0.06;
  private static readonly BURSTS: Readonly<Record<"sound" | "poor" | "pulled", Burst>> = {
    sound: {
      chips: 10,
      speed: [0.8, 2.3],
      size: [0.005, 0.013],
      life: [0.5, 0.9],
      spread: 0.9,
      puffs: 12,
    },
    poor: {
      chips: 18,
      speed: [0.5, 1.7],
      size: [0.012, 0.034],
      life: [0.6, 1.1],
      spread: 1.2,
      puffs: 20,
    },
    pulled: {
      chips: 4,
      speed: [0.3, 0.9],
      size: [0.004, 0.01],
      life: [0.4, 0.7],
      spread: 1.0,
      puffs: 6,
    },
  };
  /** How fast a chip falls, in metres a second each second, and how much of its speed it keeps
   * each second through the air. */
  private static readonly GRAVITY = 9.8;
  private static readonly DRAG = 0.4;
  /** A puff of powder: how fast it goes out, how wide it is at its start, and how long it lives,
   * each between two bounds. */
  private static readonly PUFF: Readonly<
    Record<"speed" | "size" | "life", readonly [number, number]>
  > = { speed: [0.15, 0.55], size: [0.025, 0.06], life: [0.7, 1.4] };

  private static readonly SCAR_VERTEX = /* glsl */ `
    in vec2 aCell; in float aBorn;
    uniform float uNow;
    out vec2 vUv; out vec3 vPoint; out vec3 vNormal; out float vAge;
    void main() {
      vec4 point = modelMatrix * instanceMatrix * vec4(position, 1.0);
      vNormal = normalize(mat3(modelMatrix) * mat3(instanceMatrix) * vec3(0.0, 0.0, 1.0));
      vPoint = point.xyz;
      vUv = (aCell + uv) * 0.5;
      vAge = uNow - aBorn;
      gl_Position = projectionMatrix * viewMatrix * point;
    }
  `;

  private static readonly SCAR_FRAGMENT = /* glsl */ `
    precision highp float;
    uniform sampler2D uScars; uniform float uNow;
    in vec2 vUv; in vec3 vPoint; in vec3 vNormal; in float vAge;
    out highp vec4 fragment;
    ${SceneLight.GLSL}
    void main() {
      vec4 scar = texture(uScars, vUv);
      // The cracks grow out from the slot; the crushed ice is there at once.
      float grown = clamp(vAge / ${IceStrikes.GROW.toFixed(3)}, 0.0, 1.0) * 1.02;
      float crack = scar.r * (1.0 - smoothstep(grown - 0.05, grown, scar.b));
      float crushed = scar.g * smoothstep(0.0, 0.03, vAge);
      float dark = scar.a * (scar.b < 0.25 ? 1.0 : 1.0 - smoothstep(grown - 0.05, grown, scar.b));
      float fade = 1.0 - smoothstep(${(IceStrikes.LIFE.stays - IceStrikes.LIFE.fades).toFixed(1)},
        ${IceStrikes.LIFE.stays.toFixed(1)}, vAge);
      float alpha = max(max(crack * 0.85, crushed * 0.8), dark * 0.85) * fade;
      if (alpha < 0.01) {
        discard;
      }
      vec3 normal = normalize(vNormal);
      float lit = sunlit(vPoint, normal);
      vec3 toLamp;
      vec3 light = mix(uBounceColor, uSkyColor, normal.y * 0.5 + 0.5)
        + uSunColor * max(dot(normal, uSunDir), 0.0) * lit + lamplight(vPoint, normal, toLamp);
      // Crushed and cracked ice is white, where the face is clear; the slot and a crack's
      // shadowed side, dark.
      vec3 white = vec3(0.88, 0.93, 0.98) * (1.0 + 0.25 * crack);
      vec3 shadow = vec3(0.05, 0.09, 0.13);
      float darkShare = clamp(dark / max(alpha, 1e-3), 0.0, 1.0) * (1.0 - crack * 0.7);
      vec3 colour = mix(white, shadow, darkShare) * light;
      fragment = vec4(toScreen(throughAir(colour, vPoint)), alpha);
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
  private readonly scars: InstancedMesh;
  private readonly cells: InstancedBufferAttribute;
  private readonly scarBorn: InstancedBufferAttribute;
  private readonly chipMesh: InstancedMesh;
  private readonly chips: readonly Chip[];
  private readonly puffs: Points;
  private readonly puffMaterial: ShaderMaterial;
  private readonly scarMaterial: ShaderMaterial;
  /** The strikes' own clock, which the scars' cracks grow by and the powder drifts by, in
   * seconds; and how many pixels a metre is, a metre from the eyes. */
  private readonly clock = { value: 0 };
  private readonly pixels = { value: 800 };
  private nextScar = 0;
  private nextChip = 0;
  private nextPuff = 0;
  private scarCount = 0;
  private now = 0;
  /** A seeded generator of the strikes' own chance: the same strikes scar the same. */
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

  /** Scars drawn from the baked `scars` (`TextureBaker.SCARS`), lit by `light`, laid on the
   * meshes of `ice`; chips drawn in `chipMaterial`, which takes a point's colour with its mesh;
   * `kick` jolts the player's eyes at their own strikes. */
  constructor(
    light: SceneLight,
    scars: Texture,
    private readonly ice: Object3D,
    chipMaterial: Material,
    private readonly kick: StrikeKick | null = null,
  ) {
    this.scarMaterial = new ShaderMaterial({
      glslVersion: GLSL3,
      transparent: true,
      depthWrite: false,
      polygonOffset: true,
      polygonOffsetFactor: -2,
      polygonOffsetUnits: -4,
      uniforms: { ...light.uniforms, uScars: { value: scars }, uNow: this.clock },
      vertexShader: IceStrikes.SCAR_VERTEX,
      fragmentShader: IceStrikes.SCAR_FRAGMENT,
    });
    const plane = new PlaneGeometry(1, 1);
    this.cells = new InstancedBufferAttribute(new Float32Array(IceStrikes.SCARS * 2), 2);
    this.scarBorn = new InstancedBufferAttribute(new Float32Array(IceStrikes.SCARS).fill(-1e6), 1);
    plane.setAttribute("aCell", this.cells);
    plane.setAttribute("aBorn", this.scarBorn);
    this.scars = new InstancedMesh(plane, this.scarMaterial, IceStrikes.SCARS);
    this.scars.count = 0;
    this.scars.frustumCulled = false;
    this.scars.instanceMatrix.setUsage(DynamicDrawUsage);

    const shard = new Solid()
      .piece(new OctahedronGeometry(1, 0), 0xdcebf5, { size: [1, 0.32, 0.72] })
      .build();
    this.chipMesh = new InstancedMesh(shard, chipMaterial, IceStrikes.CHIPS);
    this.chipMesh.instanceMatrix.setUsage(DynamicDrawUsage);
    this.chipMesh.frustumCulled = false;
    this.chips = Array.from({ length: IceStrikes.CHIPS }, () => ({
      at: new Vector3(),
      speed: new Vector3(),
      turn: new Quaternion(),
      spin: new Vector3(),
      size: 0,
      age: 0,
      life: 0,
    }));
    this.hideChips();

    const puffs = new BufferGeometry();
    const count = IceStrikes.PUFFS;
    puffs.setAttribute("position", new BufferAttribute(new Float32Array(count * 3), 3));
    puffs.setAttribute("aSpeed", new BufferAttribute(new Float32Array(count * 3), 3));
    puffs.setAttribute("aBorn", new BufferAttribute(new Float32Array(count).fill(-1e6), 1));
    puffs.setAttribute("aLife", new BufferAttribute(new Float32Array(count).fill(1), 1));
    puffs.setAttribute("aSize", new BufferAttribute(new Float32Array(count), 1));
    this.puffMaterial = new ShaderMaterial({
      glslVersion: GLSL3,
      transparent: true,
      depthWrite: false,
      uniforms: { ...light.uniforms, uNow: this.clock, uPixels: this.pixels },
      vertexShader: IceStrikes.PUFF_VERTEX,
      fragmentShader: IceStrikes.PUFF_FRAGMENT,
    });
    this.puffs = new Points(puffs, this.puffMaterial);
    this.puffs.frustumCulled = false;
    // Seen, but throwing no shadow: the sky's layer.
    for (const drawn of [this.scars, this.chipMesh, this.puffs]) {
      drawn.layers.set(SunShadows.SKY);
      this.group.add(drawn);
    }
  }

  /** How many scars are on the ice. */
  get count(): number {
    return this.scarCount;
  }

  /** A pick struck the ice along `blade`: a scar where its blade went in, chips and powder off
   * it, and a jolt of the eyes if it's the player's. */
  struck(blade: Blade, poor: boolean, own: boolean): void {
    const { found, normal } = this;
    this.surface(blade);
    this.scar(found, normal, this.cut, poor);
    this.burst(found, normal, poor ? IceStrikes.BURSTS.poor : IceStrikes.BURSTS.sound);
    if (own) {
      this.kick?.strike(poor);
    }
  }

  /** A pick pulled out of the ice along `blade`: a few crumbs off its scar. */
  pulled(blade: Blade): void {
    this.surface(blade);
    this.burst(this.found, this.normal, IceStrikes.BURSTS.pulled);
  }

  /** A frame, `seconds` after the last: the chips flown on and fallen, the powder drifted, the
   * cracks grown; `pixels` is how many pixels a metre is a metre away, for the powder's size. */
  update(seconds: number, pixels: number): void {
    this.now += seconds;
    this.clock.value = this.now;
    this.pixels.value = pixels;
    const kept = Math.pow(IceStrikes.DRAG, seconds);
    let moved = false;
    for (const [index, chip] of this.chips.entries()) {
      if (chip.age >= chip.life) {
        continue;
      }
      chip.age += seconds;
      chip.speed.multiplyScalar(kept);
      chip.speed.y -= IceStrikes.GRAVITY * seconds;
      chip.at.addScaledVector(chip.speed, seconds);
      this.turn.setFromAxisAngle(
        this.way.copy(chip.spin).normalize(),
        chip.spin.length() * seconds,
      );
      chip.turn.premultiply(this.turn);
      // It shrinks away over the last third of its life.
      const left = Math.min((chip.life - chip.age) / (chip.life / 3), 1);
      this.scale.setScalar(chip.age < chip.life ? chip.size * Math.max(left, 0) : 0);
      this.chipMesh.setMatrixAt(index, this.matrix.compose(chip.at, chip.turn, this.scale));
      moved = true;
    }
    if (moved) {
      this.chipMesh.instanceMatrix.needsUpdate = true;
    }
    const stays = IceStrikes.LIFE.stays;
    let live = 0;
    for (let scar = 0; scar < this.scars.count; scar += 1) {
      if (this.now - this.scarBorn.getX(scar) < stays) {
        live += 1;
      }
    }
    this.scarCount = live;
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

  /** A scar on the ice at `at`, facing `normal`: its slot along the way the blade cut the ice,
   * its cracks one of the four drawn for sound strikes or for poor ones, turned a little its own
   * way. */
  private scar(at: Vector3, normal: Vector3, cut: Vector3, poor: boolean): void {
    const index = this.nextScar;
    this.nextScar = (index + 1) % IceStrikes.SCARS;
    this.scars.count = Math.max(this.scars.count, index + 1);
    const { up, aside } = this;
    up.copy(cut).applyAxisAngle(normal, (this.chance() - 0.5) * 2 * IceStrikes.WANDER);
    aside.crossVectors(up, normal);
    const size =
      (poor ? IceStrikes.SCAR.poor : IceStrikes.SCAR.sound) * (0.85 + this.chance() * 0.3);
    this.basis.makeBasis(aside, up, normal);
    this.turn.setFromRotationMatrix(this.basis);
    this.matrix.compose(
      this.way.copy(at).addScaledVector(normal, IceStrikes.OVER),
      this.turn,
      this.scale.set(size, size, 1),
    );
    this.scars.setMatrixAt(index, this.matrix);
    this.scars.instanceMatrix.needsUpdate = true;
    // Sound strikes the texture's upper half; poor ones its lower.
    this.cells.setXY(index, this.chance() < 0.5 ? 0 : 1, poor ? 0 : 1);
    this.cells.needsUpdate = true;
    this.scarBorn.setX(index, this.now);
    this.scarBorn.needsUpdate = true;
  }

  /** Chips and powder off the ice at `at`, flying out along `normal`. */
  private burst(at: Vector3, normal: Vector3, burst: Burst): void {
    for (let made = 0; made < burst.chips; made += 1) {
      const chip = this.chips[this.nextChip];
      this.nextChip = (this.nextChip + 1) % IceStrikes.CHIPS;
      if (chip === undefined) {
        continue;
      }
      chip.at.copy(at).addScaledVector(normal, 0.01);
      this.spray(normal, burst.spread, chip.speed).multiplyScalar(this.within(burst.speed));
      chip.speed.y += 0.6;
      chip.turn.setFromAxisAngle(
        this.way.set(this.chance(), this.chance(), 0.5).normalize(),
        6 * this.chance(),
      );
      chip.spin
        .set(this.chance() - 0.5, this.chance() - 0.5, this.chance() - 0.5)
        .multiplyScalar(60);
      chip.size = this.within(burst.size);
      chip.age = 0;
      chip.life = this.within(burst.life);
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
      const from = this.way.copy(at).addScaledVector(normal, 0.015);
      position.setXYZ(puff, from.x, from.y, from.z);
      const out = this.spray(normal, 1.4, this.drift).multiplyScalar(this.within(PUFF.speed));
      speed.setXYZ(puff, out.x, out.y, out.z);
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

  /** Every chip out of sight, at no size. */
  private hideChips(): void {
    this.matrix.makeScale(0, 0, 0);
    for (let chip = 0; chip < IceStrikes.CHIPS; chip += 1) {
      this.chipMesh.setMatrixAt(chip, this.matrix);
    }
    this.chipMesh.instanceMatrix.needsUpdate = true;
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
