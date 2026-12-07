import { Vector3 } from "three";
import type * as Rapier from "@dimforge/rapier3d-compat";

import type { LipTouch, RopeGround } from "./rope-ground";
import { RopeLength } from "./rope-length";
import type { Spot } from "./trail";

/** Rapier's engine, as `RopeWorld` loads it. */
export type RopeEngine = typeof Rapier;

/** What a rope is made of and how it's laid, for the picture's physics (#329). */
export interface RopeMake {
  /** Where it lies at first, in the world, from its first end to its last: its points are laid
   * along this line, evenly. */
  readonly laid: readonly Spot[];
  /** How long it is from end to end, in metres: at least the laid line's length. */
  readonly length: number;
  /** How far apart its points are, about, in metres. */
  readonly spacing: number;
  /** How heavy a metre of it is, in kilograms. */
  readonly kilos: number;
  /** How far from its middle it touches what it lies on: its radius, in metres. */
  readonly radius: number;
  /** How fast a bend in it springs back, in hertz: how stiff it is to bend; or 0, bent only by
   * its own weight, as a long rope is. */
  readonly bend: number;
  /** How fast the air slows it, a second. */
  readonly damping: number;
  /** Whether each end is held: where it's laid, as a fixed line's anchors are, or where `end`
   * puts it each frame, as a cowstail's are. */
  readonly held: readonly [boolean, boolean];
  /** Whether it lies on the ground (`RopeGround`), or goes through it. */
  readonly touches: boolean;
}

/** Where a rope is held this frame, other than at its ends: `param` metres along it from its
 * first end, the point of the world it goes through there. */
interface Hold {
  param: number;
  readonly at: Vector3;
}

/**
 * A rope in the picture's physics (#329): a fixed line from anchor to anchor, or a cowstail from a
 * harness to its device. Its points are a soft body of Rapier's, particles the length of the rope
 * apart that fall and swing, bend as stiffly as the rope does, and are slowed by the air. After
 * each of Rapier's steps (`touch`), the ground (`RopeGround`) pushes back out any point that went
 * into it and grips it as snow and ice do, the rope wraps the lips it goes over, and each piece of
 * it is brought back to its length (`RopeLength`), so it never stretches, nor springs back.
 * Where something holds it, a hand, a jumar, a carabiner a climber hangs on, the two points either
 * side are held so the rope runs straight through it, along the way it went there; where nothing
 * holds it they're let go.
 * A hold moves the rope no faster than a climber or a hand could, and never further than its
 * length lets it go from its anchors. Lying still a while, nothing holding it, it dozes: Rapier
 * leaves it be until something holds it, weighs on it or blows on it again. Without Rapier, it
 * lies where it was laid and goes through what holds it.
 */
export class SoftRope {
  /** How fast a stretch springs back in Rapier's steps, in hertz: at once; and how many more
   * times than Rapier's own a step goes over the rope's points to hold them so: none, as `touch`
   * brings each piece back to its length exactly after it, and Rapier's, which don't know the
   * ground, would only pull the rope back into an edge it lies over. */
  private static readonly STIFF = 1e9;
  private static readonly PASSES = 0;
  /** How hard it grips what it lies on: snow and ice, under a rope's sheath. */
  private static readonly FRICTION = 0.85;
  /** How far a hold moves the rope in a frame, at the most, in metres: as far as a hand goes,
   * not a jump. */
  private static readonly MOST_PULL = 0.2;
  /** How far past its length to an anchor a hold may pull it, as a share of that length: as much
   * as a static rope gives under a climber's weight (`gear.fixed-rope-stretch`), no more. */
  private static readonly GIVE = 0.01;
  /** How many times a hold is brought within both anchors' reach, the one and then the other. */
  private static readonly REACH_PASSES = 4;
  /** How far a held end may go in a frame, in metres, before the rope is laid afresh from it:
   * its climber put somewhere else, or out of a tent. */
  private static readonly JUMP = 1;
  /** How little its points may move, in metres, and for how many seconds, for it to doze: a
   * rope swinging to a stop moves a little yet, and needn't. */
  private static readonly QUIET = 0.012;
  private static readonly QUIET_FOR = 0.6;
  /** How near the ground a point must be, in metres past the rope's thickness, to be looked at
   * again as the rope is brought back to its length after it; and how many times it is, the
   * ground's touches and the rope's length each time, after a step. */
  private static readonly NEAR = 0.03;
  private static readonly SETTLES = 3;
  /** How near the ground a point must be, in metres past the rope's thickness, to lie on it. */
  private static readonly LYING = 0.001;

