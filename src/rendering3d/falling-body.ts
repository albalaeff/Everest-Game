import { Euler, Matrix4, Quaternion, Vector3 } from "three";

import { ClimberGait } from "./climber-gait";
import type { Hold, Reach, Stance } from "./climber-gait";
import { ClimberRig } from "./climber-rig";

/** What a falling body comes down on: the ground of the world, and how it grips. */
export interface FallGround {
  /** How far `at`, a point of the world, is out of the ground, in metres, below nought in it;
   * and the way out of the ground at its surface's nearest point, into `out`. */
  depth(at: Vector3, out: Vector3): number;
  /** How hard the ground grips a body sliding on it at `at`, its surface turned to `out`: its
   * friction, sliding. */
  grip(at: Vector3, out: Vector3): number;
}

/** A bar a body can't go through, a ladder's rail or rung: from one end to the other, so thick. */
export interface FallBar {
  readonly from: Vector3;
  readonly to: Vector3;
  readonly radius: number;
}

/** A cowstail's device on its rope: where on the rope, in the world, and how far from the belay
 * loop the cowstail and the device reach. */
export interface FallAnchor {
  readonly at: Vector3;
  readonly reach: number;
}

/**
 * The cowstails' devices as a falling body is tied to them (#375): each where its rope has it,
 * but followed no faster than a rope drags a body, so that a device the game puts somewhere else
 * on its rope at once, as a fall's catch is settled, pulls the body after it over a moment and
 * doesn't throw it there in a frame.
 */
export class FallTies {
  /** How fast a device is followed, in m/s: about as fast as a body falls a few metres. */
  static readonly SPEED = 5;

  private readonly at: readonly [Vector3, Vector3] = [new Vector3(), new Vector3()];
  private readonly on: [boolean, boolean] = [false, false];
  private readonly tied: FallAnchor[] = [];
  private readonly off = new Vector3();
  /** Where the belay loop was as the body was let go of the devices, if it was. */
  private readonly belay = new Vector3();
  private fromBelay = false;

  /** Lets go of the devices: in the next frame, the body is tied to each where it is, or, given
   * where the belay loop is, as near it as that device's cowstail reaches, so a device the rope
   * holds further off pulls the body there over a moment rather than throwing it. */
  loose(belay: Vector3 | null = null): void {
    this.on[0] = false;
    this.on[1] = false;
    this.fromBelay = belay !== null;
    if (belay !== null) {
      this.belay.copy(belay);
    }
  }

  /** A frame, `seconds` after the last: what the body is tied to, each side's device, or none. */
  follow(devices: readonly (FallAnchor | null)[], seconds: number): readonly FallAnchor[] {
    const most = FallTies.SPEED * Math.max(seconds, 0);
    this.tied.length = 0;
    for (const side of [0, 1] as const) {
      const device = devices[side] ?? null;
      const at = this.at[side];
      if (device === null) {
        this.on[side] = false;
        continue;
      }
      if (this.on[side]) {
        const off = this.off.subVectors(device.at, at);
        const away = off.length();
        at.add(away > most ? off.multiplyScalar(most / away) : off);
      } else if (this.fromBelay) {
        const off = this.off.subVectors(device.at, this.belay);
        at.copy(this.belay).add(off.clampLength(0, device.reach));
        this.on[side] = true;
      } else {
        at.copy(device.at);
        this.on[side] = true;
      }
      this.tied.push({ at, reach: device.reach });
    }
    this.fromBelay = false;
    return this.tied;
  }
}

/** Where the physics has the climber, which the body keeps near: its middle no further than
 * `reach` from `at`, in the world. */
export interface FallLeash {
  readonly at: Vector3;
  readonly reach: number;
}

/** What a falling body does for itself: throws its arms out and draws its legs up, falling;
 * sits in its harness, hanging on the rope; or lets go, lying where it came to rest. */
export type FallEffort = "flail" | "hang" | "limp";

/** A frame of a fall: how long it was, what the body falls onto and against, what holds it, and
 * how hard its muscles pull, 0 to 1. */
export interface FallFrame {
  readonly seconds: number;
  readonly ground: FallGround;
  readonly bars: readonly FallBar[];
  readonly anchors: readonly FallAnchor[];
  readonly leash: FallLeash | null;
  readonly effort: FallEffort;
  readonly strength: number;
  /** How far its hands have gone to the cowstails' devices, holding on to them, 0 to 1: the left
   * to the first, the right to the last, the jumar's. None, unless it says. */
  readonly grip?: number;
}

/** How a fall starts: the body's speed, and a kick more at its feet and its head, so it topples
 * as a body whose feet went from under it does. */
export interface FallStart {
  readonly speed: Vector3;
  readonly feet: Vector3;
  readonly head: Vector3;
}

/** A body as the skeleton is posed from it: the stance, and where the head looks, about the
 * vertical and up, in the climber's own frame. */
export interface FallPose {
  readonly stance: Stance;
  readonly look: { readonly yaw: number; readonly pitch: number; readonly roll: number };
}

/** A point of the body as the skeleton has it: in a bone's frame, so far from its joint; how
 * heavy the body is round it, in kilograms; and how far its surface is from it, in metres. */
interface BodyPoint {
  readonly bone: number;
  readonly at: readonly [number, number, number];
  readonly kilos: number;
  readonly radius: number;
}

/** A point of the body as it moves: where it is, where it was as the sub-step began, its speed,
 * one over its weight, and its surface's distance from it. */
class Mass {
  x = 0;
  y = 0;
  z = 0;
  px = 0;
  py = 0;
  pz = 0;
  vx = 0;
  vy = 0;
  vz = 0;

  constructor(
    readonly w: number,
    readonly radius: number,
  ) {}
}

/** Two points of the body kept so far apart, or within a range; or pulled towards a length by
 * a muscle, the `index`th of a pose's. */
interface Link {
  readonly a: Mass;
  readonly b: Mass;
  readonly length: number;
}
interface Limit {
  readonly a: Mass;
  readonly b: Mass;
  readonly least: number;
  readonly most: number;
}
interface Muscle {
  readonly a: Mass;
  readonly b: Mass;
  readonly index: number;
}
/** A piece of the body as a capsule round the line from one of its points to another. */
interface Capsule {
  readonly a: Mass;
  readonly b: Mass;
  readonly radius: number;
}

/** A rigid group of the body's points, and those its frame is read from. */
interface Group {
  readonly points: readonly number[];
  readonly left: number;
  readonly right: number;
  readonly low: readonly number[];
  readonly high: readonly number[];
}

/** The body's shape, worked out once from the skeleton: each link's length, each joint's range,
 * each pose's muscle lengths, and the pelvis's and the chest's points in their bones' frames. */
interface Shape {
  readonly links: readonly (readonly [number, number, number])[];
  readonly limits: readonly (readonly [number, number, number, number])[];
  readonly poses: Readonly<Record<FallEffort, readonly number[]>>;
  /** Every point at rest in the pelvis's bone's frame, and in the chest's; and each group's
   * frame at rest, its turn undone. */
  readonly pelvis: readonly Vector3[];
  readonly chest: readonly Vector3[];
  readonly pelvisUndone: Matrix4;
  readonly chestUndone: Matrix4;
  /** The way from the neck to the head's middle, in the chest's frame, at rest. */
  readonly nod: Vector3;
}

