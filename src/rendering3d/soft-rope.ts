import { Vector3 } from "three";

import type { LipTouch, RopeGround } from "./rope-ground";
import { RopeLength } from "./rope-length";
import type { Spot } from "./trail";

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

/** Where something holds a rope this frame, `param` metres along it from its first end: a hand
 * or a pinned device holding it at a point it goes through (`at`), coming there from where it
 * held it at the last frame (`from`); or a device on it, `kilos` heavy, on a cowstail tied within
 * `reach` of a harness (`at`, from `from`), a weight of its own on the rope that goes where the
 * rope and its cowstail take it (`device`, its way `moving`). */
interface Hold {
  param: number;
  /** How far along the rope it held it at the last frame. */
  lastParam: number;
  /** Whose it is: one climber's holds give way to each other as one; another's pass them. */
  owner: number;
  tether: boolean;
  reach: number;
  kilos: number;
  readonly at: Vector3;
  readonly from: Vector3;
  /** Whether it held the rope at the last frame. */
  was: boolean;
  /** A device's: where it is, where it was as the step began, and its way, in metres a second;
   * and whether it's been put on the rope yet. */
  readonly device: Vector3;
  readonly before: Vector3;
  readonly moving: Vector3;
  placed: boolean;
}

/** A point put into the rope's chain where holds hold it: how far along it; where; whether it's
 * held where it is this step, or goes as the rope pulls it, its share of a pull `giving`; its
 * place in the chain; and the holds at it, by their place in the frame's holds. */
interface Node {
  param: number;
  readonly at: Vector3;
  held: boolean;
  giving: number;
  link: number;
  readonly holds: number[];
  /** Whether a cowstail pulled it taut this step; and how many did, and where each one's harness
   * is, and was as the step began. */
  taut: boolean;
  pulling: number;
  readonly anchors: Vector3[];
  readonly anchorsWas: Vector3[];
  /** Where the rope took it this step, before a cowstail pulled it taut. */
  readonly solved: Vector3;
  /** Whose hold it is; where it was as the step began; and how much rope is between it and the
   * node before it this step, in metres: as much as there is, or, another climber's hold come
   * nearer along the rope than it is in the world, as far as they're apart, coming in. */
  owner: number;
  readonly start: Vector3;
  apart: number;
}

/**
 * A rope in the picture's physics (#329, #365): a fixed line from anchor to anchor, or a cowstail
 * from a harness to its device. Its points are a chain the length of the rope apart, which fall,
 * swing and are slowed by the air, stepped in short steps through each frame (`frame`): each
 * step, every point goes on as fast as it went (its way: where it is less where it was, over the
 * step), the ground (`RopeGround`) pushes back out any that went into it and grips them as snow
 * and ice do, the rope wraps the lips it goes over, and each piece is brought back to its length
 * at once (`RopeLength`), so it never stretches nor springs back. Where something holds it, a
 * hand, a jumar, a carabiner on a cowstail, a point is put into its chain there and held, so the
 * rope runs through it, bending as it likes; a cowstail's carabiner holds it only when the rope
 * would hang further from the harness than the cowstail reaches. Lying still a while, nothing
 * holding it, it dozes until something holds it, weighs on it or blows on it again.
 */
export class SoftRope {
  /** How hard it grips what it lies on: snow and ice, under a rope's sheath; starting to slide,
   * and sliding. */
  private static readonly GRIP = 0.85;
  private static readonly SLIDING = 0.6;
  /** How much a point the ground grips gives to a pull along the rope, next to a free point's
   * 1: the rope lying on the snow stays put while the rope off it gives what the pull wants, and
   * goes only where the pull leaves nothing else to give. */
  private static readonly STUCK = 0.1;
  /** How fast its points' ways become their neighbours', a second: a rope's fibres rubbing on
   * each other, which stills a tremble along it at once and a swing of the whole of it hardly. */
  private static readonly RUBBING = 30;
  /** How far a hold moves the rope in a frame, at the most, in metres: as far as a hand goes,
   * not a jump. */
  private static readonly MOST_PULL = 0.08;
  /** How far past its length to an anchor a hold may pull it, as a share of that length: none,
   * and a hair less, so the rope between them is never drawn tighter than straight. */
  private static readonly SHORT = 0.002;
  /** How many times the holds are brought within reach of each other and the anchors. */
  private static readonly REACH_PASSES = 4;
  /** How fast a cowstail brings its device in to its reach, in metres a second at the most: as
   * fast as a climber pulls a rope taut, not a jerk. */
  private static readonly MOST_SPEED = 0.5;
  /** How near along the rope one climber's two holds must be, in metres, to hold it at one
   * point; how near two climbers' may be; and, two climbers' holds passing each other along the
   * rope, how much rope between them it gives at the most, in metres, and how fast that comes in,
   * in metres a second. */
  private static readonly TOGETHER = 0.01;
  private static readonly GAP = 0.001;
  private static readonly PASSING = 1;
  private static readonly CLOSING = 0.4;
  /** How far a device's middle is from the rope it's on, in metres: it rests on the ground no
   * nearer. */
  private static readonly DEVICE = 0.012;
  /** How far a held end may go in a frame, in metres, before the rope is laid afresh from it:
   * its climber put somewhere else, or out of a tent. */
  private static readonly JUMP = 1;
  /** How little its points may move, in metres, and for how many seconds, for it to doze. */
  private static readonly QUIET = 0.006;
  private static readonly QUIET_FOR = 0.5;
  /** How near the ground a point must be, in metres past the rope's thickness, to lie on it. */
  private static readonly LYING = 0.002;
  /** How much nearer than its length a rope's held ends must be for it to hang: nearer than
   * this, they pull it straight, and it's laid straight between them. */
  private static readonly TAUT = 0.004;
  /** Gravity, in metres a second a second. */
  private static readonly GRAVITY = 9.81;
  /** The most holds a rope takes at once. */
  private static readonly MOST_HOLDS = 12;
  /** How much longer than its length a piece of it may be after a frame, in metres, before the
   * rope is taken for torn: no pull it can take stretches a piece so far, and only steps gone
   * wrong leave one so, its points flung across the glacier (#391). */
  private static readonly TORN = 1;