  /** How many points it has, and how far apart, in metres, along it. */
  readonly count: number;
  readonly spacing: number;
  /** How long it is, end to end, in metres. */
  readonly length: number;
  /** Where each point is after the last step, in the world: x, y and z each. */
  readonly points: Float32Array;
  /** Its ends, where they're held. */
  private readonly ends: readonly [Vector3, Vector3];
  private readonly holds: Hold[] = [];
  private holding = 0;
  /** The points the holds pinned at the last step, other than the ends. */
  private pinned: number[] = [];
  /** A weight hanging on it this frame: the kilograms each point bears. */
  private readonly weights: Float32Array;
  private weighed = false;
  /** Whether forces pushed on it at the last step, to be taken off before the next. */
  private forced = false;
  private enabled = true;
  /** Whether it's dozing, lying still, Rapier leaving it be; how long it's lain still, and where
   * its points were as it began to; and whether something held it, weighed on it or moved an end
   * of it this frame. */
  private dozing = false;
  private quiet = 0;
  private readonly lying: Float32Array;
  private stirred = false;
  private readonly lastEnds: readonly [Vector3, Vector3];
  private readonly out = new Vector3();
  private readonly lipped: LipTouch = { lift: 0, share: 0, y: 0, z: 0, out: new Vector3() };
  /** Where its points were as the last step began, and after it, before the ground's touches
   * and the rope's length moved them, and their ways then; which of them were near the ground
   * (1) as it ended; how far the ground pushed each out of it, in metres, all told, and the way
   * it pushed, up and along the route (y and z: the ground is level across the trail); which of
   * them lie on it after the step (1); and which of those its grip holds still (1). */
  private readonly started: Float32Array;
  private readonly stepped: Float32Array;
  private readonly sped: Float32Array;
  private readonly near: Uint8Array;
  private readonly pushed: Float32Array;
  private readonly pushes: Float32Array;
  private readonly resting: Uint8Array;
  private readonly stuck: Uint8Array;
  /** Its pieces' length, held after each step (`RopeLength`), and which of its points are held
   * where they are. */
  private readonly lengths: RopeLength;
  private readonly isFixed = (point: number): boolean => this.fixed(point);
  private readonly isStill = (point: number): boolean =>
    (this.stuck[point] ?? 0) === 1 || this.fixed(point);
  private readonly still3 = { x: 0, y: 0, z: 0 };
  private readonly scratch = new Vector3();
  private readonly way = new Vector3();
  private readonly target = { x: 0, y: 0, z: 0 };

  constructor(
    private readonly make: RopeMake,
    private readonly body: Rapier.SoftBody | null,
  ) {
    const { laid, length, spacing } = make;
    this.count = SoftRope.countFor(length, spacing);
    this.length = length;
    this.spacing = length / (this.count - 1);
    this.points = SoftRope.along(laid, this.count);
    this.weights = new Float32Array(this.count);
    this.lying = this.points.slice();
    this.started = this.points.slice();
    this.stepped = new Float32Array(this.count * 3);
    this.sped = new Float32Array(this.count * 3);
    this.near = new Uint8Array(this.count);
    this.pushed = new Float32Array(this.count);
    this.pushes = new Float32Array(this.count * 2);
    this.resting = new Uint8Array(this.count);
    this.stuck = new Uint8Array(this.count);
    this.lengths = new RopeLength(this.count, this.spacing);
    this.ends = [this.pointAt(0, new Vector3()), this.pointAt(this.count - 1, new Vector3())];
    this.lastEnds = [this.ends[0].clone(), this.ends[1].clone()];
    if (body !== null) {
      for (let index = 0; index < this.count; index += 1) {
        body.setParticlePosition(index, this.spot(index));
      }
    }
  }

  /** How many points a rope `length` metres long has, about `spacing` apart: two at least. */
  static countFor(length: number, spacing: number): number {
    return Math.max(Math.round(length / spacing), 1) + 1;
  }

  /** Rapier's soft body for a rope: straight, `length` long, so its stretch and its bends rest
   * straight, its ends pinned if they're held, before it's laid. */
  static body(engine: RopeEngine, world: Rapier.World, make: RopeMake): Rapier.SoftBody {
    const { laid, length, spacing, kilos, radius, bend, damping, held } = make;
    const count = SoftRope.countFor(length, spacing);
    const first = laid[0] ?? { x: 0, y: 0, z: 0 };
    const material = new engine.SoftBodyMaterial();
    material.edgeSoftness = { naturalFrequency: SoftRope.STIFF, dampingRatio: 1 };
    material.bendSoftness = { naturalFrequency: bend, dampingRatio: 1 };
    const pins = [held[0] ? [0] : [], held[1] ? [count - 1] : []].flat();
    const desc = engine.SoftBodyDesc.rope(
      { x: first.x, y: first.y, z: first.z },
      { x: first.x + length, y: first.y, z: first.z },
      count,
    )
      .setMaterial(material)
      .setParticleMass((kilos * length) / count)
      .setParticleRadius(radius)
      .setLinearDamping(damping)
      .setAdditionalPgsIterations(SoftRope.PASSES)
      .setPinnedParticles(pins)
      // It meets nothing of Rapier's: the ground is `touch`'s, and ropes go through one another.
      .setNoSurfaceCollider();
    if (bend <= 0) {
      // Bent only as much as its own weight bends it: a static rope's stiffness is little next to
      // a metre of it hanging, and Rapier's bends, pushing it straight over an edge it lies on,
      // would only fight the ground's touches there.
      desc.setBendEdges([]);
    }
    return world.createSoftBody(desc);
  }