/**
 * A climber's body as it falls (#375): its own physics in the picture, so a body that comes off
 * a ladder falls past its rungs and not through them, tumbles with its weight, is caught by its
 * cowstail at the harness and hangs from it, and comes to rest lying on the ice where it landed.
 * The pelvis and the chest are rigid, joined at the waist; the head, the elbows and wrists, the
 * knees and ankles are points on links of the skeleton's lengths, each joint kept within a body's
 * range, the knee bending only forward (Müller's small-step XPBD: a few hundred sub-steps a
 * second, each link put back to its length once in each). Each point is a ball of the body's
 * thickness there, and each limb a capsule, that the ground pushes out and grips by its friction
 * and a ladder's rails and rungs stop. Muscles pull the limbs towards a pose, as hard as the body
 * still tries: arms thrown out falling, sat in the harness hanging, let go lying. The climber
 * stays where the physics has them: a leash keeps the body's middle near that point, never
 * felt while they agree. The skeleton is posed from the body each frame (`place`): the root
 * turned as the pelvis is, the spine bent as the chest is against it, the limbs reaching for the
 * points. Pure: no scene, the same frames give the same fall.
 */
export class FallingBody {
  /** The body's points, as the skeleton has them: the hips, the seat, the belay loop, the waist;
   * the shoulders, the neck, the pack; the head; the elbows, the wrists, the knees, the ankles.
   * About 96 kg with the pack. */
  static readonly POINTS: readonly BodyPoint[] = [
    { bone: ClimberRig.BONES.pelvis, at: [-0.1, -0.04, 0], kilos: 7, radius: 0.1 },
    { bone: ClimberRig.BONES.pelvis, at: [0.1, -0.04, 0], kilos: 7, radius: 0.1 },
    { bone: ClimberRig.BONES.pelvis, at: [0, 0.03, 0.1], kilos: 5, radius: 0.1 },
    { bone: ClimberRig.BONES.pelvis, at: [0, -0.085, -0.17], kilos: 5, radius: 0.07 },
    { bone: ClimberRig.BONES.spine, at: [0, 0.1, 0.005], kilos: 6, radius: 0.12 },
    { bone: ClimberRig.BONES.clavicleL, at: [-0.16, -0.01, 0.02], kilos: 6, radius: 0.09 },
    { bone: ClimberRig.BONES.clavicleR, at: [0.16, -0.01, 0.02], kilos: 6, radius: 0.09 },
    { bone: ClimberRig.BONES.neck, at: [0, 0, 0], kilos: 4, radius: 0.07 },
    { bone: ClimberRig.BONES.chest, at: [0, 0.04, 0.29], kilos: 16, radius: 0.15 },
    { bone: ClimberRig.BONES.head, at: [0, 0.1, -0.01], kilos: 5, radius: 0.12 },
    { bone: ClimberRig.BONES.forearmL, at: [0, 0, 0], kilos: 2, radius: 0.05 },
    { bone: ClimberRig.BONES.forearmR, at: [0, 0, 0], kilos: 2, radius: 0.05 },
    { bone: ClimberRig.BONES.handL, at: [0, 0, 0], kilos: 1.5, radius: 0.045 },
    { bone: ClimberRig.BONES.handR, at: [0, 0, 0], kilos: 1.5, radius: 0.045 },
    { bone: ClimberRig.BONES.shinL, at: [0, 0, 0], kilos: 7, radius: 0.07 },
    { bone: ClimberRig.BONES.shinR, at: [0, 0, 0], kilos: 7, radius: 0.07 },
    { bone: ClimberRig.BONES.footL, at: [0, 0, 0], kilos: 4, radius: 0.07 },
    { bone: ClimberRig.BONES.footR, at: [0, 0, 0], kilos: 4, radius: 0.07 },
  ];
  /** Which point is which. */
  static readonly AT = {
    hips: [0, 1],
    seat: 2,
    belay: 3,
    waist: 4,
    shoulders: [5, 6],
    neck: 7,
    pack: 8,
    head: 9,
    elbows: [10, 11],
    wrists: [12, 13],
    knees: [14, 15],
    ankles: [16, 17],
  } as const;
  /** The pelvis's points and the chest's, each rigid, the waist in both; and the points each
   * one's frame is read from: its right from its left side to its right, its up from its low
   * points' middle to its high's. */
  private static readonly PELVIS: Group = {
    points: [0, 1, 2, 3, 4],
    left: 0,
    right: 1,
    low: [0, 1],
    high: [4],
  };
  private static readonly CHEST: Group = {
    points: [4, 5, 6, 7, 8],
    left: 5,
    right: 6,
    low: [4],
    high: [7],
  };
  /** The limbs' links: thigh and shin, upper arm and forearm, left then right; and the neck. */
  private static readonly LIMBS: readonly (readonly [number, number])[] = [
    [0, 14],
    [14, 16],
    [1, 15],
    [15, 17],
    [5, 10],
    [10, 12],
    [6, 11],
    [11, 13],
    [7, 9],
  ];
  /** The joints' ranges, as the distances between points across them: the spine bending and
   * turning, the head nodding, a thigh swinging at its hip, a knee and an elbow bending. */
  private static readonly SPINE: readonly (readonly [number, number])[] = [
    [3, 7],
    [2, 8],
    [0, 5],
    [1, 6],
    [0, 6],
    [1, 5],
  ];
  private static readonly NODDING: readonly (readonly [number, number])[] = [
    [9, 5],
    [9, 6],
    [9, 8],
  ];
  private static readonly THIGHS: readonly (readonly [number, number])[] = [
    [14, 3],
    [14, 2],
    [14, 1],
    [15, 3],
    [15, 2],
    [15, 0],
  ];
  /** How far a hip goes to its ankle, the knee bent and straight; a shoulder to its wrist. */
  private static readonly KNEE = { least: 0.22, most: 0.858 };
  private static readonly ELBOW = { least: 0.13, most: 0.555 };
  /** How far a body bends at the waist, forward to back, and turns there, in the skeleton's lean
   * and twist; how far a thigh swings forward from hanging straight and back, and out and in; how
   * far the head nods forward and back, and tips to a side, in radians. */
  private static readonly RANGE = {
    lean: [-0.4, 1.25],
    twist: [-0.5, 0.5],
    flex: [-0.35, 2.1],
    spread: [-0.3, 0.85],
    nod: [-0.85, 0.5],
    tip: [-0.45, 0.45],
  } as const;
  /** The muscles: the pairs of points whose distance each pose sets. A leg's knee, its thigh's
   * way from the hips and its shin's; an arm's elbow, its upper arm's way and its forearm's; the
   * spine; the head. */
  private static readonly MUSCLES: readonly (readonly [number, number])[] = [
    [0, 16],
    [3, 14],
    [2, 14],
    [1, 14],
    [3, 16],
    [2, 16],
    [1, 17],
    [3, 15],
    [2, 15],
    [0, 15],
    [3, 17],
    [2, 17],
    [5, 12],
    [0, 10],
    [7, 10],
    [8, 10],
    [0, 12],
    [7, 12],
    [6, 13],
    [1, 11],
    [7, 11],
    [8, 11],
    [1, 13],
    [7, 13],
    ...FallingBody.SPINE,
    ...FallingBody.NODDING,
  ];
  /** The poses the muscles pull towards, in the climber's own frame. Falling, the arms thrown
   * out and up and the legs drawn up; hanging, sat in the harness, the hands up at the rope;
   * lying, let go, a little bent. */
  private static readonly POSES: Readonly<Record<FallEffort, Stance>> = {
    flail: {
      hips: { x: 0, y: ClimberGait.HIPS, z: 0 },
      lean: 0.3,
      twist: 0,
      ankles: [
        { x: -0.16, y: 0.32, z: -0.18 },
        { x: 0.17, y: 0.24, z: -0.06 },
      ],
      toes: [0.4, 0.4],
      wrists: [
        { x: -0.52, y: 1.48, z: -0.22 },
        { x: 0.52, y: 1.4, z: -0.16 },
      ],
      phase: 0,
      pace: 0,
    },
    hang: {
      hips: { x: 0, y: ClimberGait.HIPS, z: 0 },
      lean: -0.05,
      twist: 0,
      ankles: [
        { x: -0.14, y: 0.22, z: -0.26 },
        { x: 0.14, y: 0.18, z: -0.32 },
      ],
      toes: [0.5, 0.5],
      wrists: [
        { x: -0.1, y: 1.62, z: -0.24 },
        { x: 0.1, y: 1.55, z: -0.26 },
      ],
      phase: 0,
      pace: 0,
    },
    limp: {
      hips: { x: 0, y: ClimberGait.HIPS, z: 0 },
      lean: 0.12,
      twist: 0,
      ankles: [
        { x: -0.15, y: 0.13, z: -0.08 },
        { x: 0.15, y: 0.14, z: -0.02 },
      ],
      toes: [0.6, 0.6],
      wrists: [
        { x: -0.42, y: 1.0, z: -0.16 },
        { x: 0.42, y: 0.98, z: -0.12 },
      ],
      phase: 0,
      pace: 0,
    },
  };
  /** The pieces of the body a ladder's bars stop, and that the ground stops along their middles:
   * the pelvis, the spine, the shoulders, the pack, the head, the thighs, the shins, the upper
   * arms and the forearms. */
  private static readonly CAPSULES: readonly (readonly [number, number, number])[] = [
    [0, 1, 0.11],
    [4, 7, 0.13],
    [5, 6, 0.09],
    [8, 8, 0.15],
    [9, 9, 0.12],
    [0, 14, 0.08],
    [1, 15, 0.08],
    [14, 16, 0.06],
    [15, 17, 0.06],
    [5, 10, 0.05],
    [6, 11, 0.05],
    [10, 12, 0.045],
    [11, 13, 0.045],
  ];
  /** The trunk, which the limbs and the head don't go into: the pelvis, the spine, the pack. */
  private static readonly TRUNK: readonly (readonly [number, number, number])[] = [
    [0, 1, 0.1],
    [4, 7, 0.11],
    [8, 8, 0.15],
  ];
  private static readonly OUT_OF_THE_TRUNK = [10, 11, 12, 13, 14, 15, 16, 17] as const;
  /** Gravity, in m/s²; how fast the air slows the body, a second; how long a sub-step is at the
   * most, in seconds, and how many a frame at the most; how long a frame is followed at the most:
   * one longer leaves the body behind, and the leash brings it on. */
  private static readonly GRAVITY = 9.81;
  private static readonly AIR = 0.05;
  private static readonly SUBSTEP = 1 / 480;
  private static readonly MOST_SUBSTEPS = 72;
  private static readonly LONGEST = 0.15;
  /** How stiff the muscles are, at their hardest, in newtons a metre, and how fast they damp a
   * swing, a second; how far the cowstail stretches, in metres a newton; how hard a ladder's
   * aluminium grips a body sliding on it, and the ground's grip still against its grip sliding. */
  private static readonly MUSCLE = 3000;
  private static readonly MUSCLE_DAMPING = 22;
  private static readonly ROPE_GIVE = 2e-5;
  private static readonly BAR_GRIP = 0.4;
  private static readonly STILL_GRIP = 1.3;
  /** How fast a body swinging on its rope slows, a second. */
  private static readonly SWING = 1.5;
  /** Hands holding on to the cowstails' devices: how far an arm gives, in metres a newton; and how
   * far from its device a hand is let be, letting go and holding on, in metres. */
  private static readonly GRIP = { give: 1e-4, free: 1.2, held: 0.06 };
  /** How long the leash takes to bring a body that strayed most of the way back, in seconds. */
  private static readonly LEASH = 0.3;
  /** A body slower than this, in m/s, for this long, in seconds, and touching something, comes to
   * rest, until something moves it. */
  private static readonly REST_SPEED = 0.04;
  private static readonly REST_AFTER = 0.6;
  /** How far what holds a body at rest moves before it stirs it, in metres. */
  private static readonly STIR = 0.02;
  /** How far a knee goes back past straight, in metres off its hip-to-ankle plane. */
  private static readonly HYPEREXTENDED = 0.02;
  /** How far the head's way from the neck tips a boot, beyond square to the shin. */
  private static readonly TOE_DOWN = 0.35;
  /** How much the spine's bend at the skeleton's two joints adds up to: its lean and its twist
   * (`ClimberRig.pose`). */
  private static readonly BEND = { lean: 0.7, twist: 1.5 };
  private static shape: Shape | null = null;