  /** How many points it has, and how far apart, in metres, along it. */
  readonly count: number;
  readonly spacing: number;
  /** How long it is, end to end, in metres. */
  readonly length: number;
  /** Where each point is after the last frame, in the world: x, y and z each. */
  readonly points: Float32Array;
  /** Its ends, where they're held this frame, and at the last. */
  private readonly ends: readonly [Vector3, Vector3];
  private readonly lastEnds: readonly [Vector3, Vector3];
  /** Each point where it is, where it was as the step began, and its way, in metres a second. */
  private readonly now: Float64Array;
  private readonly was: Float64Array;
  private readonly ways: Float64Array;
  private readonly bent: Float64Array;
  /** The kilograms hanging on each point this frame, and each point's share of the push a
   * pull gives it (1 for a bare point, less for one a device weighs on, 0 for a held end). */
  private readonly weights: Float32Array;
  private readonly giving: Float64Array;
  /** Which points the ground's grip held where they were in the step (1), as snow holds a rope
   * lying on it: they give to a pull along the rope only so much (`STUCK`). */
  private readonly stuck: Uint8Array;
  private weighed = false;
  /** The holds this frame, in the order they came, and as many as there were at the last. */
  private readonly holds: Hold[] = [];
  private holding = 0;
  private held = 0;
  /** The points put into its chain where holds held it, at the last step, along it. */
  private readonly nodes: Node[] = [];
  private noded = 0;
  /** The chain the length is held on: its points, with those put in for the holds, and how
   * many; each one's share of a pull (0 held); each piece's length; and which of the rope's own
   * points each is (−1 and less, a node put in). */
  private readonly chain: Float64Array;
  private links = 0;
  /** How much of the frame a step is. */
  private stepShare = 1;
  private readonly chainGiving: Float64Array;
  private readonly rests: Float64Array;
  private readonly owner: Int32Array;
  private readonly lengths: RopeLength;
  /** Which of its pieces are bent over an edge, and where, after the last step. */
  private readonly lips: Float32Array;
  private readonly lipped: Uint8Array;
  private readonly touch: LipTouch = { lift: 0, share: 0, y: 0, z: 0, out: new Vector3() };
  /** The wind this frame, level, newtons a metre, and the time it blows at. */
  private readonly wind = new Vector3();
  private windTime = 0;
  private enabled = true;
  /** Whether it's dozing, lying still; how long it's lain still, and where its points were as
   * it began to; and whether something held it, weighed on it or moved an end of it this frame. */
  private dozing = false;
  private quiet = 0;
  private readonly lying: Float32Array;
  /** Where its points were after the last frame it lay whole, and how many times it's been found
   * torn and laid back there (`TORN`). */
  private readonly whole: Float64Array;
  private mended = 0;
  private stirred = false;
  private readonly out = new Vector3();
  private readonly scratch = new Vector3();
  private readonly other = new Vector3();
  private readonly shifted = new Vector3();

  constructor(private readonly make: RopeMake) {
    const { laid, length, spacing } = make;
    this.count = SoftRope.countFor(length, spacing);
    this.length = length;
    this.spacing = length / (this.count - 1);
    this.points = SoftRope.along(laid, this.count);
    this.now = Float64Array.from(this.points);
    this.was = Float64Array.from(this.points);
    this.ways = new Float64Array(this.count * 3);
    this.bent = new Float64Array(this.count * 3);
    this.weights = new Float32Array(this.count);
    this.giving = new Float64Array(this.count).fill(1);
    this.stuck = new Uint8Array(this.count);
    if (make.held[0]) {
      this.giving[0] = 0;
    }
    if (make.held[1]) {
      this.giving[this.count - 1] = 0;
    }
    this.lying = this.points.slice();
    this.whole = Float64Array.from(this.points);
    const capacity = this.count + SoftRope.MOST_HOLDS;
    this.chain = new Float64Array(capacity * 3);
    this.chainGiving = new Float64Array(capacity);
    this.rests = new Float64Array(capacity);
    this.owner = new Int32Array(capacity);
    this.lengths = new RopeLength(capacity);
    this.lips = new Float32Array((this.count - 1) * 3);
    this.lipped = new Uint8Array(this.count - 1);
    this.ends = [this.pointAt(0, new Vector3()), this.pointAt(this.count - 1, new Vector3())];
    this.lastEnds = [this.ends[0].clone(), this.ends[1].clone()];
  }

  /** How many points a rope `length` metres long has, about `spacing` apart: two at least. */
  static countFor(length: number, spacing: number): number {
    return Math.max(Math.round(length / spacing), 1) + 1;
  }

  /** Whether it's asleep, lying still: its points haven't moved since it fell asleep. */
  get asleep(): boolean {
    return !this.enabled || this.dozing;
  }

  /** Whether its physics runs: off, far from the player, it stays as it lies. */
  set live(on: boolean) {
    this.enabled = on;
  }

  get live(): boolean {
    return this.enabled;
  }