  /** Whether it's asleep, lying still: its points haven't moved since it fell asleep. */
  get asleep(): boolean {
    return this.body === null || !this.enabled || this.dozing || this.body.isSleeping();
  }

  /** Whether its physics runs: off, far from the player, it stays as it lies. */
  set live(on: boolean) {
    if (on !== this.enabled) {
      this.enabled = on;
      this.body?.setEnabled(on && !this.dozing);
    }
  }

  get live(): boolean {
    return this.enabled;
  }

  /** Where an end is held this frame, a cowstail's at the harness or at its device. */
  end(which: 0 | 1, at: Spot): void {
    this.ends[which].set(at.x, at.y, at.z);
  }

  /** Where an end is held. */
  endAt(which: 0 | 1): Vector3 {
    return this.ends[which];
  }

  /**
   * Holds the rope `param` metres along it at `wanted` this frame: the point it goes through,
   * which is where `into` is left. That's `wanted`, but no further from where the rope is there
   * than a hand could move it in a frame, and as far from each anchor as the rope between them
   * reaches, at the most. Two holds within a point of each other are one: the first.
   */
  hold(param: number, wanted: Spot, into: Vector3): Vector3 {
    const { spacing, length, ends, make } = this;
    const at = Math.min(Math.max(param, spacing), length - spacing);
    const here = this.point(at, this.scratch);
    into.set(wanted.x, wanted.y, wanted.z);
    const far = into.distanceTo(here);
    if (far > SoftRope.MOST_PULL) {
      into
        .sub(here)
        .multiplyScalar(SoftRope.MOST_PULL / far)
        .add(here);
    }
    if (make.held[0] && make.held[1]) {
      const give = 1 + SoftRope.GIVE;
      for (let pass = 0; pass < SoftRope.REACH_PASSES; pass += 1) {
        SoftRope.within(into, ends[0], at * give);
        SoftRope.within(into, ends[1], (length - at) * give);
      }
    }
    const hold = this.holds[this.holding];
    if (hold === undefined) {
      this.holds.push({ param: at, at: into.clone() });
    } else {
      hold.param = at;
      hold.at.copy(into);
    }
    this.holding += 1;
    return into;
  }

  /** Hangs `kilos` on the rope `param` metres along it this frame: a device on it, its weight
   * shared by the points either side. */
  weigh(param: number, kilos: number): void {
    const { index, share } = this.indexOf(param);
    this.weights[index] = (this.weights[index] ?? 0) + kilos * (1 - share);
    this.weights[index + 1] = (this.weights[index + 1] ?? 0) + kilos * share;
    this.weighed = true;
  }

  /**
   * After each of Rapier's steps, `seconds` long, a few times over: each point that went into
   * the ground, if there is one, pushed back out of it, and held where it was by the ground's
   * grip as far as it can hold it (`grip`); each piece between two points that cuts across a lip
   * bent over it (`RopeGround.lip`), so the rope wraps the edge where it touches it, as a rope
   * does; and each piece brought back to its length (`RopeLength`), last, so the ground's grip
   * never holds the rope stretched. Rapier's steps don't know the ground, nor hold a rope's length
   * as well as a static rope holds it: the rope handed back to them is one the ground holds up and
   * that isn't stretched, over an edge or anywhere. Each point goes on as fast as it was moved, all
   * told (`carry`), but no longer into the ground or out of it where it lies on it, and slowed
   * along it by its grip, or held still; and its way is brought to keep the rope's length
   * (`RopeLength.steady`): a rope pulled taut doesn't spring back from it, and doesn't tremble.
   */
  touch(ground: RopeGround | null, seconds: number): void {
    const { body, make } = this;
    if (body === null || !this.enabled || this.dozing) {
      return;
    }
    const positions = body.particlePositions();
    const velocities = body.particleVelocities();
    this.stepped.set(positions);
    this.sped.set(velocities);
    this.pushed.fill(0);
    this.near.fill(0);
    this.resting.fill(0);
    this.stuck.fill(0);
    const under = make.touches ? ground : null;
    for (let round = 0; round < SoftRope.SETTLES; round += 1) {
      if (under !== null) {
        this.onGround(under, positions, round === 0);
        this.grip(positions);
        this.overLips(under, positions);
      }
      this.lengths.solve(positions, this.isFixed, 1);
    }
    if (under !== null) {
      this.onGround(under, positions, false);
    }
    this.carry(positions, velocities, seconds);
    this.lengths.steady(positions, velocities, this.isStill);
    this.handBack(body, positions, velocities);
  }