  private readonly masses: readonly Mass[];
  private readonly links: readonly Link[];
  private readonly limits: readonly Limit[];
  private readonly muscles: readonly Muscle[];
  private readonly capsules: readonly Capsule[];
  private readonly trunk: readonly Capsule[];
  private readonly outOfTrunk: readonly Mass[];
  private readonly total: number;
  private started = false;
  private resting = false;
  /** How long the body has gone slower than the rest speed, touching something, in seconds. */
  private slow = 0;
  private hardest = 0;
  /** Whether anything held the body in the last frame: the ground, a ladder or a rope. */
  private touched = false;
  /** Whether the ground or a ladder held it, not only a rope. */
  private grounded = false;
  /** What held the body as it came to rest: the leash's point, and each anchor's. */
  private readonly restedAt = new Vector3();
  private restedLeashed = false;
  private readonly restedAnchors: Vector3[] = [];
  private restedEffort: FallEffort = "limp";
  private readonly near: FallBar[] = [];
  private readonly a = new Vector3();
  private readonly b = new Vector3();
  private readonly c = new Vector3();
  private readonly out = new Vector3();
  private readonly shares = { s: 0, t: 0 };
  private readonly m1 = new Matrix4();
  private readonly m2 = new Matrix4();
  private readonly q1 = new Quaternion();
  private readonly q2 = new Quaternion();
  private readonly q3 = new Quaternion();
  private readonly euler = new Euler(0, 0, 0, "YXZ");

  constructor() {
    const { POINTS } = FallingBody;
    this.masses = POINTS.map(({ kilos, radius }) => new Mass(1 / kilos, radius));
    this.total = POINTS.reduce((sum, { kilos }) => sum + kilos, 0);
    const shape = FallingBody.shaped();
    const at = (index: number): Mass => {
      const mass = this.masses[index];
      if (mass === undefined) {
        throw new RangeError(`The body has no point ${index}`);
      }
      return mass;
    };
    this.links = shape.links.map(([a, b, length]) => ({ a: at(a), b: at(b), length }));
    this.limits = shape.limits.map(([a, b, least, most]) => ({ a: at(a), b: at(b), least, most }));
    this.muscles = FallingBody.MUSCLES.map(([a, b], index) => ({ a: at(a), b: at(b), index }));
    this.capsules = FallingBody.CAPSULES.map(([a, b, radius]) => ({ a: at(a), b: at(b), radius }));
    this.trunk = FallingBody.TRUNK.map(([a, b, radius]) => ({ a: at(a), b: at(b), radius }));
    this.outOfTrunk = FallingBody.OUT_OF_THE_TRUNK.map(at);
  }