  /** How many times it's been found torn after a frame and laid back where it last lay whole
   * (`TORN`): never, while its steps are sound. */
  get mends(): number {
    return this.mended;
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
   * reaches, at the most.
   */
  hold(param: number, wanted: Spot, into: Vector3, owner = 0): Vector3 {
    const at = this.clamped(param);
    const here = this.point(at, this.scratch);
    into.set(wanted.x, wanted.y, wanted.z);
    const far = into.distanceTo(here);
    if (far > SoftRope.MOST_PULL) {
      into
        .sub(here)
        .multiplyScalar(SoftRope.MOST_PULL / far)
        .add(here);
    }
    this.withinAnchors(into, at);
    const hold = this.next(at, false, 0);
    hold.at.copy(into);
    hold.owner = owner;
    return into;
  }

  /**
   * Ties the rope `param` metres along it within `reach` of `from` this frame, as a cowstail ties
   * a device on the rope to a harness: where the rope hangs nearer, it's let be, the device
   * riding it, `kilos` heavy; where it would hang further, the device holds it at the cowstail's
   * reach, the rope running through it.
   */
  tether(param: number, from: Spot, reach: number, kilos: number, owner = 0): void {
    const at = this.clamped(param);
    const hold = this.next(at, true, reach);
    hold.at.set(from.x, from.y, from.z);
    hold.kilos = kilos;
    hold.owner = owner;
  }

  /** Hangs `kilos` on the rope `param` metres along it this frame: a device on it, its weight
   * shared by the points either side. */
  weigh(param: number, kilos: number): void {
    if (kilos <= 0) {
      return;
    }
    const { index, share } = this.indexOf(param);
    this.weights[index] = (this.weights[index] ?? 0) + kilos * (1 - share);
    this.weights[index + 1] = (this.weights[index + 1] ?? 0) + kilos * share;
    this.weighed = true;
  }

  /** Wakes it to move again: a gust has risen, or something holds it, or has let go of it. */
  wake(): void {
    this.quiet = 0;
    this.dozing = false;
  }

  /**
   * A frame, `seconds` long, in `steps` steps: the ends where they're held, each hold coming to
   * where it holds the rope through the steps; the wind (`way`, level, newtons a metre, at `time`
   * seconds) and the weights on it pushing on it; and the rope on `ground`. A rope something
   * stirred wakes, and one lying still long enough dozes.
   */
  frame(
    seconds: number,
    steps: number,
    way: Vector3,
    time: number,
    ground: RopeGround | null,
  ): void {
    if (!this.enabled) {
      this.forget();
      return;
    }
    const moved =
      this.ends[0].distanceToSquared(this.lastEnds[0]) > 1e-10 ||
      this.ends[1].distanceToSquared(this.lastEnds[1]) > 1e-10;
    this.stirred = this.holding > 0 || this.held > 0 || this.weighed || moved;
    if (this.stirred) {
      this.wake();
    }
    if (this.jumped()) {
      this.relay();
    }
    if (!this.dozing && seconds > 0 && steps > 0) {
      this.wind.copy(way);
      this.windTime = time;
      this.prepare();
      const each = seconds / steps;
      this.stepShare = 1 / steps;
      for (let step = 0; step < steps; step += 1) {
        this.step(each, (step + 1) / steps, ground, 1);
      }
      this.settle(seconds);
    }
    this.lastEnds[0].copy(this.ends[0]);
    this.lastEnds[1].copy(this.ends[1]);
    this.forget();
  }

  /** Lets it fall from where it was laid and come to lie still, `seconds` of steps `each` long on
   * no wind, slowed each step as if through water, `kept` of its way a 60th of a second, so it
   * settles where it lies rather than swing past it. */
  rest(seconds: number, each: number, kept: number, ground: RopeGround | null): void {
    this.wind.set(0, 0, 0);
    this.prepare();
    const slowing = kept ** (each * 60);
    this.stepShare = 0;
    for (let time = each; time <= seconds + 1e-9; time += each) {
      this.step(each, 1, ground, slowing);
    }
    if (this.torn()) {
      this.mend();
    }
    this.whole.set(this.now);
    this.points.set(this.now);
    this.lying.set(this.points);
    this.quiet = 0;
  }

  /** Whether the piece `piece` of the rope, from its point `piece` to the next, is bent: over an
   * edge of the ground, or where a hold holds it; and where, in order along it, into `into`,
   * which grows to hold them. How many bends. */
  readonly bentAt = (piece: number, into: Vector3[]): number => {
    let made = 0;
    const from = piece * this.spacing;
    const till = from + this.spacing;
    for (let index = 0; index < this.noded; index += 1) {
      const node = this.nodes[index];
      if (node === undefined || node.param < from || node.param >= till) {
        continue;
      }
      const point = into[made] ?? new Vector3();
      into[made] = point.copy(node.at);
      made += 1;
    }
    if (made === 0 && (this.lipped[piece] ?? 0) === 1) {
      const point = into[0] ?? new Vector3();
      into[0] = point.set(
        this.lips[3 * piece] ?? 0,
        this.lips[3 * piece + 1] ?? 0,
        this.lips[3 * piece + 2] ?? 0,
      );
      made = 1;
    }
    return made;
  };

  /** The point of the rope `param` metres along it, between its points, into `into`: through
   * where a hold held it, if one did between them. */
  point(param: number, into: Vector3): Vector3 {
    const { index, share } = this.indexOf(param);
    const { points, spacing } = this;
    const a = 3 * index;
    // The two points either side of it along the rope, its own or those the holds put in.
    let fromParam = index * spacing;
    let tillParam = fromParam + spacing;
    const from = this.scratch.set(points[a] ?? 0, points[a + 1] ?? 0, points[a + 2] ?? 0);
    const till = this.other.set(points[a + 3] ?? 0, points[a + 4] ?? 0, points[a + 5] ?? 0);
    const at = Math.min(Math.max(param, 0), this.length);
    for (let node = 0; node < this.noded; node += 1) {
      const { param: on, at: where } = this.nodes[node] ?? { param: -1, at: from };
      if (on <= at && on > fromParam && on < tillParam) {
        fromParam = on;
        from.copy(where);
      } else if (on > at && on < tillParam && on >= fromParam) {
        tillParam = on;
        till.copy(where);
      }
    }
    const span = tillParam - fromParam;
    const t = span > 1e-9 ? Math.min(Math.max((at - fromParam) / span, 0), 1) : share;
    return into.lerpVectors(from, till, t);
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

  /** Before the frame's steps: each point's share of a pull, as the weights on it have it; and
   * each hold coming from where it held the rope at the last frame, if it's the same hold, or
   * else from where the rope is: a device new on it put on it there, still. A hold gone along
   * the rope since the last frame comes from where the rope it holds now was then: a device
   * slides along a rope, and the rope stays where it lies. */
  private prepare(): void {
    const { make, spacing, weights, giving } = this;
    const own = make.kilos * spacing;
    for (let point = 0; point < this.count; point += 1) {
      const end = (point === 0 && make.held[0]) || (point === this.count - 1 && make.held[1]);
      giving[point] = end ? 0 : own / (own + (weights[point] ?? 0));
    }
    for (let index = 0; index < this.holding; index += 1) {
      const hold = this.holds[index];
      if (hold === undefined) {
        continue;
      }
      if (hold.was) {
        if (Math.abs(hold.param - hold.lastParam) > 1e-7) {
          const was = this.point(hold.lastParam, this.shifted);
          const shift = this.point(hold.param, this.out).sub(was);
          (hold.tether ? hold.device : hold.from).add(shift);
        }
        continue;
      }
      if (hold.tether) {
        hold.from.copy(hold.at);
      } else {
        this.point(hold.param, hold.from);
      }
      if (hold.tether && !hold.placed) {
        this.point(hold.param, hold.device);
        hold.moving.set(0, 0, 0);
        hold.placed = true;
      }
    }
  }

  /**
   * One step, `seconds` long, `share` of the way through the frame: each free point on as fast as
   * it went, pulled by gravity, the wind and what hangs on it, and slowed by the air, `slowing`
   * more; its ends and its holds where they are that far through the frame; then the ground's
   * touches, the holds, the lips and the rope's length; and each point's way, from where it went.
   */
  private step(seconds: number, share: number, ground: RopeGround | null, slowing: number): void {
    const { make, now, was, ways, count, giving } = this;
    const air = Math.exp(-make.damping * seconds) * slowing;
    const gravity = SoftRope.GRAVITY * seconds;
    was.set(now);
    const blowing = this.wind.lengthSq() > 1e-9;
    const own = make.kilos * this.spacing;
    for (let point = 0; point < count; point += 1) {
      if ((giving[point] ?? 0) === 0) {
        continue;
      }
      const p = 3 * point;
      let vx = (ways[p] ?? 0) * air;
      let vy = ((ways[p + 1] ?? 0) - gravity) * air;
      let vz = (ways[p + 2] ?? 0) * air;
      if (blowing) {
        // The wind's push on its share of the rope, on it and what hangs on it.
        const mass = own + (this.weights[point] ?? 0);
        this.blow(point, this.out);
        vx += (this.out.x * seconds) / mass;
        vy += (this.out.y * seconds) / mass;
        vz += (this.out.z * seconds) / mass;
      }
      ways[p] = vx;
      ways[p + 1] = vy;
      ways[p + 2] = vz;
      now[p] = (now[p] ?? 0) + vx * seconds;
      now[p + 1] = (now[p + 1] ?? 0) + vy * seconds;
      now[p + 2] = (now[p + 2] ?? 0) + vz * seconds;
    }
    for (const which of [0, 1] as const) {
      if (make.held[which]) {
        const at = which === 0 ? 0 : 3 * (count - 1);
        const end = this.scratch.lerpVectors(this.lastEnds[which], this.ends[which], share);
        now[at] = end.x;
        now[at + 1] = end.y;
        now[at + 2] = end.z;
      }
    }
    const under = make.touches ? ground : null;
    if (under !== null) {
      this.onGround(under, true);
    }
    if (make.bend > 0) {
      this.stiffen(seconds);
    }
    if (this.straight()) {
      this.layStraight();
    } else {
      this.placeNodes(seconds, share, air, under);
      this.chainUp();
      if (under !== null) {
        this.overLips(under);
      }
      this.lengths.solve(this.chain, this.chainGiving, this.rests, this.links);
      if (this.tie(seconds, share, this.stepShare)) {
        this.lengths.solve(this.chain, this.chainGiving, this.rests, this.links);
      }
      this.unchain(seconds);
    }
    if (under !== null) {
      this.onGround(under, false);
    }
    for (let point = 0; point < count; point += 1) {
      const p = 3 * point;
      ways[p] = ((now[p] ?? 0) - (was[p] ?? 0)) / seconds;
      ways[p + 1] = ((now[p + 1] ?? 0) - (was[p + 1] ?? 0)) / seconds;
      ways[p + 2] = ((now[p + 2] ?? 0) - (was[p + 2] ?? 0)) / seconds;
    }
    this.rub(seconds);
  }

  /**
   * Each point in the ground, or nearer it than the rope's thickness, pushed out of it, the way
   * out nearest it; and, `gripping`, held where it was by the ground's grip as far as the push
   * lets it, as snow and ice hold a rope: the harder it's pressed into it, the harder. A point
   * that slid along it in the step less than its grip holds goes back to where it was; one that
   * slid further, that much less far.
   */
  private onGround(ground: RopeGround, gripping: boolean): void {
    const { make, out, now, was, giving, stuck } = this;
    if (gripping) {
      stuck.fill(0);
    }
    for (let point = 0; point < this.count; point += 1) {
      if ((giving[point] ?? 0) === 0) {
        continue;
      }
      const p = 3 * point;
      const y = now[p + 1] ?? 0;
      const z = now[p + 2] ?? 0;
      const above = ground.above(y, z, out);
      if (above >= make.radius + (gripping ? SoftRope.LYING : 0)) {
        continue;
      }
      const into = Math.max(make.radius - above, 0);
      now[p + 1] = y + out.y * into;
      now[p + 2] = z + out.z * into;
      if (!gripping) {
        continue;
      }
      // How far it slid along the ground in the step: its move, less what's into it or out.
      const dx = (now[p] ?? 0) - (was[p] ?? 0);
      let dy = (now[p + 1] ?? 0) - (was[p + 1] ?? 0);
      let dz = (now[p + 2] ?? 0) - (was[p + 2] ?? 0);
      const off = dy * out.y + dz * out.z;
      dy -= off * out.y;
      dz -= off * out.z;
      const slid = Math.hypot(dx, dy, dz);
      // Its grip, as hard as it was pressed into the ground in the step.
      const pressed = into;
      if (slid <= SoftRope.GRIP * pressed) {
        stuck[point] = 1;
      }
      if (slid < 1e-12) {
        continue;
      }
      const back =
        slid <= SoftRope.GRIP * pressed ? 1 : Math.min((SoftRope.SLIDING * pressed) / slid, 1);
      now[p] = (now[p] ?? 0) - dx * back;
      now[p + 1] = (now[p + 1] ?? 0) - dy * back;
      now[p + 2] = (now[p + 2] ?? 0) - dz * back;
    }
  }

  /** A bend in it springing back, as stiff as it is: each point brought a little towards the
   * middle of its neighbours. */
  private stiffen(seconds: number): void {
    const { now, giving, count, bent } = this;
    const pull = Math.min((2 * Math.PI * this.make.bend * seconds) ** 2, 0.5);
    bent.set(now);
    for (let point = 1; point < count - 1; point += 1) {
      const give = giving[point] ?? 0;
      if (give === 0) {
        continue;
      }
      const p = 3 * point;
      for (let axis = 0; axis < 3; axis += 1) {
        const middle = ((bent[p - 3 + axis] ?? 0) + (bent[p + 3 + axis] ?? 0)) / 2;
        now[p + axis] = (bent[p + axis] ?? 0) + (middle - (bent[p + axis] ?? 0)) * pull * give;
      }
    }
  }

  /** Whether both its ends are held as far apart as it's long, or nearly, and nothing else holds
   * it: pulled straight. */
  private straight(): boolean {
    const { make, now, count } = this;
    if (!make.held[0] || !make.held[1] || this.holding > 0) {
      return false;
    }
    const last = 3 * (count - 1);
    const apart = Math.hypot(
      (now[last] ?? 0) - (now[0] ?? 0),
      (now[last + 1] ?? 0) - (now[1] ?? 0),
      (now[last + 2] ?? 0) - (now[2] ?? 0),
    );
    return apart >= this.length * (1 - SoftRope.TAUT);
  }

  /** Its points laid evenly along the straight line between its ends. */
  private layStraight(): void {
    const { now, count } = this;
    const last = 3 * (count - 1);
    for (let point = 1; point < count - 1; point += 1) {
      const t = point / (count - 1);
      for (let axis = 0; axis < 3; axis += 1) {
        now[3 * point + axis] = (now[axis] ?? 0) + ((now[last + axis] ?? 0) - (now[axis] ?? 0)) * t;
      }
    }
    this.noded = 0;
  }

  /**
   * Where the holds hold the rope this step, `seconds` long, `share` of the way through the
   * frame, as nodes in order along it: a hand's or a pinned device's, held where it is that far
   * through the frame; a device on a cowstail, a weight of its own, on as fast as it went, pulled
   * by gravity, slowed by the `air`, and out of the `ground`, going where the rope takes it. Two
   * at one point of the rope are one node, held if either is.
   */
  private placeNodes(seconds: number, share: number, air: number, ground: RopeGround | null): void {
    const { nodes, holds, out } = this;
    const own = this.make.kilos * this.spacing;
    let used = 0;
    for (let index = 0; index < this.holding && used < SoftRope.MOST_HOLDS; index += 1) {
      const hold = holds[index];
      if (hold === undefined) {
        continue;
      }
      const node = nodes[used] ?? {
        param: 0,
        at: new Vector3(),
        held: false,
        giving: 0,
        link: 0,
        holds: [],
        taut: false,
        pulling: 0,
        anchors: [],
        anchorsWas: [],
        solved: new Vector3(),
        owner: 0,
        start: new Vector3(),
        apart: 0,
      };
      nodes[used] = node;
      node.param = hold.param;
      node.owner = hold.owner;
      node.holds.length = 0;
      node.holds.push(index);
      node.taut = false;
      node.pulling = 0;
      if (hold.tether) {
        const { device, before, moving } = hold;
        before.copy(device);
        moving.y -= SoftRope.GRAVITY * seconds;
        moving.multiplyScalar(air);
        device.addScaledVector(moving, seconds);
        if (ground !== null) {
          const above = ground.above(device.y, device.z, out);
          if (above < SoftRope.DEVICE) {
            device.addScaledVector(out, SoftRope.DEVICE - above);
          }
        }
        node.at.copy(device);
        node.held = false;
        node.giving = own / (own + Math.max(hold.kilos, 1e-3));
      } else {
        node.at.lerpVectors(hold.from, hold.at, share);
        node.held = true;
        node.giving = 0;
      }
      used += 1;
    }
    // In order along the rope: few, so one by one.
    for (let index = 1; index < used; index += 1) {
      const node = nodes[index];
      if (node === undefined) {
        continue;
      }
      let at = index - 1;
      while (at >= 0 && (nodes[at]?.param ?? 0) > node.param) {
        nodes[at + 1] = nodes[at] ?? node;
        at -= 1;
      }
      nodes[at + 1] = node;
    }
    // One climber's two at one point, one: held where the held one has it, or, both free,
    // between them.
    let kept = 0;
    for (let index = 0; index < used; index += 1) {
      const node = nodes[index];
      const last = nodes[kept - 1];
      if (node === undefined) {
        continue;
      }
      if (
        last !== undefined &&
        last.owner === node.owner &&
        node.param - last.param < SoftRope.TOGETHER
      ) {
        if (node.held && !last.held) {
          last.at.copy(node.at);
          last.held = true;
          last.giving = 0;
        } else if (!node.held && !last.held) {
          last.at.lerp(node.at, 0.5);
          last.giving = 1 / (1 / Math.max(last.giving, 1e-6) + 1 / Math.max(node.giving, 1e-6));
        }
        last.holds.push(...node.holds);
        continue;
      }
      nodes[index] = nodes[kept] ?? node;
      nodes[kept] = node;
      kept += 1;
    }
    this.noded = kept;
    // Each a hair along the rope from the one before, at least; and the rope between them: as
    // much as there is, but between two climbers' holds as far as they are apart, if further,
    // coming in as a rope runs through a device: so one passing another along the rope doesn't
    // snap the rope between them.
    const closing = SoftRope.CLOSING * seconds;
    for (let index = 0; index < kept; index += 1) {
      const node = nodes[index];
      if (node === undefined) {
        continue;
      }
      node.start.copy(node.at);
      const last = nodes[index - 1];
      if (last === undefined) {
        node.apart = node.param;
        continue;
      }
      node.param = Math.max(node.param, last.param + SoftRope.GAP);
      const along = node.param - last.param;
      node.apart =
        last.owner === node.owner
          ? along
          : Math.max(along, Math.min(node.at.distanceTo(last.at) - closing, SoftRope.PASSING));
    }
    this.reachable(false);
  }

  /** Its chain for the step: its own points, and the nodes put in between them, in order along
   * it, each piece as long as the rope between its ends. */
  private chainUp(): void {
    const { now, chain, chainGiving, rests, owner, giving, nodes, spacing } = this;
    let link = 0;
    let next = 0;
    const used = this.noded;
    for (let point = 0; point < this.count; point += 1) {
      const param = point * spacing;
      while (next < used && (nodes[next]?.param ?? Infinity) <= param) {
        link = this.link(link, next);
        next += 1;
      }
      const c = 3 * link;
      const p = 3 * point;
      chain[c] = now[p] ?? 0;
      chain[c + 1] = now[p + 1] ?? 0;
      chain[c + 2] = now[p + 2] ?? 0;
      chainGiving[link] = (giving[point] ?? 0) * (this.stuck[point] === 1 ? SoftRope.STUCK : 1);
      owner[link] = point;
      link += 1;
    }
    while (next < used) {
      link = this.link(link, next);
      next += 1;
    }
    this.links = link;
    for (let piece = 0; piece < link - 1; piece += 1) {
      rests[piece] = Math.max(this.paramOf(piece + 1) - this.paramOf(piece), 1e-6);
    }
    // Between two climbers' holds come nearer along the rope than they are apart, the rope
    // between them as long as they're apart.
    for (let index = 1; index < used; index += 1) {
      const node = nodes[index];
      const last = nodes[index - 1];
      if (node === undefined || last === undefined) {
        continue;
      }
      const along = node.param - last.param;
      if (node.apart <= along + 1e-9 || along <= 0) {
        continue;
      }
      const stretch = node.apart / along;
      for (let piece = last.link; piece < node.link; piece += 1) {
        rests[piece] = (rests[piece] ?? 0) * stretch;
      }
    }
  }

  /** The node `index` put into the chain at `link`; the next link. */
  private link(link: number, index: number): number {
    const node = this.nodes[index];
    if (node === undefined) {
      return link;
    }
    const { chain, chainGiving, owner } = this;
    const c = 3 * link;
    chain[c] = node.at.x;
    chain[c + 1] = node.at.y;
    chain[c + 2] = node.at.z;
    chainGiving[link] = node.held ? 0 : node.giving;
    owner[link] = -1 - index;
    node.link = link;
    return link + 1;
  }

  /** How far along the rope the chain's link `link` is, in metres. */
  private paramOf(link: number): number {
    const owned = this.owner[link] ?? 0;
    return owned >= 0 ? owned * this.spacing : (this.nodes[-1 - owned]?.param ?? 0);
  }

  /**
   * After the chain's first solve, `seconds` into the step: each device's cowstail brought taut
   * where the rope took the device further from the harness than it reaches, no faster than a
   * cowstail comes taut, and the device held there for the second; each within reach of all the
   * harnesses tied to it, if it can be, where they are `share` of the way through the frame.
   * Whether any was.
   */
  private tie(seconds: number, share: number, step: number): boolean {
    const { nodes, chain, chainGiving, holds } = this;
    let any = false;
    const most = SoftRope.MOST_SPEED * seconds;
    for (let index = 0; index < this.noded; index += 1) {
      const node = nodes[index];
      if (node === undefined || node.held) {
        continue;
      }
      const c = 3 * node.link;
      const solved = node.solved.set(chain[c] ?? 0, chain[c + 1] ?? 0, chain[c + 2] ?? 0);
      node.at.copy(solved);
      let pulled = false;
      for (let pass = 0; pass < SoftRope.REACH_PASSES; pass += 1) {
        for (const at of node.holds) {
          const hold = holds[at];
          if (hold === undefined || !hold.tether) {
            continue;
          }
          const anchor = this.other.lerpVectors(hold.from, hold.at, share);
          pulled = SoftRope.within(node.at, anchor, hold.reach) || pulled;
        }
      }
      if (!pulled) {
        continue;
      }
      node.taut = true;
      // The cowstails that hold it, taut: those it's at the reach of.
      for (const at of node.holds) {
        const hold = holds[at];
        if (hold === undefined || !hold.tether) {
          continue;
        }
        const anchor = this.other.lerpVectors(hold.from, hold.at, share);
        if (node.at.distanceTo(anchor) < hold.reach * (1 - SoftRope.SHORT)) {
          continue;
        }
        const pulling = node.pulling;
        const into = node.anchors[pulling] ?? new Vector3();
        const was = node.anchorsWas[pulling] ?? new Vector3();
        node.anchors[pulling] = into.copy(anchor);
        node.anchorsWas[pulling] = was.lerpVectors(hold.from, hold.at, share - step);
        node.pulling += 1;
      }
      // Brought in no faster than a cowstail comes taut.
      const moved = node.at.distanceTo(solved);
      if (moved > most) {
        node.at
          .sub(solved)
          .multiplyScalar(most / moved)
          .add(solved);
      }
      node.held = true;
      any = true;
    }
    if (!any) {
      return false;
    }
    this.reachable(true);
    for (let index = 0; index < this.noded; index += 1) {
      const node = nodes[index];
      if (node === undefined || !node.held) {
        continue;
      }
      const c = 3 * node.link;
      chain[c] = node.at.x;
      chain[c + 1] = node.at.y;
      chain[c + 2] = node.at.z;
      chainGiving[node.link] = 0;
    }
    return true;
  }

  /** The rope's own points where the chain left them, and each device where its node is, its
   * way from where it went in the step, `seconds` long. */
  private unchain(seconds: number): void {
    const { now, chain, owner, nodes, holds } = this;
    for (let link = 0; link < this.links; link += 1) {
      const point = owner[link] ?? -1;
      const c = 3 * link;
      if (point >= 0) {
        const p = 3 * point;
        now[p] = chain[c] ?? 0;
        now[p + 1] = chain[c + 1] ?? 0;
        now[p + 2] = chain[c + 2] ?? 0;
        continue;
      }
      const node = nodes[-1 - point];
      if (node === undefined) {
        continue;
      }
      node.at.set(chain[c] ?? 0, chain[c + 1] ?? 0, chain[c + 2] ?? 0);
      for (const at of node.holds) {
        const hold = holds[at];
        if (hold === undefined || !hold.tether) {
          continue;
        }
        hold.device.copy(node.at);
        const { moving } = hold;
        // Pulled taut, its way is where the rope took it, less what its cowstails didn't let it
        // go: where they brought it is no way of its own, so a cowstail coming taut doesn't fling
        // it on.
        moving.subVectors(node.taut ? node.solved : node.at, hold.before).divideScalar(seconds);
        if (node.taut) {
          this.slack(node, moving, seconds);
        }
      }
    }
  }

  /** A device's way `moving`, its cowstails pulled taut at `node`, the step `seconds` long: no
   * faster away from a harness than the harness goes, nor towards it, so the device goes on as
   * each harness goes, that way, and as it likes across. */
  private slack(node: Node, moving: Vector3, seconds: number): void {
    for (let pass = 0; pass < SoftRope.REACH_PASSES; pass += 1) {
      for (let index = 0; index < node.pulling; index += 1) {
        const anchor = node.anchors[index];
        const was = node.anchorsWas[index];
        if (anchor === undefined || was === undefined) {
          continue;
        }
        const toward = this.scratch.subVectors(anchor, node.at);
        const far = toward.length();
        if (far < 1e-9) {
          continue;
        }
        toward.divideScalar(far);
        const harness = this.other.subVectors(anchor, was).divideScalar(seconds);
        moving.addScaledVector(toward, harness.dot(toward) - moving.dot(toward));
      }
    }
  }

  /**
   * The held nodes (`held`, or all) no further from the anchors, and from the held nodes either
   * side of them, than the rope between them reaches: nearer by a hair, so the rope between is
   * never pulled tighter than straight. Two devices give way to each other alike; a hand or a
   * pinned device holds its point, and a device gives way to it.
   */
  private reachable(held: boolean): void {
    const { nodes, make, ends, holds } = this;
    const short = 1 - SoftRope.SHORT;
    const pinned = (node: Node): boolean => node.holds.some((at) => holds[at]?.tether === false);
    for (let pass = 0; pass < SoftRope.REACH_PASSES; pass += 1) {
      let before: Node | null = null;
      for (let index = 0; index < this.noded; index += 1) {
        const node = nodes[index];
        if (node === undefined || (held && !node.held)) {
          continue;
        }
        if (before !== null) {
          const reach = Math.max(this.between(before, node) * short, 0);
          const far = node.at.distanceTo(before.at);
          if (far > reach && far > 1e-9) {
            const mine = pinned(node);
            const theirs = pinned(before);
            const giving = mine === theirs ? 0.5 : mine ? 0 : 1;
            const gap = this.scratch
              .subVectors(node.at, before.at)
              .multiplyScalar((far - reach) / far);
            node.at.addScaledVector(gap, -giving);
            before.at.addScaledVector(gap, 1 - giving);
          }
        }
        if (make.held[0]) {
          SoftRope.within(node.at, ends[0], node.param * short);
        }
        if (make.held[1]) {
          SoftRope.within(node.at, ends[1], (this.length - node.param) * short);
        }
        before = node;
      }
    }
  }

  /** How much rope is between two of its nodes this step, the one `before` the other, in metres:
   * as `apart` says between each two in a row from the one to the other. */
  private between(before: Node, node: Node): number {
    const { nodes } = this;
    let rope = 0;
    for (let index = nodes.indexOf(node); index > 0; index -= 1) {
      const here = nodes[index];
      const last = nodes[index - 1];
      if (here === undefined || last === undefined) {
        break;
      }
      rope += Math.max(here.apart, here.param - last.param);
      if (last === before) {
        return rope;
      }
    }
    return node.param - before.param;
  }

  /** Each piece of its chain that cuts across a lip of the ground bent over its edge, a rope's
   * thickness out of it, for its length to go round it; the others straight. And, for drawing
   * it, the rope's own pieces bent so. */
  private overLips(ground: RopeGround): void {
    const { make, touch, lengths, chain, lipped, lips, owner } = this;
    lengths.straighten();
    lipped.fill(0);
    for (let piece = 0; piece < this.links - 1; piece += 1) {
      const a = 3 * piece;
      const b = a + 3;
      if (
        ground.lip(
          chain[a + 1] ?? 0,
          chain[a + 2] ?? 0,
          chain[b + 1] ?? 0,
          chain[b + 2] ?? 0,
          make.radius,
          touch,
        )
      ) {
        const { share, out, y, z } = touch;
        const x = (chain[a] ?? 0) + ((chain[b] ?? 0) - (chain[a] ?? 0)) * share;
        const ey = y + out.y * make.radius;
        const ez = z + out.z * make.radius;
        lengths.bend(piece, x, ey, ez);
        const own = Math.floor(this.paramOf(piece) / this.spacing + 1e-6);
        if (own >= 0 && own < this.count - 1 && (owner[piece] ?? -1) >= 0) {
          lipped[own] = 1;
          lips[3 * own] = x;
          lips[3 * own + 1] = ey;
          lips[3 * own + 2] = ez;
        }
      }
    }
  }

  /** Its fibres rubbing: each point's way brought a little towards its neighbours', so a
   * tremble along it dies at once, the rope as a whole swinging on. */
  private rub(seconds: number): void {
    const { ways, giving, count } = this;
    const share = 0.5 * (1 - Math.exp(-SoftRope.RUBBING * seconds));
    for (let axis = 0; axis < 3; axis += 1) {
      let before = ways[axis] ?? 0;
      for (let point = 1; point < count - 1; point += 1) {
        const p = 3 * point + axis;
        const here = ways[p] ?? 0;
        if ((giving[point] ?? 0) > 0) {
          const middle = (before + (ways[p + 3] ?? 0)) / 2;
          ways[p] = here + (middle - here) * share;
        }
        before = here;
      }
    }
  }

  /** After the frame's steps, `seconds` long: its points where the steps left them; and, lying
   * still long enough with nothing stirring it, it dozes. */
  private settle(seconds: number): void {
    const { points, lying } = this;
    if (this.torn()) {
      this.mend();
    }
    this.whole.set(this.now);
    points.set(this.now);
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
    if (this.quiet >= SoftRope.QUIET_FOR) {
      this.dozing = true;
      this.ways.fill(0);
    }
  }

  /** Whether a piece of it is further from its length than any pull takes it (`TORN`), or lost
   * altogether: its steps gone wrong. */
  private torn(): boolean {
    const { now, count } = this;
    const most = (this.spacing + SoftRope.TORN) ** 2;
    for (let point = 1; point < count; point += 1) {
      const p = 3 * point;
      const far =
        ((now[p] ?? 0) - (now[p - 3] ?? 0)) ** 2 +
        ((now[p + 1] ?? 0) - (now[p - 2] ?? 0)) ** 2 +
        ((now[p + 2] ?? 0) - (now[p - 1] ?? 0)) ** 2;
      if (!(far <= most)) {
        return true;
      }
    }
    return false;
  }

  /** Torn, it's laid back where it last lay whole, still, nothing put into its chain: so a step
   * gone wrong is a frame of a rope held still, never a rope drawn across the glacier. */
  private mend(): void {
    this.now.set(this.whole);
    this.was.set(this.whole);
    this.ways.fill(0);
    this.noded = 0;
    this.mended += 1;
  }

  /** The frame's holds and weights done with: each hold kept as the next frame's start. */
  private forget(): void {
    for (let index = 0; index < this.holds.length; index += 1) {
      const hold = this.holds[index];
      if (hold === undefined) {
        continue;
      }
      hold.was = index < this.holding;
      if (hold.was) {
        hold.from.copy(hold.at);
      } else {
        hold.placed = false;
      }
    }
    this.held = this.holding;
    this.holding = 0;
    if (this.weighed) {
      this.weights.fill(0);
      this.weighed = false;
    }
    if (this.dozing || !this.enabled) {
      this.noded = 0;
    }
  }

  /** The next hold this frame, `param` metres along it, tethered within `reach` or pinned: the
   * same hold as the last frame's in its place, if it's as far along, about. */
  private next(param: number, tether: boolean, reach: number): Hold {
    let hold = this.holds[this.holding];
    if (hold === undefined) {
      hold = {
        param,
        lastParam: param,
        owner: 0,
        tether,
        reach,
        kilos: 0,
        at: new Vector3(),
        from: new Vector3(),
        was: false,
        device: new Vector3(),
        before: new Vector3(),
        moving: new Vector3(),
        placed: false,
      };
      this.holds.push(hold);
    } else if (
      !hold.was ||
      hold.tether !== tether ||
      Math.abs(hold.param - param) > 2 * this.spacing ||
      this.holding >= this.held
    ) {
      hold.was = false;
      hold.placed = false;
    }
    hold.lastParam = hold.was ? hold.param : param;
    hold.param = param;
    hold.tether = tether;
    hold.reach = reach;
    this.holding += 1;
    return hold;
  }

  /** `param` brought within the rope, a hair in from its held ends. */
  private clamped(param: number): number {
    const { spacing, length, make } = this;
    const least = make.held[0] ? spacing * 0.05 : 0;
    const most = make.held[1] ? length - spacing * 0.05 : length;
    return Math.min(Math.max(param, least), most);
  }

  /** `point`, held `param` metres along the rope, brought within the rope's reach of each anchor,
   * the one and then the other. */
  private withinAnchors(point: Vector3, param: number): void {
    const { make, ends, length } = this;
    const short = 1 - SoftRope.SHORT;
    for (let pass = 0; pass < SoftRope.REACH_PASSES; pass += 1) {
      if (make.held[0]) {
        SoftRope.within(point, ends[0], param * short);
      }
      if (make.held[1]) {
        SoftRope.within(point, ends[1], (length - param) * short);
      }
    }
  }

  private pointAt(index: number, into: Vector3): Vector3 {
    const { points } = this;
    return into.set(points[3 * index] ?? 0, points[3 * index + 1] ?? 0, points[3 * index + 2] ?? 0);
  }

  /** The piece of the rope `param` metres along it is on, and how far along that piece. */
  private indexOf(param: number): { readonly index: number; readonly share: number } {
    const at = Math.min(Math.max(param / this.spacing, 0), this.count - 1);
    const index = Math.min(Math.floor(at), this.count - 2);
    return { index, share: at - index };
  }

  /** The wind's push on the point `point`, gusting along the rope as it does across a slope:
   * stronger here, weaker there, and lifting it a little, as a rope flutters; into `into`. */
  private blow(point: number, into: Vector3): Vector3 {
    const { spacing, wind } = this;
    const time = this.windTime;
    const strength = wind.length();
    const wave = Math.sin(time * 1.9 + point * spacing * 1.7) * 0.5 + 0.5;
    const flutter = Math.sin(time * 7.3 + point * spacing * 5.1);
    const push = spacing * (0.55 + 0.45 * wave);
    return into.set(wind.x * push, strength * spacing * 0.25 * flutter, wind.z * push);
  }

  /** Whether a held end has gone further from where the rope's end is than an end can be
   * pulled in a frame. */
  private jumped(): boolean {
    const { now, ends, make } = this;
    const last = 3 * (this.count - 1);
    for (const [which, at] of [
      [0, 0],
      [1, last],
    ] as const) {
      const end = ends[which];
      const far = Math.hypot(
        (now[at] ?? 0) - end.x,
        (now[at + 1] ?? 0) - end.y,
        (now[at + 2] ?? 0) - end.z,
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
  private relay(): void {
    const { count, length, ends, make } = this;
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
    const { now, points } = this;
    for (let index = 0; index < count; index += 1) {
      const other = !make.held[0] && make.held[1] ? count - 1 - index : index;
      now[3 * index] = laid[3 * other] ?? 0;
      now[3 * index + 1] = laid[3 * other + 1] ?? 0;
      now[3 * index + 2] = laid[3 * other + 2] ?? 0;
    }
    this.was.set(now);
    this.ways.fill(0);
    this.whole.set(now);
    points.set(now);
    this.lying.set(points);
    this.lastEnds[0].copy(ends[0]);
    this.lastEnds[1].copy(ends[1]);
    for (const hold of this.holds) {
      hold.was = false;
      hold.placed = false;
    }
    this.noded = 0;
  }

  /** `point` brought within `reach` of `from`, if it's further; and whether it was. */
  private static within(point: Vector3, from: Vector3, reach: number): boolean {
    const far = point.distanceTo(from);
    if (far > reach && far > 1e-9) {
      point
        .sub(from)
        .multiplyScalar(Math.max(reach, 0) / far)
        .add(from);
      return true;
    }
    return false;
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