  /**
   * Each point in the ground, or nearer it than the rope's thickness, pushed out of it, the way
   * out nearest it, and how far and which way kept (`pushed`, `pushes`); and whether it lies on
   * it now (`resting`). The `first` time, each point is looked at, and those near the ground
   * marked so (`near`); after, only those.
   */
  private onGround(ground: RopeGround, positions: Float32Array, first: boolean): void {
    const { make, out, near, pushed, pushes, resting } = this;
    for (let point = 0; point < this.count; point += 1) {
      if ((!first && (near[point] ?? 0) === 0) || this.fixed(point)) {
        continue;
      }
      const p = 3 * point;
      const y = positions[p + 1] ?? 0;
      const z = positions[p + 2] ?? 0;
      const above = ground.above(y, z, out);
      if (first && above < make.radius + SoftRope.NEAR) {
        near[point] = 1;
      }
      resting[point] = above < make.radius + SoftRope.LYING ? 1 : 0;
      if ((resting[point] ?? 0) === 1) {
        pushes[2 * point] = out.y;
        pushes[2 * point + 1] = out.z;
      }
      if (above >= make.radius) {
        continue;
      }
      const into = make.radius - above;
      positions[p + 1] = y + out.y * into;
      positions[p + 2] = z + out.z * into;
      pushed[point] = (pushed[point] ?? 0) + into;
    }
  }

  /**
   * The ground's grip on each point it's pushed out of it, as snow and ice grip a rope: the harder
   * it pushed, the harder it grips. A point that has slid along it, since the step began, less
   * than its grip holds goes back to where it was; one that slid further, that much less far. A
   * rope on a gentle slope stays where it lies; on a steep one, or pulled, it slides, and one
   * pulled round an edge grips it the harder for being pulled into it.
   */
  private grip(positions: Float32Array): void {
    const { started, pushed, pushes } = this;
    for (let point = 0; point < this.count; point += 1) {
      const push = pushed[point] ?? 0;
      if (push <= 0) {
        continue;
      }
      const p = 3 * point;
      const outY = pushes[2 * point] ?? 0;
      const outZ = pushes[2 * point + 1] ?? 0;
      const dx = (positions[p] ?? 0) - (started[p] ?? 0);
      let dy = (positions[p + 1] ?? 0) - (started[p + 1] ?? 0);
      let dz = (positions[p + 2] ?? 0) - (started[p + 2] ?? 0);
      const off = dy * outY + dz * outZ;
      dy -= off * outY;
      dz -= off * outZ;
      const slid = Math.hypot(dx, dy, dz);
      if (slid < 1e-9) {
        continue;
      }
      const back = Math.min((SoftRope.FRICTION * push) / slid, 1);
      positions[p] = (positions[p] ?? 0) - dx * back;
      positions[p + 1] = (positions[p + 1] ?? 0) - dy * back;
      positions[p + 2] = (positions[p + 2] ?? 0) - dz * back;
    }
  }

  /**
   * Each point's way, after a step `seconds` long: carried as far as the ground and the rope's
   * length moved it after Rapier's step, so what held it back takes its way too. Where it lies on
   * the ground, it goes neither into it nor off it, unless something pulls it off, and its way
   * along it is slowed by as much as the ground pushed back in the step, by its grip; slower than
   * that, it's held still (`stuck`).
   */
  private carry(positions: Float32Array, velocities: Float32Array, seconds: number): void {
    const { stepped, resting, pushed, pushes, stuck } = this;
    for (let point = 0; point < this.count; point += 1) {
      if (this.fixed(point)) {
        continue;
      }
      const p = 3 * point;
      let vx = (velocities[p] ?? 0) + ((positions[p] ?? 0) - (stepped[p] ?? 0)) / seconds;
      let vy =
        (velocities[p + 1] ?? 0) + ((positions[p + 1] ?? 0) - (stepped[p + 1] ?? 0)) / seconds;
      let vz =
        (velocities[p + 2] ?? 0) + ((positions[p + 2] ?? 0) - (stepped[p + 2] ?? 0)) / seconds;
      if ((resting[point] ?? 0) === 1) {
        const outY = pushes[2 * point] ?? 0;
        const outZ = pushes[2 * point + 1] ?? 0;
        const off = vy * outY + vz * outZ;
        vy -= off * outY;
        vz -= off * outZ;
        const slide = Math.hypot(vx, vy, vz);
        const slowed = (SoftRope.FRICTION * (pushed[point] ?? 0)) / seconds;
        if (slide <= slowed) {
          vx = 0;
          vy = 0;
          vz = 0;
          stuck[point] = 1;
        } else {
          const kept = 1 - slowed / slide;
          vx *= kept;
          vy *= kept;
          vz *= kept;
        }
      }
      velocities[p] = vx;
      velocities[p + 1] = vy;
      velocities[p + 2] = vz;
    }
  }