  /** Whether the body has fallen: started, and not yet over. */
  get falling(): boolean {
    return this.started;
  }

  /** Whether it lies, or hangs, still: nothing has moved it for a while. */
  get atRest(): boolean {
    return this.resting;
  }

  /** Whether it lies on something, the ground or a ladder, rather than only hangs on a rope or
   * flies. */
  get lying(): boolean {
    return this.started && this.grounded;
  }

  /** The hardest the body hit anything in the last frame, in m/s into it. */
  get impact(): number {
    return this.hardest;
  }

  /** Where a point of the body is, in the world (`AT`). */
  point(index: number, into: Vector3): Vector3 {
    const mass = this.masses[index];
    return mass === undefined ? into : into.set(mass.x, mass.y, mass.z);
  }

  /** The body's middle, its weight's, in the world. */
  middle(into: Vector3): Vector3 {
    into.set(0, 0, 0);
    for (const mass of this.masses) {
      into.x += mass.x / mass.w;
      into.y += mass.y / mass.w;
      into.z += mass.z / mass.w;
    }
    return into.divideScalar(this.total);
  }

  /** How fast its fastest point goes, in m/s. */
  get speed(): number {
    let fastest = 0;
    for (const { vx, vy, vz } of this.masses) {
      fastest = Math.max(fastest, vx * vx + vy * vy + vz * vz);
    }
    return Math.sqrt(fastest);
  }

  /** The fall begins: the body where the skeleton had it, `points` in the world as `POINTS` are,
   * going as `start` has it, its feet and its head each kicked a way more. Its points are put to
   * the body's shape first, without moving it. */
  start(points: readonly Vector3[], start: FallStart): void {
    const { AT } = FallingBody;
    for (const [index, mass] of this.masses.entries()) {
      const point = points[index];
      if (point !== undefined) {
        mass.x = point.x;
        mass.y = point.y;
        mass.z = point.z;
      }
    }
    for (let pass = 0; pass < 12; pass += 1) {
      this.keepShape(1);
    }
    // How far up the body each point is, from the ankles' 0 to the head's 1: so much of the
    // head's kick, and the rest of the feet's.
    const low = (index: number): number => this.masses[index]?.y ?? 0;
    const feet = (low(AT.ankles[0]) + low(AT.ankles[1])) / 2;
    const tall = Math.max(low(AT.head) - feet, 0.3);
    for (const mass of this.masses) {
      const up = Math.min(Math.max((mass.y - feet) / tall, 0), 1);
      mass.vx = start.speed.x + start.feet.x * (1 - up) + start.head.x * up;
      mass.vy = start.speed.y + start.feet.y * (1 - up) + start.head.y * up;
      mass.vz = start.speed.z + start.feet.z * (1 - up) + start.head.z * up;
      mass.px = mass.x;
      mass.py = mass.y;
      mass.pz = mass.z;
    }
    this.started = true;
    this.resting = false;
    this.slow = 0;
    this.touched = false;
    this.grounded = false;
  }

  /** The fall is over: the climber is on their feet again. */
  stop(): void {
    this.started = false;
    this.resting = false;
  }

  /** A frame of the fall. */
  step(frame: FallFrame): void {
    this.hardest = 0;
    if (!this.started) {
      return;
    }
    const seconds = Math.min(Math.max(frame.seconds, 0), FallingBody.LONGEST);
    if (seconds <= 0 || (this.resting && !this.stirred(frame))) {
      return;
    }
    this.resting = false;
    const count = Math.min(
      Math.max(Math.ceil(seconds / FallingBody.SUBSTEP), 1),
      FallingBody.MOST_SUBSTEPS,
    );
    const each = seconds / count;
    this.nearBars(frame.bars, seconds);
    this.touched = false;
    this.grounded = false;
    const lengths = FallingBody.shaped().poses[frame.effort];
    const strength = Math.min(Math.max(frame.strength, 0), 1);
    for (let substep = 0; substep < count; substep += 1) {
      this.substep(each, frame, lengths, strength);
    }
    this.rest(seconds, frame);
  }

  /** The skeleton posed from the body: its root at `root`'s place and turned as `root`'s turn,
   * the stance its bones reach for from there. Call after `step`. */
  place(root: { readonly position: Vector3; readonly quaternion: Quaternion }): FallPose {
    const shape = FallingBody.shaped();
    const { AT, BEND, TOE_DOWN, RANGE } = FallingBody;
    const pelvis = this.frameOf(FallingBody.PELVIS, shape.pelvis, shape.pelvisUndone, this.m1);
    const chest = this.frameOf(FallingBody.CHEST, shape.chest, shape.chestUndone, this.m2);
    const pelvisTurn = this.q1.setFromRotationMatrix(pelvis);
    const chestTurn = this.q2.setFromRotationMatrix(chest);
    // The chest's turn against the pelvis: its lean and its twist, as the skeleton bends them.
    const bent = this.euler.setFromQuaternion(
      this.q3.copy(pelvisTurn).invert().multiply(chestTurn),
    );
    const lean = Math.min(Math.max(-bent.x / BEND.lean, RANGE.lean[0]), RANGE.lean[1]);
    const twist = Math.min(Math.max(-bent.y / BEND.twist, RANGE.twist[0]), RANGE.twist[1]);
    const aside = bent.z;
    // The root turned so the skeleton's pelvis, leant and twisted, is turned as the body's, and
    // put so its pelvis is where the body's is.
    this.euler.set(-0.3 * lean, twist, 0);
    root.quaternion.copy(pelvisTurn).multiply(this.q3.setFromEuler(this.euler).invert());
    root.position
      .setFromMatrixPosition(pelvis)
      .sub(this.a.set(0, ClimberGait.HIPS, 0).applyQuaternion(root.quaternion));
    const undo = root.quaternion.clone().invert();
    const local = (index: number): Vector3 =>
      this.point(index, new Vector3()).sub(root.position).applyQuaternion(undo);
    const reach = ({ x, y, z }: Vector3): Reach => ({ x, y, z });
    const ankles = [local(AT.ankles[0]), local(AT.ankles[1])] as const;
    const knees = [local(AT.knees[0]), local(AT.knees[1])] as const;
    const hips = [local(AT.hips[0]), local(AT.hips[1])] as const;
    // A knee bends to the side of its hip-to-ankle line it's on; an elbow likewise.
    const knee = (side: 0 | 1): Reach =>
      reach(knees[side].clone().sub(hips[side].clone().add(ankles[side]).multiplyScalar(0.5)));
    const wrist = (side: 0 | 1): Hold => {
      const at = local(AT.wrists[side]);
      const elbow = local(AT.elbows[side]);
      const shoulder = local(AT.shoulders[side]);
      const out = elbow.sub(shoulder.add(at).multiplyScalar(0.5)).multiplyScalar(6);
      return { x: at.x, y: at.y, z: at.z, elbow: reach(out) };
    };
    // A boot square to its shin, its toe let fall a little.
    const toe = (side: 0 | 1): number => {
      const up = knees[side].clone().sub(ankles[side]).normalize();
      return Math.min(Math.max(Math.atan2(-up.z, up.y) + TOE_DOWN, -1.6), 1.6);
    };
    // The head nods as it hangs from the neck, against the chest; turned no way of its own.
    const nod = this.point(AT.head, this.a)
      .sub(this.point(AT.neck, this.b))
      .applyQuaternion(this.q3.copy(chestTurn).invert());
    const pitch = -lean + Math.atan2(nod.z, nod.y) - Math.atan2(shape.nod.z, shape.nod.y);
    // Tipped to a side as far as it hangs that way, and as the chest leans to that side.
    const roll = aside + Math.atan2(-nod.x, Math.hypot(nod.y, nod.z));
    return {
      stance: {
        hips: { x: 0, y: ClimberGait.HIPS, z: 0 },
        lean,
        twist,
        ankles: [reach(ankles[0]), reach(ankles[1])],
        toes: [toe(0), toe(1)],
        wrists: [wrist(0), wrist(1)],
        knees: [knee(0), knee(1)],
        phase: 0,
        // Enough of a walk that a body standing doesn't shift its weight from foot to foot.
        pace: 0.3,
      },
      look: { yaw: 0, pitch, roll },
    };
  }

  /** One sub-step of `seconds`: each point moved on as it went and pulled down; the body's shape
   * kept, its muscles pulling, its cowstails holding it; then the trunk kept clear of its limbs,
   * the ground and the bars clear of it, and the leash. */
  private substep(
    seconds: number,
    frame: FallFrame,
    lengths: readonly number[],
    strength: number,
  ): void {
    const { GRAVITY, AIR } = FallingBody;
    const air = Math.exp(-AIR * seconds);
    for (const mass of this.masses) {
      mass.vy -= GRAVITY * seconds;
      mass.vx *= air;
      mass.vy *= air;
      mass.vz *= air;
      mass.px = mass.x;
      mass.py = mass.y;
      mass.pz = mass.z;
      mass.x += mass.vx * seconds;
      mass.y += mass.vy * seconds;
      mass.z += mass.vz * seconds;
    }
    this.keepShape(seconds);
    if (strength > 0) {
      const give = 1 / (strength * FallingBody.MUSCLE);
      for (const { a, b, index } of this.muscles) {
        this.pull(a, b, lengths[index] ?? 0, give, seconds, 0);
      }
    }
    const { AT, ROPE_GIVE } = FallingBody;
    const belay = this.masses[AT.belay];
    let held = false;
    if (belay !== undefined) {
      for (const anchor of frame.anchors) {
        held = this.tie(belay, anchor.at, anchor.reach, ROPE_GIVE, seconds) || held;
      }
    }
    this.holdOn(frame, seconds);
    this.clearOfTrunk();
    this.onGround(frame.ground, seconds);
    this.onBars(seconds);
    this.leash(frame.leash, seconds);
    for (const mass of this.masses) {
      mass.vx = (mass.x - mass.px) / seconds;
      mass.vy = (mass.y - mass.py) / seconds;
      mass.vz = (mass.z - mass.pz) / seconds;
    }
    if (strength > 0) {
      this.damp(Math.min((FallingBody.MUSCLE_DAMPING * strength + 2) * seconds, 1));
    }
    if (held) {
      // Swinging on the rope, it slows: the rope's stretch, the air on a body, the body itself.
      const swing = Math.exp(-FallingBody.SWING * seconds);
      for (const mass of this.masses) {
        mass.vx *= swing;
        mass.vy *= swing;
        mass.vz *= swing;
      }
    }
  }

  /** The body's own shape: its rigid pelvis and chest, its limbs' lengths, and its joints'
   * ranges, the knees bending only forward. */
  private keepShape(seconds: number): void {
    for (let pass = 0; pass < 2; pass += 1) {
      for (const { a, b, length } of this.links) {
        this.pull(a, b, length, 0, seconds, 0);
      }
    }
    for (const { a, b, least, most } of this.limits) {
      this.pull(a, b, most, 0, seconds, 1);
      this.pull(a, b, least, 0, seconds, -1);
    }
    const { AT } = FallingBody;
    for (const side of [0, 1] as const) {
      this.knee(AT.hips[side], AT.knees[side], AT.ankles[side]);
    }
  }

  /** Two points pulled towards `length` apart, as stiff as `give` lets them, in metres a newton:
   * both ways, or only when further apart (`way` 1), or only when nearer (`way` −1). */
  private pull(a: Mass, b: Mass, length: number, give: number, seconds: number, way: number): void {
    const dx = a.x - b.x;
    const dy = a.y - b.y;
    const dz = a.z - b.z;
    const apart = Math.sqrt(dx * dx + dy * dy + dz * dz);
    if (apart < 1e-9) {
      return;
    }
    const off = apart - length;
    if ((way > 0 && off <= 0) || (way < 0 && off >= 0)) {
      return;
    }
    const share = -off / (a.w + b.w + give / (seconds * seconds)) / apart;
    a.x += a.w * share * dx;
    a.y += a.w * share * dy;
    a.z += a.w * share * dz;
    b.x -= b.w * share * dx;
    b.y -= b.w * share * dy;
    b.z -= b.w * share * dz;
  }

  /** A knee kept in front of the plane through its hip and ankle that the hips' line lies in:
   * a knee bends only forward, the way the pelvis faces, however the hip swings the leg, give or
   * take `HYPEREXTENDED`. Its hinge's way, `(knee − hip) × (ankle − knee)`, then never points to
   * the body's right. */
  private knee(hip: number, knee: number, ankle: number): void {
    const { AT } = FallingBody;
    const h = this.masses[hip];
    const k = this.masses[knee];
    const f = this.masses[ankle];
    const left = this.masses[AT.hips[0]];
    const right = this.masses[AT.hips[1]];
    if (h === undefined || k === undefined || f === undefined) {
      return;
    }
    if (left === undefined || right === undefined) {
      return;
    }
    const across = this.c.set(right.x - left.x, right.y - left.y, right.z - left.z).normalize();
    const leg = this.a.set(f.x - h.x, f.y - h.y, f.z - h.z);
    const thigh = this.b.set(k.x - h.x, k.y - h.y, k.z - h.z);
    // How far behind that plane the knee is: the triple product (knee − hip) · (leg × across).
    const back = this.out.crossVectors(leg, across);
    const long = back.length();
    if (long < 1e-4) {
      return;
    }
    const behind = thigh.dot(back) / long - FallingBody.HYPEREXTENDED;
    if (behind <= 0) {
      return;
    }
    // Each point's way out of it: the knee's along the plane's normal; the ankle's turning the
    // plane; the hip's against both.
    const toKnee = back.divideScalar(long);
    const toAnkle = this.b.crossVectors(across, thigh).divideScalar(long);
    const toHip = this.c.copy(toKnee).add(toAnkle).negate();
    const weights = k.w * toKnee.lengthSq() + f.w * toAnkle.lengthSq() + h.w * toHip.lengthSq();
    if (weights < 1e-12) {
      return;
    }
    const share = -behind / weights;
    for (const [mass, way] of [
      [k, toKnee],
      [f, toAnkle],
      [h, toHip],
    ] as const) {
      mass.x += mass.w * share * way.x;
      mass.y += mass.w * share * way.y;
      mass.z += mass.w * share * way.z;
    }
  }