  /** Its points and their ways handed back to Rapier, where they've changed since its step;
   * and where they are kept, for the next step's grip. */
  private handBack(body: Rapier.SoftBody, positions: Float32Array, velocities: Float32Array): void {
    const { stepped, sped, target, still3 } = this;
    for (let point = 0; point < this.count; point += 1) {
      if (this.fixed(point)) {
        continue;
      }
      const p = 3 * point;
      if (
        positions[p] !== stepped[p] ||
        positions[p + 1] !== stepped[p + 1] ||
        positions[p + 2] !== stepped[p + 2]
      ) {
        target.x = positions[p] ?? 0;
        target.y = positions[p + 1] ?? 0;
        target.z = positions[p + 2] ?? 0;
        body.setParticlePosition(point, target);
      }
      if (
        velocities[p] !== sped[p] ||
        velocities[p + 1] !== sped[p + 1] ||
        velocities[p + 2] !== sped[p + 2]
      ) {
        still3.x = velocities[p] ?? 0;
        still3.y = velocities[p + 1] ?? 0;
        still3.z = velocities[p + 2] ?? 0;
        body.setParticleVelocity(point, still3);
      }
    }
    this.started.set(positions);
  }

  /** Each piece of the rope that cuts across a lip of the ground bent over its edge, a rope's
   * thickness out of it, for its length to go round it (`RopeLength.bend`); the others straight. */
  private overLips(ground: RopeGround, positions: Float32Array): void {
    const { make, lipped, lengths } = this;
    lengths.straighten();
    for (let piece = 0; piece < this.count - 1; piece += 1) {
      const a = 3 * piece;
      const b = a + 3;
      if (
        ground.lip(
          positions[a + 1] ?? 0,
          positions[a + 2] ?? 0,
          positions[b + 1] ?? 0,
          positions[b + 2] ?? 0,
          make.radius,
          lipped,
        )
      ) {
        const { share, out, y, z } = lipped;
        const x = (positions[a] ?? 0) + ((positions[b] ?? 0) - (positions[a] ?? 0)) * share;
        lengths.bend(piece, x, y + out.y * make.radius, z + out.z * make.radius);
      }
    }
  }

  /** Whether the point `point` is held where it is: an end of the rope that's held, or a point a
   * hold pinned. */
  private fixed(point: number): boolean {
    const { make } = this;
    return (
      (point === 0 && make.held[0]) ||
      (point === this.count - 1 && make.held[1]) ||
      this.pinned.includes(point)
    );
  }

  /** Slows every point of it to `kept` of its way: for a rope coming to rest, as if through
   * water. */
  slow(kept: number): void {
    const { body, still3 } = this;
    if (body === null || !this.enabled || this.dozing) {
      return;
    }
    const velocities = body.particleVelocities();
    for (let point = 0; point < this.count; point += 1) {
      still3.x = (velocities[3 * point] ?? 0) * kept;
      still3.y = (velocities[3 * point + 1] ?? 0) * kept;
      still3.z = (velocities[3 * point + 2] ?? 0) * kept;
      body.setParticleVelocity(point, still3);
    }
  }