  /** A point of the body held within `reach` of `at`, a cowstail's device, giving `give` metres a
   * newton: whether it held it. */
  private tie(mass: Mass, at: Vector3, reach: number, give: number, seconds: number): boolean {
    const dx = mass.x - at.x;
    const dy = mass.y - at.y;
    const dz = mass.z - at.z;
    const apart = Math.sqrt(dx * dx + dy * dy + dz * dz);
    const off = apart - reach;
    if (off <= 0 || apart < 1e-9) {
      return false;
    }
    this.touched = true;
    const share = -off / (mass.w + give / (seconds * seconds)) / apart;
    mass.x += mass.w * share * dx;
    mass.y += mass.w * share * dy;
    mass.z += mass.w * share * dz;
    return true;
  }

  /** The hands, as far as the frame's grip has them, holding on to the cowstails' devices: the
   * left to the first, the right to the last. */
  private holdOn(frame: FallFrame, seconds: number): void {
    const grip = Math.min(Math.max(frame.grip ?? 0, 0), 1);
    const { anchors } = frame;
    const first = anchors[0];
    const last = anchors[anchors.length - 1];
    if (grip <= 0 || first === undefined || last === undefined) {
      return;
    }
    const { AT, GRIP } = FallingBody;
    // The hands close in on the devices fast at first, as a hand goes for what it grabs.
    const reach = GRIP.free + (GRIP.held - GRIP.free) * Math.sqrt(grip);
    const [left, right] = AT.wrists.map((index) => this.masses[index]);
    if (left !== undefined) {
      this.tie(left, first.at, reach, GRIP.give, seconds);
    }
    if (right !== undefined) {
      this.tie(right, last.at, reach, GRIP.give, seconds);
    }
  }

  /** The limbs pushed out of the trunk, and the trunk back from them. */
  private clearOfTrunk(): void {
    for (const limb of this.outOfTrunk) {
      for (const piece of this.trunk) {
        this.apart(limb, piece);
      }
    }
  }

  /** A point of a limb kept a body's thickness out of a piece of the trunk. */
  private apart(limb: Mass, piece: Capsule): void {
    const { a, b, radius } = piece;
    const ex = b.x - a.x;
    const ey = b.y - a.y;
    const ez = b.z - a.z;
    const long = ex * ex + ey * ey + ez * ez;
    const t =
      long < 1e-12
        ? 0
        : Math.min(
            Math.max(((limb.x - a.x) * ex + (limb.y - a.y) * ey + (limb.z - a.z) * ez) / long, 0),
            1,
          );
    const dx = limb.x - (a.x + ex * t);
    const dy = limb.y - (a.y + ey * t);
    const dz = limb.z - (a.z + ez * t);
    const apart = Math.sqrt(dx * dx + dy * dy + dz * dz);
    const off = radius + limb.radius - apart;
    if (off <= 0 || apart < 1e-9) {
      return;
    }
    const weights = limb.w + a.w * (1 - t) * (1 - t) + b.w * t * t;
    const share = off / weights / apart;
    limb.x += limb.w * share * dx;
    limb.y += limb.w * share * dy;
    limb.z += limb.w * share * dz;
    a.x -= a.w * (1 - t) * share * dx;
    a.y -= a.w * (1 - t) * share * dy;
    a.z -= a.w * (1 - t) * share * dz;
    b.x -= b.w * t * share * dx;
    b.y -= b.w * t * share * dy;
    b.z -= b.w * t * share * dz;
  }

  /** Each point of the body out of the ground, and each limb's middle; gripped by the ground as
   * hard as it was pushed into it. */
  private onGround(ground: FallGround, seconds: number): void {
    for (const mass of this.masses) {
      this.touchGround(ground, seconds, mass.radius, [mass], 1);
    }
    for (const { a, b, radius } of this.capsules) {
      if (a !== b) {
        this.touchGround(ground, seconds, radius, [a, b], 0.5);
      }
    }
  }

  /** A point of the body, `share` of the way from each of `masses` (one, or a limb's two ends
   * at its middle), pushed out of the ground to `radius` from it, and held by its grip. */
  private touchGround(
    ground: FallGround,
    seconds: number,
    radius: number,
    masses: readonly Mass[],
    share: number,
  ): void {
    const at = this.c.set(0, 0, 0);
    const was = this.b.set(0, 0, 0);
    for (const mass of masses) {
      at.x += mass.x * share;
      at.y += mass.y * share;
      at.z += mass.z * share;
      was.x += mass.px * share;
      was.y += mass.py * share;
      was.z += mass.pz * share;
    }
    const { out } = this;
    const depth = ground.depth(at, out);
    if (depth >= radius) {
      return;
    }
    const into = radius - depth;
    // How fast it came into the ground, before it was pushed out.
    const coming = -((at.x - was.x) * out.x + (at.y - was.y) * out.y + (at.z - was.z) * out.z);
    this.hardest = Math.max(this.hardest, coming / seconds);
    this.touched = true;
    this.grounded = true;
    // Where it slid along the ground in the sub-step, out of it: held back as far as its grip.
    const moved = this.a.copy(at).addScaledVector(out, into).sub(was);
    moved.addScaledVector(out, -moved.dot(out));
    const slid = moved.length();
    const grip = ground.grip(at, out);
    const back =
      slid < 1e-12
        ? 0
        : slid <= grip * FallingBody.STILL_GRIP * into
          ? 1
          : Math.min((grip * into) / slid, 1);
    for (const mass of masses) {
      mass.x += out.x * into - moved.x * back;
      mass.y += out.y * into - moved.y * back;
      mass.z += out.z * into - moved.z * back;
    }
  }

  /** The bars near the body this frame: those its pieces could reach, moving as it moves. */
  private nearBars(bars: readonly FallBar[], seconds: number): void {
    this.near.length = 0;
    if (bars.length === 0) {
      return;
    }
    const middle = this.middle(this.c);
    const reach = 1.3 + this.speed * seconds + 0.2;
    for (const bar of bars) {
      if (FallingBody.toSegment(middle, bar.from, bar.to, this.a) < reach + bar.radius) {
        this.near.push(bar);
      }
    }
  }

  /** Each piece of the body kept clear of each bar near it, as hard as it was pressed into it the
   * bar's aluminium gripping it. */
  private onBars(seconds: number): void {
    if (this.near.length === 0) {
      return;
    }
    const { shares, out } = this;
    for (const { a, b, radius } of this.capsules) {
      for (const bar of this.near) {
        this.a.set(a.x, a.y, a.z);
        this.b.set(b.x, b.y, b.z);
        FallingBody.nearest(this.a, this.b, bar.from, bar.to, shares);
        const { s, t } = shares;
        const onBody = this.a.lerp(this.b, s);
        const onBar = this.c.copy(bar.from).lerp(bar.to, t);
        out.subVectors(onBody, onBar);
        const apart = out.length();
        const into = radius + bar.radius - apart;
        if (into <= 0) {
          continue;
        }
        if (apart < 1e-9) {
          out.set(0, 1, 0);
        } else {
          out.divideScalar(apart);
        }
        const ends = a === b ? 1 : 0;
        const ua = ends === 1 ? 1 : 1 - s;
        const ub = ends === 1 ? 0 : s;
        const weights = a.w * ua * ua + b.w * ub * ub;
        if (weights < 1e-12) {
          continue;
        }
        // Its move in the sub-step along the bar's surface, held back as far as the grip.
        const was = this.b.set(a.px * ua + b.px * ub, a.py * ua + b.py * ub, a.pz * ua + b.pz * ub);
        const coming = -this.c.subVectors(onBody, was).dot(out);
        this.hardest = Math.max(this.hardest, coming / seconds);
        this.touched = true;
        this.grounded = true;
        const moved = this.c.subVectors(onBody, was).addScaledVector(out, into);
        moved.addScaledVector(out, -moved.dot(out));
        const slid = moved.length();
        const grip = FallingBody.BAR_GRIP;
        const back =
          slid < 1e-12
            ? 0
            : slid <= grip * FallingBody.STILL_GRIP * into
              ? 1
              : Math.min((grip * into) / slid, 1);
        const push = 1 / weights;
        for (const [mass, u] of [
          [a, ua],
          [b, ub],
        ] as const) {
          if (u === 0 || (ends === 1 && mass === b)) {
            continue;
          }
          const k = mass.w * u * push;
          mass.x += k * (out.x * into - moved.x * back);
          mass.y += k * (out.y * into - moved.y * back);
          mass.z += k * (out.z * into - moved.z * back);
        }
      }
    }
  }

  /** The body's middle kept within the leash's reach of where the physics has the climber:
   * moved there, its speed kept, over a moment. */
  private leash(leash: FallLeash | null, seconds: number): void {
    if (leash === null) {
      return;
    }
    const middle = this.middle(this.c);
    const off = this.a.subVectors(middle, leash.at);
    const away = off.length();
    if (away <= leash.reach) {
      return;
    }
    const share = ((away - leash.reach) * (1 - Math.exp(-seconds / FallingBody.LEASH))) / away;
    for (const mass of this.masses) {
      mass.x -= off.x * share;
      mass.y -= off.y * share;
      mass.z -= off.z * share;
      mass.px -= off.x * share;
      mass.py -= off.y * share;
      mass.pz -= off.z * share;
    }
  }

  /** The muscles' swings damped: each pair's speed towards each other slowed by `share`. */
  private damp(share: number): void {
    for (const { a, b } of this.muscles) {
      const dx = a.x - b.x;
      const dy = a.y - b.y;
      const dz = a.z - b.z;
      const apart = Math.sqrt(dx * dx + dy * dy + dz * dz);
      if (apart < 1e-9) {
        continue;
      }
      const closing = ((a.vx - b.vx) * dx + (a.vy - b.vy) * dy + (a.vz - b.vz) * dz) / apart;
      const k = (-share * closing) / (a.w + b.w) / apart;
      a.vx += a.w * k * dx;
      a.vy += a.w * k * dy;
      a.vz += a.w * k * dz;
      b.vx -= b.w * k * dx;
      b.vy -= b.w * k * dy;
      b.vz -= b.w * k * dz;
    }
  }

  /** After a frame: a body that has gone slower than the rest speed for long enough, touching
   * something, comes to rest, and what held it is kept, to see if it moves. */
  private rest(seconds: number, frame: FallFrame): void {
    if (this.speed < FallingBody.REST_SPEED && this.touched) {
      this.slow += seconds;
    } else {
      this.slow = 0;
    }
    if (this.slow < FallingBody.REST_AFTER) {
      return;
    }
    this.resting = true;
    for (const mass of this.masses) {
      mass.vx = 0;
      mass.vy = 0;
      mass.vz = 0;
    }
    this.restedLeashed = frame.leash !== null;
    if (frame.leash !== null) {
      this.restedAt.copy(frame.leash.at);
    }
    this.restedAnchors.length = 0;
    for (const anchor of frame.anchors) {
      this.restedAnchors.push(anchor.at.clone());
    }
    this.restedEffort = frame.effort;
  }

  /** Whether something has moved a body at rest: its leash, its anchors, or what it does. */
  private stirred(frame: FallFrame): boolean {
    const { STIR } = FallingBody;
    if (frame.effort !== this.restedEffort || (frame.leash !== null) !== this.restedLeashed) {
      return true;
    }
    if (frame.leash !== null && frame.leash.at.distanceTo(this.restedAt) > STIR) {
      const middle = this.middle(this.c);
      // Only a leash that would pull it: moved, and come to pull.
      if (middle.distanceTo(frame.leash.at) > frame.leash.reach) {
        return true;
      }
    }
    if (frame.anchors.length !== this.restedAnchors.length) {
      return true;
    }
    return frame.anchors.some(
      (anchor, index) => anchor.at.distanceTo(this.restedAnchors[index] ?? anchor.at) > STIR,
    );
  }

  /** The turn and the joint of a rigid group's bone in the world, from its points now and as
   * the skeleton has them in the bone's frame (`canon`), the group's frame at rest undone by
   * `undone`. */
  private frameOf(
    group: Group,
    canon: readonly Vector3[],
    undone: Matrix4,
    into: Matrix4,
  ): Matrix4 {
    const at = (index: number): Vector3 => this.point(index, new Vector3());
    FallingBody.frame(group, at, into).multiply(undone);
    // Its joint: the points' middle now, less their middle at rest turned as they are now.
    const now = this.c.set(0, 0, 0);
    const before = this.out.set(0, 0, 0);
    for (const index of group.points) {
      now.add(this.point(index, this.a));
      before.add(canon[index] ?? this.a.set(0, 0, 0));
    }
    now.divideScalar(group.points.length);
    before.divideScalar(group.points.length).applyMatrix4(into);
    return into.setPosition(now.sub(before));
  }

  /** A rigid group's frame, from where `at` has its points: `x` its right, `y` its up made
   * square to that, no move. */
  private static frame(group: Group, at: (index: number) => Vector3, into: Matrix4): Matrix4 {
    const middle = (points: readonly number[]): Vector3 =>
      points.reduce((sum, index) => sum.add(at(index)), new Vector3()).divideScalar(points.length);
    const x = at(group.right).sub(at(group.left)).normalize();
    const up = middle(group.high).sub(middle(group.low));
    const y = up.addScaledVector(x, -up.dot(x)).normalize();
    const z = new Vector3().crossVectors(x, y);
    return into.makeBasis(x, y, z);
  }

  /** The skeleton's shape, worked out once. */
  private static shaped(): Shape {
    FallingBody.shape ??= FallingBody.measure();
    return FallingBody.shape;
  }