  /**
   * Before the frame's steps: the ends where they're held, each hold pinning the two points
   * either side of it so the rope runs straight through it the way it ran there, but one the
   * hold before it pins already, as two devices a hand apart on it do; the points no longer held
   * let go; and the wind, `way` (level, as long as it blows hard, newtons a metre) at `time`
   * seconds, and the weights hung on it, pushing on it.
   */
  prepare(way: Vector3, time: number): void {
    const { body } = this;
    if (body === null) {
      this.still();
      return;
    }
    if (!this.enabled) {
      this.holding = 0;
      return;
    }
    const last = this.count - 1;
    // Stirred, it wakes: held, weighed on, or an end moved.
    const moved =
      this.ends[0].distanceToSquared(this.lastEnds[0]) > 1e-8 ||
      this.ends[1].distanceToSquared(this.lastEnds[1]) > 1e-8;
    this.lastEnds[0].copy(this.ends[0]);
    this.lastEnds[1].copy(this.ends[1]);
    this.stirred = this.holding > 0 || this.weighed || moved;
    if (this.stirred) {
      this.wake();
    }
    if (this.jumped()) {
      this.relay(body);
    }
    if (this.make.held[0]) {
      body.setParticleKinematicTarget(0, this.ends[0]);
    }
    if (this.make.held[1]) {
      body.setParticleKinematicTarget(last, this.ends[1]);
    }
    const pinned: number[] = [];
    const holds = this.holds.slice(0, this.holding).sort((a, b) => a.param - b.param);
    let taken = -1;
    for (const { param, at } of holds) {
      const { index, share } = this.indexOf(param);
      if (index + 1 <= taken) {
        continue;
      }
      taken = index + 1;
      // The way the rope runs there: between the points either side of the two held.
      const before = Math.max(index - 1, 0);
      const after = Math.min(index + 2, last);
      this.way
        .set(
          (this.points[3 * after] ?? 0) - (this.points[3 * before] ?? 0),
          (this.points[3 * after + 1] ?? 0) - (this.points[3 * before + 1] ?? 0),
          (this.points[3 * after + 2] ?? 0) - (this.points[3 * before + 2] ?? 0),
        )
        .normalize();
      for (const [point, along] of [
        [index, -share],
        [index + 1, 1 - share],
      ] as const) {
        if (
          (point === 0 && this.make.held[0]) ||
          (point === last && this.make.held[1]) ||
          pinned.includes(point)
        ) {
          continue;
        }
        const { target, way, spacing } = this;
        target.x = at.x + way.x * along * spacing;
        target.y = at.y + way.y * along * spacing;
        target.z = at.z + way.z * along * spacing;
        body.setParticlePinned(point, true);
        body.setParticleKinematicTarget(point, target);
        pinned.push(point);
      }
    }
    for (const point of this.pinned) {
      if (!pinned.includes(point)) {
        body.setParticlePinned(point, false);
      }
    }
    this.pinned = pinned;
    const blowing = way.lengthSq() > 1e-6;
    if (this.forced) {
      body.resetForces(false);
    }
    this.forced = blowing || this.weighed;
    if (blowing) {
      this.blow(body, way, time);
    }
    if (this.weighed) {
      for (let point = 0; point < this.count; point += 1) {
        const kilos = this.weights[point] ?? 0;
        if (kilos > 0) {
          body.addParticleForce(point, { x: 0, y: -9.81 * kilos, z: 0 }, true);
        }
      }
      this.weights.fill(0);
      this.weighed = false;
    }
    if (pinned.length > 0 && body.isSleeping()) {
      body.wakeUp();
    }
    this.holding = 0;
  }

  /** After the frame's steps, `seconds` long: its points where the steps left them, unless it
   * dozes, or `always`; and, lying still long enough with nothing stirring it, it dozes. */
  settle(seconds: number, always = false): void {
    const { body } = this;
    if (body === null || !this.enabled || (this.dozing && !always)) {
      return;
    }
    if (always || !body.isSleeping()) {
      this.points.set(body.particlePositions());
    }
    // Lying still: none of its points further than a tremble from where they lay as it began to.
    const { points, lying } = this;
    let moved = 0;
    for (let index = 0; index < points.length; index += 1) {
      moved = Math.max(moved, Math.abs((points[index] ?? 0) - (lying[index] ?? 0)));
    }
    if (moved > SoftRope.QUIET || this.stirred) {
      lying.set(points);
      this.quiet = 0;
    } else {
      this.quiet += seconds;
    }
    if (this.quiet >= SoftRope.QUIET_FOR && !this.dozing) {
      this.dozing = true;
      body.setEnabled(false);
    }
  }

  /** Wakes it to move again: a gust has risen, or something holds it, or has let go of it. */
  wake(): void {
    this.quiet = 0;
    if (this.dozing) {
      this.dozing = false;
      this.body?.setEnabled(this.enabled);
    }
    if (this.enabled) {
      this.body?.wakeUp();
    }
  }

  /** Whether the piece `piece` of the rope, from its point `piece` to the next, goes over an
   * edge of the ground, and where the edge is, into `at`. */
  readonly bentAt = (piece: number, at: Vector3): boolean => this.lengths.bentAt(piece, at);