  /** The body's shape from the skeleton: the rest pose's points, each link's length, each
   * joint's range sampled over its angles, and each pose's muscle lengths. */
  private static measure(): Shape {
    const { POINTS, PELVIS, CHEST, LIMBS, SPINE, NODDING, THIGHS, KNEE, ELBOW, RANGE } =
      FallingBody;
    const rig = ClimberRig.rest();
    const pointsOf = (posed: ClimberRig): Vector3[] =>
      POINTS.map(({ bone, at }) => posed.from(bone, at[0], at[1], at[2], new Vector3()));
    const rest = pointsOf(rig);
    const point = (index: number): Vector3 => rest[index] ?? new Vector3();
    const apart = (from: readonly Vector3[], a: number, b: number): number =>
      (from[a] ?? new Vector3()).distanceTo(from[b] ?? new Vector3());
    const links: (readonly [number, number, number])[] = [];
    for (const { points } of [PELVIS, CHEST]) {
      for (const [index, a] of points.entries()) {
        for (const b of points.slice(index + 1)) {
          links.push([a, b, apart(rest, a, b)]);
        }
      }
    }
    for (const [a, b] of LIMBS) {
      links.push([a, b, apart(rest, a, b)]);
    }
    const limits: (readonly [number, number, number, number])[] = [];
    const ranged = (pairs: readonly (readonly [number, number])[], samples: Vector3[][]): void => {
      for (const [a, b] of pairs) {
        let least = Infinity;
        let most = 0;
        for (const sample of samples) {
          const length = apart(sample, a, b);
          least = Math.min(least, length);
          most = Math.max(most, length);
        }
        limits.push([a, b, least - 0.005, most + 0.005]);
      }
    };
    // The spine, bent and turned as far as the skeleton bends it each way.
    const spines: Vector3[][] = [];
    for (let i = 0; i <= 6; i += 1) {
      for (let j = 0; j <= 4; j += 1) {
        const lean = RANGE.lean[0] + ((RANGE.lean[1] - RANGE.lean[0]) * i) / 6;
        const twist = RANGE.twist[0] + ((RANGE.twist[1] - RANGE.twist[0]) * j) / 4;
        const posed = new ClimberRig();
        posed.pose({ ...ClimberRig.REST, lean, twist });
        spines.push(pointsOf(posed));
      }
    }
    ranged(SPINE, spines);
    // The head on its neck, nodded and tipped as far as a neck goes, against the chest.
    const neck = point(FallingBody.AT.neck);
    const head = point(FallingBody.AT.head);
    const heads: Vector3[][] = [];
    const turn = new Euler(0, 0, 0, "XZY");
    for (let i = 0; i <= 6; i += 1) {
      for (let j = 0; j <= 4; j += 1) {
        turn.set(
          RANGE.nod[0] + ((RANGE.nod[1] - RANGE.nod[0]) * i) / 6,
          0,
          RANGE.tip[0] + ((RANGE.tip[1] - RANGE.tip[0]) * j) / 4,
        );
        const sample = rest.map((at) => at.clone());
        sample[FallingBody.AT.head] = head.clone().sub(neck).applyEuler(turn).add(neck);
        heads.push(sample);
      }
    }
    ranged(NODDING, heads);
    // Each thigh swung forward and back, out and in, from its hip.
    const thighs: Vector3[][] = [];
    for (let i = 0; i <= 10; i += 1) {
      for (let j = 0; j <= 6; j += 1) {
        const flex = RANGE.flex[0] + ((RANGE.flex[1] - RANGE.flex[0]) * i) / 10;
        const spread = RANGE.spread[0] + ((RANGE.spread[1] - RANGE.spread[0]) * j) / 6;
        const sample = rest.map((at) => at.clone());
        for (const side of [0, 1] as const) {
          const out = side === 0 ? -1 : 1;
          const way = new Vector3(0, -Math.cos(flex), -Math.sin(flex))
            .multiplyScalar(Math.cos(spread))
            .add(new Vector3(out * Math.sin(spread), 0, 0))
            .normalize();
          sample[FallingBody.AT.knees[side]] = point(FallingBody.AT.hips[side])
            .clone()
            .addScaledVector(way, ClimberRig.THIGH);
        }
        thighs.push(sample);
      }
    }
    ranged(THIGHS, thighs);
    for (const side of [0, 1] as const) {
      const { AT } = FallingBody;
      limits.push([AT.hips[side], AT.ankles[side], KNEE.least, KNEE.most]);
      limits.push([AT.shoulders[side], AT.wrists[side], ELBOW.least, ELBOW.most]);
    }
    const lengthsIn = (effort: FallEffort): readonly number[] => {
      const posed = new ClimberRig();
      posed.pose(FallingBody.POSES[effort]);
      const at = pointsOf(posed);
      return FallingBody.MUSCLES.map(([a, b]) => apart(at, a, b));
    };
    // Each point in the pelvis's frame and in the chest's: those bones are not turned at rest.
    const bone = (index: number): Vector3 => rig.places[index] ?? new Vector3();
    const pelvis = rest.map((at) => at.clone().sub(bone(ClimberRig.BONES.pelvis)));
    const chest = rest.map((at) => at.clone().sub(bone(ClimberRig.BONES.chest)));
    const undone = (group: Group, canon: readonly Vector3[]): Matrix4 =>
      FallingBody.frame(
        group,
        (index) => (canon[index] ?? new Vector3()).clone(),
        new Matrix4(),
      ).transpose();
    return {
      links,
      limits,
      poses: { flail: lengthsIn("flail"), hang: lengthsIn("hang"), limp: lengthsIn("limp") },
      pelvis,
      chest,
      pelvisUndone: undone(PELVIS, pelvis),
      chestUndone: undone(CHEST, chest),
      nod: head.clone().sub(neck),
    };
  }

  /** How far a point is from a segment. */
  private static toSegment(point: Vector3, from: Vector3, to: Vector3, scratch: Vector3): number {
    const along = scratch.subVectors(to, from);
    const long = along.lengthSq();
    const t =
      long < 1e-12
        ? 0
        : Math.min(
            Math.max(
              ((point.x - from.x) * along.x +
                (point.y - from.y) * along.y +
                (point.z - from.z) * along.z) /
                long,
              0,
            ),
            1,
          );
    return scratch.multiplyScalar(t).add(from).distanceTo(point);
  }

  /** The nearest points of two segments, `p1` to `q1` and `p2` to `q2`: how far along each, 0
   * to 1, into `into` (Ericson, Real-Time Collision Detection, 5.1.9). */
  private static nearest(
    p1: Vector3,
    q1: Vector3,
    p2: Vector3,
    q2: Vector3,
    into: { s: number; t: number },
  ): void {
    const d1x = q1.x - p1.x;
    const d1y = q1.y - p1.y;
    const d1z = q1.z - p1.z;
    const d2x = q2.x - p2.x;
    const d2y = q2.y - p2.y;
    const d2z = q2.z - p2.z;
    const rx = p1.x - p2.x;
    const ry = p1.y - p2.y;
    const rz = p1.z - p2.z;
    const a = d1x * d1x + d1y * d1y + d1z * d1z;
    const e = d2x * d2x + d2y * d2y + d2z * d2z;
    const f = d2x * rx + d2y * ry + d2z * rz;
    const clamp = (value: number): number => Math.min(Math.max(value, 0), 1);
    if (a <= 1e-12 && e <= 1e-12) {
      into.s = 0;
      into.t = 0;
      return;
    }
    if (a <= 1e-12) {
      into.s = 0;
      into.t = clamp(f / e);
      return;
    }
    const c = d1x * rx + d1y * ry + d1z * rz;
    if (e <= 1e-12) {
      into.t = 0;
      into.s = clamp(-c / a);
      return;
    }
    const b = d1x * d2x + d1y * d2y + d1z * d2z;
    const denominator = a * e - b * b;
    let s = denominator > 1e-12 ? clamp((b * f - c * e) / denominator) : 0;
    let t = (b * s + f) / e;
    if (t < 0) {
      t = 0;
      s = clamp(-c / a);
    } else if (t > 1) {
      t = 1;
      s = clamp((b - c) / a);
    }
    into.s = s;
    into.t = t;
  }
}