  /** The point of the rope `param` metres along it, between its points, into `into`. */
  point(param: number, into: Vector3): Vector3 {
    const { index, share } = this.indexOf(param);
    const { points } = this;
    const a = 3 * index;
    const b = a + 3;
    return into.set(
      (points[a] ?? 0) + ((points[b] ?? 0) - (points[a] ?? 0)) * share,
      (points[a + 1] ?? 0) + ((points[b + 1] ?? 0) - (points[a + 1] ?? 0)) * share,
      (points[a + 2] ?? 0) + ((points[b + 2] ?? 0) - (points[a + 2] ?? 0)) * share,
    );
  }

  /** The way along the rope `param` metres along it, towards its last end, into `into`: from the
   * point before to the point after the piece it's on, so it turns smoothly. */
  ahead(param: number, into: Vector3): Vector3 {
    const { index } = this.indexOf(param);
    const before = Math.max(index - 1, 0);
    const after = Math.min(index + 2, this.count - 1);
    const { points } = this;
    into.set(
      (points[3 * after] ?? 0) - (points[3 * before] ?? 0),
      (points[3 * after + 1] ?? 0) - (points[3 * before + 1] ?? 0),
      (points[3 * after + 2] ?? 0) - (points[3 * before + 2] ?? 0),
    );
    return into.lengthSq() > 1e-12 ? into.normalize() : into.set(0, 0, -1);
  }

  /** How far along the rope its point nearest `to` is, in metres, looking from `from` metres
   * along it to `till`. */
  nearest(to: Spot, from = 0, till = this.length): number {
    const { points, spacing } = this;
    const first = Math.max(Math.floor(from / spacing), 0);
    const last = Math.min(Math.ceil(till / spacing), this.count - 1);
    let best = Infinity;
    let found = from;
    for (let index = first; index < last; index += 1) {
      const ax = points[3 * index] ?? 0;
      const ay = points[3 * index + 1] ?? 0;
      const az = points[3 * index + 2] ?? 0;
      const bx = (points[3 * index + 3] ?? 0) - ax;
      const by = (points[3 * index + 4] ?? 0) - ay;
      const bz = (points[3 * index + 5] ?? 0) - az;
      const long = bx * bx + by * by + bz * bz;
      const share =
        long < 1e-12
          ? 0
          : Math.min(
              Math.max(((to.x - ax) * bx + (to.y - ay) * by + (to.z - az) * bz) / long, 0),
              1,
            );
      const dx = ax + bx * share - to.x;
      const dy = ay + by * share - to.y;
      const dz = az + bz * share - to.z;
      const far = dx * dx + dy * dy + dz * dz;
      if (far < best) {
        best = far;
        found = (index + share) * spacing;
      }
    }
    return Math.min(Math.max(found, from), till);
  }

  /** The point `index`, as Rapier takes one. */
  private spot(index: number): { x: number; y: number; z: number } {
    const { points } = this;
    return {
      x: points[3 * index] ?? 0,
      y: points[3 * index + 1] ?? 0,
      z: points[3 * index + 2] ?? 0,
    };
  }

  private pointAt(index: number, into: Vector3): Vector3 {
    const { x, y, z } = this.spot(index);
    return into.set(x, y, z);
  }

  /** The piece of the rope `param` metres along it is on, and how far along that piece. */
  private indexOf(param: number): { readonly index: number; readonly share: number } {
    const at = Math.min(Math.max(param / this.spacing, 0), this.count - 1);
    const index = Math.min(Math.floor(at), this.count - 2);
    return { index, share: at - index };
  }

  /** The wind on each point, gusting along the rope as it does across a slope: stronger here,
   * weaker there, and lifting it a little, as a rope flutters. */
  private blow(body: Rapier.SoftBody, way: Vector3, time: number): void {
    const { spacing } = this;
    const strength = way.length();
    for (let point = 0; point < this.count; point += 1) {
      const wave = Math.sin(time * 1.9 + point * spacing * 1.7) * 0.5 + 0.5;
      const flutter = Math.sin(time * 7.3 + point * spacing * 5.1);
      const push = spacing * (0.55 + 0.45 * wave);
      body.addParticleForce(
        point,
        {
          x: way.x * push,
          y: strength * spacing * 0.25 * flutter,
          z: way.z * push,
        },
        false,
      );
    }
  }

  /** Whether a held end has gone further from where the rope's end is than an end can be
   * pulled in a frame. */
  private jumped(): boolean {
    const { points, ends, make } = this;
    const last = 3 * (this.count - 1);
    for (const [which, at] of [
      [0, 0],
      [1, last],
    ] as const) {
      const end = ends[which];
      const far = Math.hypot(
        (points[at] ?? 0) - end.x,
        (points[at + 1] ?? 0) - end.y,
        (points[at + 2] ?? 0) - end.z,
      );
      if (make.held[which] && far > SoftRope.JUMP) {
        return true;
      }
    }
    return false;
  }

  /**
   * The rope laid afresh from where its ends are held, still: hanging between them in a V as
   * long as it is, or straight down from the one end held. Its points are as far apart as the
   * rope's, so it doesn't spring; it swings into a curve from there.
   */
  private relay(body: Rapier.SoftBody | null): void {
    const { points, count, length, ends, make } = this;
    const from = make.held[0] || !make.held[1] ? ends[0] : ends[1];
    const to = make.held[0] && make.held[1] ? ends[1] : null;
    const bottom = this.scratch;
    if (to === null) {
      bottom.copy(from).setY(from.y - length / 2);
    } else {
      const apart = from.distanceTo(to);
      const drop = Math.sqrt(Math.max((length / 2) ** 2 - (apart / 2) ** 2, 0));
      bottom
        .copy(from)
        .add(to)
        .multiplyScalar(0.5)
        .setY((from.y + to.y) / 2 - drop);
    }
    const line =
      to === null ? [from, bottom.clone().setY(from.y - length)] : [from, bottom.clone(), to];
    const laid = SoftRope.along(line, count);
    if (!make.held[0] && make.held[1]) {
      // Laid from its last end: the points the other way round.
      for (let index = 0; index < count; index += 1) {
        const other = count - 1 - index;
        points.set(
          [laid[3 * other] ?? 0, laid[3 * other + 1] ?? 0, laid[3 * other + 2] ?? 0],
          3 * index,
        );
      }
    } else {
      points.set(laid);
    }
    this.started.set(points);
    if (body !== null) {
      const still = { x: 0, y: 0, z: 0 };
      for (let index = 0; index < count; index += 1) {
        body.setParticlePosition(index, this.spot(index));
        body.setParticleVelocity(index, still);
      }
      body.wakeUp();
    }
  }

  /** Without Rapier: each hold's two points go where it holds them, and nothing else moves. */
  private still(): void {
    if (this.jumped()) {
      this.relay(null);
    }
    const { points, spacing } = this;
    for (const { param, at } of this.holds.slice(0, this.holding)) {
      const { index, share } = this.indexOf(param);
      this.ahead(param, this.way);
      for (const [point, along] of [
        [index, -share],
        [index + 1, 1 - share],
      ] as const) {
        points[3 * point] = at.x + this.way.x * along * spacing;
        points[3 * point + 1] = at.y + this.way.y * along * spacing;
        points[3 * point + 2] = at.z + this.way.z * along * spacing;
      }
    }
    this.holding = 0;
    const last = this.count - 1;
    for (const [which, point] of [
      [0, 0],
      [1, last],
    ] as const) {
      if (this.make.held[which]) {
        const end = this.ends[which];
        points[3 * point] = end.x;
        points[3 * point + 1] = end.y;
        points[3 * point + 2] = end.z;
      }
    }
  }

  /** `point` brought within `reach` of `from`, if it's further. */
  private static within(point: Vector3, from: Vector3, reach: number): void {
    const far = point.distanceTo(from);
    if (far > reach && far > 1e-9) {
      point
        .sub(from)
        .multiplyScalar(reach / far)
        .add(from);
    }
  }

  /** `count` points evenly along a line of the world, x, y and z each. */
  private static along(line: readonly Spot[], count: number): Float32Array {
    const points = new Float32Array(count * 3);
    const lengths = [0];
    for (let index = 1; index < line.length; index += 1) {
      const a = line[index - 1];
      const b = line[index];
      const sum = lengths[index - 1] ?? 0;
      lengths.push(
        a === undefined || b === undefined
          ? sum
          : sum + Math.hypot(b.x - a.x, b.y - a.y, b.z - a.z),
      );
    }
    const total = lengths.at(-1) ?? 0;
    let piece = 0;
    for (let index = 0; index < count; index += 1) {
      const want = count > 1 ? (total * index) / (count - 1) : 0;
      while (piece < line.length - 2 && (lengths[piece + 1] ?? 0) < want) {
        piece += 1;
      }
      const a = line[piece] ?? line[0];
      const b = line[Math.min(piece + 1, line.length - 1)] ?? a;
      const start = lengths[piece] ?? 0;
      const span = (lengths[piece + 1] ?? start) - start;
      const share = span > 1e-12 ? Math.min(Math.max((want - start) / span, 0), 1) : 0;
      points[3 * index] = (a?.x ?? 0) + ((b?.x ?? 0) - (a?.x ?? 0)) * share;
      points[3 * index + 1] = (a?.y ?? 0) + ((b?.y ?? 0) - (a?.y ?? 0)) * share;
      points[3 * index + 2] = (a?.z ?? 0) + ((b?.z ?? 0) - (a?.z ?? 0)) * share;
    }
    return points;
  }
}
