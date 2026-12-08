import { Group, Matrix4, Mesh, Quaternion, Vector3 } from "three";
import type { Material, Object3D } from "three";

import type { ClimberView, Point } from "../physics";
import { ClimberGait } from "./climber-gait";
import type { Hold, Reach, Stance } from "./climber-gait";
import { ClimberRig } from "./climber-rig";
import type { FixedLines } from "./fixed-lines";
import { RopeGloves } from "./rope-gloves";
import type { RopeGrip } from "./rope-gloves";
import { RopeHardware } from "./rope-hardware";
import type { HardPoint } from "./rope-hardware";
import { RopeStrand } from "./rope-strand";
import { RopeWork } from "./rope-work";
import type { DeviceAt, HandAt, HandJob } from "./rope-work";
import type { RopeWorld } from "./rope-world";
import type { SoftRope } from "./soft-rope";

/** What a climber's rope work is drawn on: their figure, posed. `ClimberFigure` is one. */
export interface RopeBody {
  readonly root: Object3D;
  hand(side: 0 | 1, into: Vector3): Vector3;
  belayLoop(into: Vector3): Vector3;
  gearLoop(side: 0 | 1, into: Vector3): Vector3;
  forearm(side: 0 | 1, elbow: Vector3, wrist: Vector3): void;
}

/** What the climbers' rope work is made of, shared by all of them: the hardware's shapes, its
 * metal, and how a rope is drawn. */
export interface RopeKit {
  readonly hardware: RopeHardware;
  readonly metal: Material;
  readonly rope: Material;
  readonly world: RopeWorld;
  readonly lines: FixedLines;
  /** The scanned glove on the devices, for the player's own hands, if the hand's model loaded. */
  readonly gloves?: RopeGloves | null;
}

/** Where each hand goes for the rope work this frame, in the climber's own frame, or nowhere
 * (it swings as the gait has it); how hard each grips, 0 to 1: the left, then the right; and how
 * far the body bends down for the rope, 0 to 1 (`ClimberRopes.stooped`). */
export interface RopeHands {
  readonly holds: readonly [Hold | null, Hold | null];
  readonly grips: readonly [number, number];
  readonly stoop: number;
}

/** A cowstail's device this frame: the rope it's on, or was last; how far along it, in the
 * picture's metres, sliding there from where it was; whether its cowstail is taut; where it is
 * in the world. */
interface Device {
  rope: string | null;
  param: number;
  taut: boolean;
  /** Whether it's on its rope, tied to the harness by its cowstail (not in a hand, nor racked),
   * and with the climber's weight on it. */
  onRope: boolean;
  loaded: boolean;
  readonly place: Matrix4;
}

/**
 * A climber's rope work in 3D (#329): their two cowstails, each a rope of its own in the ropes'
 * world (`RopeWorld`) from the harness's belay loop to its device, and the devices: the jumar on
 * the first, the right hand's, and a screwgate carabiner on the second, the left's, as the 2D
 * picture has them; and the figure-8 they lower on. `RopeWork` says what each hand is doing; this
 * says where. A device on its rope rides it where it goes, its weight on it, until its cowstail
 * comes taut: then it holds the rope where the cowstail reaches, the rope lifted off the snow to
 * the climber, and taut to the anchor above a climber who hangs on it or lowers on it. A clip
 * takes a device from where it hangs on the harness out to the rope in the hand; an unclip brings
 * it back. Sliding the jumar, the right hand pushes it up the rope a forearm's length and holds
 * it while the body comes up to it, and pushes again. Lowering, the rope runs through the
 * figure-8 on the belay loop to the right hand, braking it at the hip, the left on the rope
 * above; hanging, both hands are on the rope above; hauling, they pull it in, hand over hand;
 * going down easy ground, the left runs down it. A rope that held them back jerks taut.
 */
export class ClimberRopes {
  /** How long each cowstail is, from the belay loop to where it's tied to its device, in metres:
   * the jumar's an arm's length to the jumar, the carabiner's a short sling (`COWSTAIL_METRES`,
   * `SLING_METRES` of the 2D picture's figure). */
  static readonly COWSTAILS: readonly [number, number] = [0.43, 0.6];
  /** A cowstail: dynamic rope, 10 mm, 70 g a metre, its points about this far apart. */
  private static readonly COWSTAIL_RADIUS = 0.005;
  private static readonly COWSTAIL_KILOS = 0.07;
  private static readonly COWSTAIL_SPACING = 0.06;
  /** The cowstails' colours: the player's, a Sherpa's, another climber's. */
  static readonly COLOURS = { player: 0x1ea89a, sherpa: 0x4c9a2e, other: 0x8a4fc0 } as const;
  /** Where a hand rests between jobs, in the climber's frame, the right's; and how far an arm
   * reaches from its shoulder (`ClimberRig.shoulder`). */
  private static readonly REST = new Vector3(0.27, 0.9, -0.08);
  private static readonly ARM = 0.53;
  /** How far the fist, where a hand holds what it holds (`RopeBody.hand`), is from the wrist,
   * in metres; and how far up the forearm from the scanned glove's wrist the figure's goes, so
   * its cuff goes over the sleeve (`ClimberTools.TUCK`). */
  private static readonly HAND = 0.085;
  private static readonly TUCK = 0.035;
  /** How high the belay loop is over the climber's feet, in metres: where the physics has a
   * device is along the route beside the feet, and on the rope it's beside the belay loop, which
   * up a ladder is a metre higher (#329). */
  private static readonly HARNESS = 0.9;
  /** The jumar's stroke: how far up the rope from beside the belay loop the hand pushes it, to
   * the chest, how far below it the body comes before the next push, and how fast it's pushed,
   * a second. */
  private static readonly AHEAD = 0.4;
  private static readonly BEHIND = 0.05;
  private static readonly PUSH = 1.4;
  /** How long the right hand takes to lift the jumar from where it rides the rope to its stroke,
   * once the fist closes on it, in seconds. */
  private static readonly LIFT_SECONDS = 0.4;
  /** How far up its rope a jumar let go of stays ahead of where the physics has it, in metres:
   * its cam doesn't let it run down the rope, and its cowstail is slack that far. */
  private static readonly CAMMED = 0.45;
  /** How far a rope's tug jerks a device towards the climber, in metres. */
  private static readonly TUG = 0.07;
  /** How fast a device slides along its rope to where the physics has it, in metres a second at
   * the most, and how soon it gets there, in seconds: a carabiner runs along a rope as fast as a
   * climber walks, and smoothly. */
  private static readonly SLIDING = 3;
  private static readonly SLIDES_IN = 0.06;
  /** How much of a clip or an unclip a device in the hand takes to turn from how it hung on the
   * harness, or to how it hangs on the rope (`RopeWork`'s progress); and how high a hand lifts
   * it on its way, in metres. */
  private static readonly TURNING = 0.12;
  private static readonly LIFT = 0.09;
  /** How far a hand must be out to its job, 0 to 1, for it to hold the rope: until then it's on
   * its way to the rope. */
  private static readonly GRIPPED = 0.98;
  /** Bending down for the rope where it's lower than a hand reaches standing: at the most, the
   * hips so much lower and further back, in metres, and the trunk leaning so much further
   * forward, in radians, as one bends at the knees and the waist to pick a rope off the snow;
   * and how fast the body bends and straightens, a share of the most a second. */
  static readonly STOOP = { drop: 0.4, back: 0.14, lean: 1.2 } as const;
  private static readonly STOOPING = 2.6;
  /** Turning towards the rope a hand goes for, on their feet, as one does for a rope lying on
   * the other hand's side: so much of the way round to it, at the most so far, in radians, and
   * so fast, radians a second. */
  private static readonly TURN = { share: 0.7, most: 0.8, pace: 2.4 } as const;
  /** How far apart the hands on the rope above are, hanging, along it, and how far along it the
   * hand going down holds it ahead of the carabiner, in metres. */
  private static readonly ABOVE = [0.48, 0.3] as const;
  private static readonly SLIDE = 0.18;
  /** Where the hands grip a carabiner, on its spine, in its frame. */
  private static readonly CARABINER_GRIP: HardPoint = { x: -0.022, y: -0.036, z: 0 };
  /** The jumar's top hole, where it hangs from a gear loop. */
  private static readonly JUMAR_TOP: HardPoint = { x: 0.004, y: 0.083, z: 0 };
  /** Where the jumar starts its stroke, slid in the right hand: so far to the right of the belay
   * loop, in front of it, and up the way the rope goes, in metres; and how far below and above
   * the device the rope's way is taken. */
  private static readonly STROKE_ASIDE = 0.1;
  private static readonly STROKE_AHEAD = 0.12;
  private static readonly STROKE_FROM = 0.12;
  private static readonly UPWAY = 0.6;

  readonly group = new Group();
  /** Whose rope work it is, to the ropes: each climber's own. */
  private static owners = 0;
  private readonly owner = (ClimberRopes.owners += 1);
  private readonly work = new RopeWork();
  /** How many triangles each device draws. */
  private readonly sizes: {
    readonly carabiner: number;
    readonly gate: number;
    readonly jumar: number;
    readonly eight: number;
  };
  /** The left's cowstail, the carabiner's, and the right's, the jumar's. */
  private readonly cowstails: readonly [SoftRope, SoftRope];
  private readonly strands: readonly [RopeStrand, RopeStrand];
  private readonly devices: readonly [Device, Device];
  private readonly meshes: {
    readonly carabiner: Mesh;
    readonly gate: Mesh;
    readonly jumar: Mesh;
    readonly eight: Mesh;
  };
  /** Where the jumar is up its rope as the hand slides it, and whether it's being pushed. */
  private stroke = Number.NaN;
  private pushing = false;
  /** Whether the right hand holds the jumar on its rope; how far it has lifted it from where it
   * rode the rope to its stroke, 0 to 1; and where it rode, in the climber's frame, as the fist
   * closed on it. */
  private holding = false;
  private lifted = 0;
  private readonly liftedFrom = new Matrix4();
  /** How far the body is bent down for the rope, 0 to 1; and turned towards it, in radians,
   * to the left. */
  private stooping = 0;
  private turning = 0;
  private readonly turnFrom = new Quaternion();
  private readonly turnTo = new Quaternion();
  private readonly drawn: Vector3[] = [];
  private readonly scratch = new Vector3();
  private readonly other = new Vector3();
  private readonly belay = new Vector3();
  private readonly frame = new Matrix4();
  private readonly hands: [Vector3, Vector3] = [new Vector3(), new Vector3()];
  /** Where each hand last went for its job, in the climber's frame: it comes back from there. */
  private readonly lastHolds: [Vector3, Vector3] = [new Vector3(), new Vector3()];
  /** Where each hand holds the rope it's just clipped its device to, in the climber's frame, as
   * the body comes up from bending for it; and whether it does. */
  private readonly fists: [Vector3, Vector3] = [new Vector3(), new Vector3()];
  private readonly fisting: [boolean, boolean] = [false, false];
  private readonly ropePoint = new Vector3();
  /** The player's hands in the scanned glove on their devices: the left's on the carabiner, the
   * right's on the jumar; none for another climber, or without the hand's model. Which holds its
   * device this frame; and, as it was last placed, how far from its grip's middle its wrist goes
   * and which way its forearm goes from there, in the climber's frame. */
  private readonly gloveMeshes: readonly [Group, Group] | null = null;
  private readonly gloving: [boolean, boolean] = [false, false];
  private readonly toWrist: [Vector3, Vector3] = [new Vector3(), new Vector3()];
  private readonly forearms: [Vector3, Vector3] = [new Vector3(), new Vector3()];
  private readonly elbow = new Vector3();
  private readonly wrist = new Vector3();
  private readonly turnOnly = new Matrix4();
  /** The cowstail whose device bears them on the rope: the jumar's if it's on one. */
  private bearer: 0 | 1 = 1;
  private shown = true;

  constructor(
    private readonly kit: RopeKit,
    colour: number,
    gloved = false,
  ) {
    const { hardware, metal, rope, world } = kit;
    this.cowstails = [0, 1].map((side) => {
      const length = ClimberRopes.COWSTAILS[side] ?? 0.5;
      return world.rope(
        {
          laid: [
            { x: 0, y: 1, z: 0 },
            { x: length * 0.6, y: 0.8, z: 0 },
          ],
          length,
          spacing: ClimberRopes.COWSTAIL_SPACING,
          kilos: ClimberRopes.COWSTAIL_KILOS,
          radius: ClimberRopes.COWSTAIL_RADIUS,
          bend: 15,
          damping: 0.9,
          held: [true, true],
          touches: true,
        },
        true,
      );
    }) as unknown as readonly [SoftRope, SoftRope];
    this.strands = this.cowstails.map(
      (cowstail) =>
        new RopeStrand((cowstail.count - 1) * 3 + 1, ClimberRopes.COWSTAIL_RADIUS, colour, rope),
    ) as unknown as readonly [RopeStrand, RopeStrand];
    this.devices = [ClimberRopes.device(), ClimberRopes.device()];
    const mesh = (geometry: Mesh["geometry"]): Mesh => {
      const made = new Mesh(geometry, metal);
      made.matrixAutoUpdate = false;
      made.frustumCulled = false;
      return made;
    };
    this.meshes = {
      carabiner: mesh(hardware.carabiner),
      gate: mesh(hardware.gate),
      jumar: mesh(hardware.jumar),
      eight: mesh(hardware.eight),
    };
    this.group.add(
      this.strands[0].mesh,
      this.strands[1].mesh,
      this.meshes.carabiner,
      this.meshes.gate,
      this.meshes.jumar,
      this.meshes.eight,
    );
    if (gloved && kit.gloves !== undefined && kit.gloves !== null) {
      this.gloveMeshes = [kit.gloves.hand("carabiner", 0), kit.gloves.hand("jumar", 1)];
      this.group.add(...this.gloveMeshes);
    }
    const drawn = (geometry: Mesh["geometry"]): number =>
      (geometry.index?.count ?? geometry.getAttribute("position").count) / 3;
    this.sizes = {
      carabiner: drawn(hardware.carabiner),
      gate: drawn(hardware.gate),
      jumar: drawn(hardware.jumar),
      eight: drawn(hardware.eight),
    };
  }

  /** How many triangles the rope work draws now: the cowstails and the devices, if it's shown. */
  get triangles(): number {
    if (!this.shown) {
      return 0;
    }
    const { sizes } = this;
    const gloves = this.kit.gloves?.hands;
    return (
      this.strands[0].triangles +
      this.strands[1].triangles +
      sizes.carabiner +
      sizes.gate +
      sizes.jumar +
      (this.meshes.eight.visible ? sizes.eight : 0) +
      (this.gloving[0] ? (gloves?.carabiner.triangles ?? 0) : 0) +
      (this.gloving[1] ? (gloves?.jumar.triangles ?? 0) : 0)
    );
  }

  /** Whether a hand, 0 the left, 1 the right, is drawn in the scanned glove on its device this
   * frame: the figure's own is hidden. */
  gloved(side: 0 | 1): boolean {
    return this.gloving[side];
  }

  /** How far the body is turned towards the rope a hand goes for, about the vertical, in
   * radians, to the left: on top of the way it faces, from the next frame. */
  get turn(): number {
    return this.turning;
  }

  /** What the hands are doing with the rope, for a test or a story: the left's job, then the
   * right's. */
  get jobs(): readonly [HandJob, HandJob] {
    const [left, right] = this.work.both;
    return [left.job, right.job];
  }

  /** Where the devices are: the carabiner's, then the jumar's. */
  get places(): readonly [DeviceAt, DeviceAt] {
    return [this.work.carabiner, this.work.jumar];
  }

  /**
   * Before the pose, `seconds` after the last frame: what the hands do with the rope, as the
   * physics has the climber (`view`), going `way` along the route, and where each goes for it,
   * from where the ropes were last drawn; and from where it comes, in their own frame: `free`,
   * as its rung up a ladder, or else by the hip; and where the devices are drawn in the physics'
   * plane (`devices`, the carabiner's and the jumar's): between its last two steps, as the body
   * is, and as far back as a climber drawn a step behind another.
   */
  reach(
    view: ClimberView,
    body: RopeBody,
    seconds: number,
    way: 1 | -1,
    free: readonly [Reach | null, Reach | null] = [null, null],
    devices: readonly [Point | null, Point | null] = [view.secondAt, view.firstAt],
    bending = true,
  ): RopeHands {
    const first = view.first !== null;
    const second = view.second !== null;
    const able =
      !view.dead && !view.down && !view.onIce && view.carriedBy === null && view.carrying === null;
    this.work.advance({
      seconds,
      first,
      second,
      clipping: view.clipping,
      jumarHeld: view.jumarHeld,
      lowering: view.lowering,
      hanging: view.hanging || (view.falling && (first || second)),
      hauling: view.hauling && view.haulHeld,
      downhill: way < 0 && !view.falling && view.ladder === null,
      heldBack: view.heldBack !== null,
      able,
    });
    const { lines } = this.kit;
    for (const side of [0, 1] as const) {
      const rope = side === 1 ? view.first : view.second;
      const at = devices[side];
      const device = this.devices[side];
      if (rope !== null && at !== null) {
        // Where the picture's rope lay as far along the physics' chain as the physics has the
        // device, beside the belay loop (up a ladder, a metre higher than beside the feet): put
        // there as it's clipped, and sliding there smoothly after.
        const wanted = lines.param(rope, { x: at.x, y: at.y + ClimberRopes.HARNESS });
        const slid = ClimberRopes.slid(device.param, wanted, seconds);
        device.param =
          device.rope !== rope
            ? wanted
            : side === 1 && !this.holding
              ? this.cammed(rope, device.param, wanted, slid)
              : slid;
        device.rope = rope;
      }
    }
    this.bearer = first ? 1 : second ? 0 : this.bearer;
    this.slide(seconds, body);
    const holds: [Hold | null, Hold | null] = [null, null];
    const grips: [number, number] = [0, 0];
    // Where each hand goes, and how far the body bends down for it: as far as the rope it goes
    // for needs, as far on its way to it as it is; a hand holding the rope holds it where it is
    // as the body straightens.
    let bend = 0;
    let turn = 0;
    let turnShare = 0;
    const aimed: [boolean, boolean] = [false, false];
    for (const side of [0, 1] as const) {
      const hand = this.work.both[side];
      const fist = hand.job === "clip" && hand.progress >= RopeWork.CLIP_ON;
      if (fist && !this.fisting[side]) {
        this.fists[side].copy(this.lastHolds[side]);
      }
      this.fisting[side] = fist;
      if (hand.out <= 0) {
        continue;
      }
      const target = this.target(side, body, hand.job, hand.progress);
      if (target === null) {
        continue;
      }
      this.lastHolds[side].copy(body.root.worldToLocal(target.clone()));
      aimed[side] = true;
      if (bending) {
        const share = this.ropeward(side, body, hand, target, this.ropePoint);
        if (share > 0) {
          const local = body.root.worldToLocal(this.ropePoint);
          bend = Math.max(bend, ClimberRopes.stoopFor(local, side) * share);
          // Turned towards a device's rope, so much of the way round as the body faced before.
          if (
            hand.job !== "above" &&
            hand.job !== "haul" &&
            hand.job !== "slide" &&
            share > turnShare
          ) {
            const { share: round, most } = ClimberRopes.TURN;
            const bearing = Math.atan2(local.x, -local.z) - this.turning;
            turn = Math.min(Math.max(-round * bearing, -most), most) * share;
            turnShare = share;
          }
        }
      }
    }
    const most = ClimberRopes.STOOPING * seconds;
    this.stooping += Math.min(Math.max(bend - this.stooping, -most), most);
    const turning = ClimberRopes.TURN.pace * seconds;
    this.turning += Math.min(Math.max(turn - this.turning, -turning), turning);
    for (const side of [0, 1] as const) {
      const hand = this.work.both[side];
      if (hand.out <= 0) {
        continue;
      }
      const last = this.lastHolds[side];
      if (aimed[side]) {
        ClimberRopes.withinReach(last, side, this.stooping);
      }
      // The wrist, back from the fist: up the glove's forearm, as the glove was last on the
      // device in the hand; or towards the shoulder.
      const wrist = this.other;
      const gloved = this.gloving[side];
      if (gloved) {
        wrist.copy(last).add(this.toWrist[side]);
      } else {
        const shoulder = ClimberRopes.shoulderAt(this.stooping, side, wrist);
        const way = last.clone().sub(shoulder);
        wrist.copy(last).addScaledVector(way, -ClimberRopes.HAND / Math.max(way.length(), 1e-6));
      }
      const from = free[side];
      const rest =
        from === null
          ? this.scratch.copy(ClimberRopes.REST).setX(ClimberRopes.REST.x * (side * 2 - 1))
          : this.scratch.set(from.x, from.y, from.z);
      const local = rest.lerp(wrist, ClimberRopes.eased(hand.out));
      const elbow = this.forearms[side];
      holds[side] = gloved
        ? { x: local.x, y: local.y, z: local.z, elbow: { x: elbow.x, y: elbow.y, z: elbow.z } }
        : { x: local.x, y: local.y, z: local.z };
      grips[side] = hand.out;
    }
    return { holds, grips, stoop: this.stooping };
  }

  /**
   * A stance bent down for the rope, `stoop` of the way, 0 to 1: the hips lower and back, the
   * trunk leaning forward; a hand that holds nothing (`held` says which do) hanging from its
   * shoulder where it went.
   */
  static stooped(stance: Stance, stoop: number, held: readonly [boolean, boolean]): Stance {
    if (stoop <= 0) {
      return stance;
    }
    const { drop, back, lean } = ClimberRopes.STOOP;
    const wrists = stance.wrists.map((wrist, side) => {
      if (held[side] === true) {
        return wrist;
      }
      const shift = ClimberRopes.shoulderAt(stoop, side === 0 ? 0 : 1, new Vector3()).sub(
        ClimberRopes.shoulderAt(0, side === 0 ? 0 : 1, new Vector3()),
      );
      return { ...wrist, x: wrist.x + shift.x, y: wrist.y + shift.y, z: wrist.z + shift.z };
    }) as unknown as Stance["wrists"];
    return {
      ...stance,
      hips: { x: stance.hips.x, y: stance.hips.y - drop * stoop, z: stance.hips.z + back * stoop },
      lean: stance.lean + lean * stoop,
      wrists,
    };
  }

  /**
   * After the pose, before the ropes' steps: each device where the hands put it, or on its rope,
   * tied within its cowstail's reach of the belay loop, holding the rope where the cowstail
   * reaches; and each cowstail's first end at the belay loop.
   */
  hold(view: ClimberView, body: RopeBody): void {
    const { lines } = this.kit;
    body.belayLoop(this.belay);
    body.hand(0, this.hands[0]);
    body.hand(1, this.hands[1]);
    const loaded = view.hanging || view.lowering || (view.falling && !view.dead);
    this.gloving[0] = false;
    this.gloving[1] = false;
    for (const side of [0, 1] as const) {
      const device = this.devices[side];
      const at = side === 1 ? this.work.jumar : this.work.carabiner;
      const rope = device.rope === null ? null : lines.rope(device.rope);
      device.onRope = false;
      if (side === 1 && this.work.eight) {
        this.racked(side, body);
      } else if (at === "harness" || rope === null || device.rope === null) {
        this.racked(side, body);
      } else if (at === "rope" && this.taking(side) > 0) {
        this.fisted(side, rope, device, this.taking(side), body);
      } else if (at === "hand") {
        this.inHand(side, rope, device, body);
      } else if (at === "held" && this.holding) {
        this.slid(rope, device, body);
      } else {
        this.onRope(side, rope, device, loaded);
      }
    }
    this.lowering(view);
    this.ropeInHands();
    for (const cowstail of this.cowstails) {
      cowstail.end(0, this.belay);
    }
  }

  /** After the fixed lines' steps, before the cowstails': each device on its rope where the rope
   * went, and each cowstail's other end tied to its device. */
  tie(): void {
    const { lines } = this.kit;
    for (const side of [0, 1] as const) {
      const device = this.devices[side];
      const rope = device.rope === null ? null : lines.rope(device.rope);
      if (device.onRope && rope !== null) {
        this.riding(side, rope, device);
      }
      this.cowstails[side].end(1, this.tieOf(side, this.scratch));
    }
  }

  /** After the ropes' steps: each cowstail drawn where it hangs, and each device where it is. */
  draw(): void {
    if (!this.shown) {
      return;
    }
    for (const side of [0, 1] as const) {
      const cowstail = this.cowstails[side];
      const count = RopeStrand.smoothed(
        cowstail.points,
        cowstail.count,
        3,
        this.drawn,
        cowstail.bentAt,
      );
      this.strands[side].along(this.drawn, count);
    }
    const { meshes } = this;
    meshes.carabiner.matrix.copy(this.devices[0].place);
    // The gate swung in about its hinge as far as the thumb has pressed it.
    const { x, y, z } = RopeHardware.GATE_HINGE;
    meshes.gate.matrix
      .copy(this.devices[0].place)
      .multiply(this.frame.makeTranslation(x, y, z))
      .multiply(this.frame.makeRotationZ(this.work.gate * RopeHardware.GATE_OPEN))
      .multiply(this.frame.makeTranslation(-x, -y, -z));
    meshes.jumar.matrix.copy(this.devices[1].place);
    if (this.gloveMeshes !== null) {
      // The scanned glove on a device in the hand, in its shaft's frame.
      for (const side of [0, 1] as const) {
        const glove = this.gloveMeshes[side];
        glove.visible = this.gloving[side];
        if (glove.visible) {
          glove.matrix
            .copy(this.devices[side].place)
            .multiply(RopeGloves.SHAFTS[side === 0 ? "carabiner" : "jumar"]);
          glove.matrixWorldNeedsUpdate = true;
        }
      }
    }
    meshes.eight.visible = this.work.eight;
    for (const mesh of [meshes.carabiner, meshes.gate, meshes.jumar, meshes.eight]) {
      mesh.matrixWorldNeedsUpdate = true;
    }
  }

  /** Shown, or not: the climber is in a tent, their rope work put away. */
  show(shown: boolean): void {
    this.shown = shown;
    this.group.visible = shown;
    for (const cowstail of this.cowstails) {
      cowstail.live = shown;
    }
  }

  /** The jumar's stroke up the rope as the right hand slides it: pushed a forearm's length up
   * from where the physics has it, and held there, gripping, while the body comes up to it;
   * down a rope, it goes down with them. Where the hand doesn't slide it, the physics' place. */
  private slide(seconds: number, body: RopeBody): void {
    const device = this.devices[1];
    const hand = this.work.both[1];
    if (hand.job !== "jumar" || device.rope === null || hand.out < ClimberRopes.GRIPPED) {
      // Let go, the jumar stays where the hand left it, its cam holding the rope.
      if (this.holding && !Number.isNaN(this.stroke)) {
        device.param = this.stroke;
      }
      this.holding = false;
      this.lifted = 0;
      this.stroke = device.param;
      this.pushing = false;
      return;
    }
    if (!this.holding) {
      // The fist closes on it where it rides the rope: lifted from there to the stroke.
      this.holding = true;
      this.lifted = 0;
      this.liftedFrom.copy(body.root.matrixWorld).invert().multiply(device.place);
    }
    if (this.lifted < 1) {
      this.lifted = Math.min(this.lifted + seconds / ClimberRopes.LIFT_SECONDS, 1);
      this.stroke = device.param;
      this.pushing = false;
      return;
    }
    if (Number.isNaN(this.stroke)) {
      this.stroke = device.param;
    }
    const up = this.kit.lines.upper(device.rope) === 1 ? 1 : -1;
    const ahead = (this.stroke - device.param) * up;
    if (this.pushing) {
      this.stroke += up * ClimberRopes.PUSH * seconds;
      if ((this.stroke - device.param) * up >= ClimberRopes.AHEAD) {
        this.pushing = false;
      }
    } else if (ahead <= -ClimberRopes.BEHIND) {
      this.pushing = true;
    }
    const most = device.param + up * (ClimberRopes.AHEAD + 0.02);
    const least = device.param - up * (ClimberRopes.BEHIND + 0.06);
    this.stroke =
      up > 0
        ? Math.min(Math.max(this.stroke, least), most)
        : Math.max(Math.min(this.stroke, least), most);
  }

  /** Where a hand goes in the world for its job, `progress` through it: none, swinging free. */
  private target(side: 0 | 1, body: RopeBody, job: HandJob, progress: number): Vector3 | null {
    const own = job === "above" || job === "haul" || job === "slide" ? this.bearer : side;
    const device = this.devices[own];
    const rope = device.rope === null ? null : this.kit.lines.rope(device.rope);
    const target = new Vector3();
    if (job === "brake") {
      return body.root.localToWorld(target.set(0.24, 0.86, 0.1));
    }
    if (rope === null || device.rope === null) {
      return job === "clip" || job === "unclip" ? body.gearLoop(side, target) : null;
    }
    const up = this.kit.lines.upper(device.rope) === 1 ? 1 : -1;
    switch (job) {
      case "jumar": {
        const stroke = this.stroked(device.rope, body.root, true, target);
        if (this.holding && this.lifted >= 1) {
          return stroke;
        }
        // The hand goes for the jumar where it rides the rope, and lifts it from there.
        const grip = RopeHardware.JUMAR_GRIP;
        const from = this.holding
          ? this.frame.multiplyMatrices(body.root.matrixWorld, this.liftedFrom)
          : this.frame.copy(device.place);
        const on = this.other.set(grip.x, grip.y, grip.z).applyMatrix4(from);
        const share = this.holding ? ClimberRopes.eased(this.lifted) : 0;
        return target.set(
          on.x + (stroke.x - on.x) * share,
          on.y + (stroke.y - on.y) * share,
          on.z + (stroke.z - on.z) * share,
        );
      }
      case "clip":
      case "unclip": {
        const rack = body.gearLoop(side, new Vector3()).add(this.other.set(0, -0.05, 0));
        const on = this.gripOn(side, rope, device.param, body, new Vector3());
        const { CLIP_TAKEN, CLIP_ON, UNCLIP_OFF, UNCLIP_RACKED } = RopeWork;
        const rest = body.root.localToWorld(
          this.scratch.copy(ClimberRopes.REST).setX(ClimberRopes.REST.x * (side * 2 - 1)),
        );
        if (job === "clip") {
          if (progress < CLIP_TAKEN) {
            return target.lerpVectors(rest, rack, ClimberRopes.eased(progress / CLIP_TAKEN));
          }
          if (progress >= CLIP_ON) {
            // The rope in it, the hand holds it where it put it in as the body comes up.
            return body.root.localToWorld(target.copy(this.fists[side]));
          }
          const share = (progress - CLIP_TAKEN) / (CLIP_ON - CLIP_TAKEN);
          return ClimberRopes.arc(rack, on, share, target);
        }
        if (progress < UNCLIP_OFF) {
          return target.lerpVectors(rest, on, ClimberRopes.eased(progress / UNCLIP_OFF));
        }
        const share = Math.min((progress - UNCLIP_OFF) / (UNCLIP_RACKED - UNCLIP_OFF), 1);
        return ClimberRopes.arc(on, rack, share, target);
      }
      case "above":
        return rope.point(device.param + up * ClimberRopes.ABOVE[side], target);
      case "slide":
        return rope.point(device.param - up * ClimberRopes.SLIDE, target);
      case "haul": {
        // Each hand reaches down the rope and pulls it in to the chest, the two in turn.
        const turn = (this.work.haul + side * 0.5) % 1;
        const reaching = turn < 0.5 ? turn / 0.5 : 1 - (turn - 0.5) / 0.5;
        const out = rope.point(device.param - up * (0.25 + 0.4 * reaching), target);
        const chest = body.root.localToWorld(this.other.set((side * 2 - 1) * 0.12, 1.12, -0.28));
        return out.lerp(chest, turn < 0.5 ? 0 : Math.sin(Math.PI * (turn - 0.5)) * 0.6);
      }
      default:
        return null;
    }
  }

  /** Where a hand grips a device on its rope `param` metres along it, in the world. */
  private gripOn(
    side: 0 | 1,
    rope: SoftRope,
    param: number,
    body: RopeBody,
    into: Vector3,
  ): Vector3 {
    const at = rope.point(param, new Vector3());
    this.aligned(side, rope, param, at, body.belayLoop(this.other), this.frame);
    const grip = side === 1 ? RopeHardware.JUMAR_GRIP : ClimberRopes.CARABINER_GRIP;
    return into.set(grip.x, grip.y, grip.z).applyMatrix4(this.frame);
  }

  /** A device's frame on its rope at `at`, `param` metres along it: the jumar along the rope, up
   * it, its grip towards the climber at `towards`; the carabiner hanging from the rope towards
   * them, the rope through its top. */
  private aligned(
    side: 0 | 1,
    rope: SoftRope,
    param: number,
    at: Vector3,
    towards: Vector3,
    into: Matrix4,
  ): Matrix4 {
    const device = this.devices[side];
    const up = device.rope !== null && this.kit.lines.upper(device.rope) === 0 ? -1 : 1;
    const along = rope.ahead(param, new Vector3()).multiplyScalar(up);
    const out = towards.clone().sub(at);
    if (side === 1) {
      return RopeHardware.frame(at, along, out, into);
    }
    // The carabiner's long way from the rope to its sling, square to the rope through it.
    const hang = at
      .clone()
      .sub(towards)
      .addScaledVector(along, -at.clone().sub(towards).dot(along));
    if (hang.lengthSq() < 1e-8) {
      hang.set(0, 1, 0);
    }
    hang.normalize();
    return RopeHardware.frame(at, hang, new Vector3().crossVectors(hang, along), into);
  }

  /** A device hanging from its gear loop on the harness. */
  private racked(side: 0 | 1, body: RopeBody): void {
    this.rackedFrame(side, body, this.devices[side].place);
  }

  /** How a device hangs from its gear loop on the harness: the carabiner from its top bend, the
   * jumar from its top hole, its grip out from the hip. */
  private rackedFrame(side: 0 | 1, body: RopeBody, into: Matrix4): Matrix4 {
    const loop = body.gearLoop(side, new Vector3());
    const outward = body.root
      .localToWorld(new Vector3((side * 2 - 1) * 2, 1, 0))
      .sub(body.root.localToWorld(new Vector3(0, 1, 0)));
    RopeHardware.frame(loop, new Vector3(0, 1, 0), outward, into);
    if (side === 1) {
      const top = ClimberRopes.JUMAR_TOP;
      const offset = new Vector3(top.x, top.y, top.z).applyMatrix4(into).sub(loop);
      into.setPosition(loop.sub(offset));
    }
    return into;
  }

  /** A device in the hand off the rope, on its way to it or from it: its grip in the fist, its
   * top towards the rope; turning from how it hung on the harness as the hand takes it off, and
   * to how it hangs on the rope as the hand clips it on, and back the other way taking it off. */
  private inHand(side: 0 | 1, rope: SoftRope, device: Device, body: RopeBody): void {
    const hand = this.hands[side];
    const onRope = rope.point(device.param, new Vector3());
    const towards = onRope.clone().sub(hand);
    if (towards.lengthSq() < 1e-6) {
      towards.set(0, 1, 0);
    }
    const outward = new Vector3(0, 1, 0).cross(towards);
    const place = RopeHardware.frame(new Vector3(), towards, outward, device.place);
    const [racked, roped] = this.turned(side);
    const share = Math.max(racked, roped);
    const rackedAt = new Vector3();
    if (share > 0) {
      const other =
        racked > roped
          ? this.rackedFrame(side, body, this.frame)
          : this.aligned(side, rope, device.param, onRope, this.belay, this.frame);
      rackedAt.setFromMatrixPosition(other);
      this.turnFrom.setFromRotationMatrix(place);
      this.turnTo.setFromRotationMatrix(other);
      place.makeRotationFromQuaternion(this.turnFrom.slerp(this.turnTo, share));
    }
    // In the glove; or its grip in the fist, by the harness going to where it hangs from its
    // gear loop.
    if (this.glue(side, place, body)) {
      return;
    }
    const grip = side === 1 ? RopeHardware.JUMAR_GRIP : ClimberRopes.CARABINER_GRIP;
    const held = hand.clone().sub(new Vector3(grip.x, grip.y, grip.z).applyMatrix4(place));
    if (racked > roped) {
      held.lerp(rackedAt, racked);
    }
    place.setPosition(held);
  }

  /** A device in a gloved hand where the hand is (`place`, turned as it's to be): the scanned
   * glove's wrist where the figure's is, a little down its forearm. Kept for the next frame's
   * reach, in the climber's frame: how far from the grip's middle the wrist is, and the way up
   * the forearm. False if the hand isn't gloved. */
  private glue(side: 0 | 1, place: Matrix4, body: RopeBody): boolean {
    const gloves = this.kit.gloves;
    if (this.gloveMeshes === null || gloves === undefined || gloves === null) {
      return false;
    }
    const grip: RopeGrip = side === 0 ? "carabiner" : "jumar";
    const glove = gloves.glove(grip, side);
    const shaft = RopeGloves.SHAFTS[grip];
    // The glove's forearm, the figure's wrist up it, and its grip's middle, in the device's frame
    // turned as the device is in the world.
    const turn = this.turnOnly.extractRotation(place).multiply(shaft);
    const forearm = this.elbow.copy(glove.forearm).transformDirection(turn);
    const wrist = new Vector3()
      .copy(glove.wrist)
      .applyMatrix4(turn)
      .addScaledVector(forearm, ClimberRopes.TUCK);
    const middle = new Vector3().applyMatrix4(turn);
    body.forearm(side, new Vector3(), this.wrist);
    body.root.localToWorld(this.wrist);
    place.setPosition(this.wrist.sub(wrist));
    const inverse = this.turnOnly
      .copy(body.root.matrixWorld)
      .invert()
      .extractRotation(this.turnOnly);
    this.toWrist[side].copy(wrist).sub(middle).applyMatrix4(inverse);
    this.forearms[side].copy(forearm).applyMatrix4(inverse).normalize();
    this.gloving[side] = true;
    return true;
  }

  /** How far a device on its rope is in the hand, 0 to 1: from when a clip puts the rope into it
   * to the clip's end; and as an unclip's hand comes to it, until the rope's out of it. */
  private taking(side: 0 | 1): number {
    const { job, progress } = this.work.both[side];
    const { CLIP_ON, UNCLIP_OFF } = RopeWork;
    if (job === "clip") {
      return progress >= CLIP_ON ? 1 : 0;
    }
    if (job === "unclip" && progress < UNCLIP_OFF) {
      return ClimberRopes.eased(
        (progress - UNCLIP_OFF + ClimberRopes.TURNING) / ClimberRopes.TURNING,
      );
    }
    return 0;
  }

  /** A device on its rope in the hand, as a clip puts the rope into it and an unclip takes it
   * out: hanging as it hangs on the rope, `share` of the way from where it rode to its grip in
   * the fist, the rope drawn up into it there. */
  private fisted(side: 0 | 1, rope: SoftRope, device: Device, share: number, body: RopeBody): void {
    const at = rope.point(device.param, new Vector3());
    const place = this.aligned(side, rope, device.param, at, this.belay, device.place);
    if (share < 1 || !this.glue(side, place, body)) {
      const grip = side === 1 ? RopeHardware.JUMAR_GRIP : ClimberRopes.CARABINER_GRIP;
      const offset = new Vector3(grip.x, grip.y, grip.z).applyMatrix4(place).sub(at);
      place.setPosition(at.clone().lerp(this.hands[side].clone().sub(offset), share));
    }
    rope.hold(device.param, new Vector3().setFromMatrixPosition(place), new Vector3(), this.owner);
  }

  /** Where on the rope a hand's job takes it, in the world, into `into`, and how far on its way
   * there the hand is, 0 to 1: the body bends for it as far as that. A clip's hand on its way
   * from the harness, an unclip's to the device on its rope; the jumar's until it's lifted from
   * where it rode; another hand until it holds the rope. */
  private ropeward(
    side: 0 | 1,
    body: RopeBody,
    hand: HandAt,
    target: Vector3,
    into: Vector3,
  ): number {
    const { job, progress, out } = hand;
    const device = this.devices[side];
    const rope = device.rope === null ? null : this.kit.lines.rope(device.rope);
    const { CLIP_TAKEN, CLIP_ON, UNCLIP_OFF } = RopeWork;
    const eased = (share: number): number => ClimberRopes.eased(share);
    switch (job) {
      case "clip":
      case "unclip": {
        if (rope === null || progress >= (job === "clip" ? CLIP_ON : UNCLIP_OFF)) {
          return 0;
        }
        this.gripOn(side, rope, device.param, body, into);
        return job === "clip"
          ? eased((progress - CLIP_TAKEN) / (CLIP_ON - CLIP_TAKEN))
          : eased(progress / UNCLIP_OFF);
      }
      case "jumar": {
        if (this.holding && this.lifted >= 1) {
          return 0;
        }
        const from = this.holding
          ? this.frame.multiplyMatrices(body.root.matrixWorld, this.liftedFrom)
          : this.frame.copy(device.place);
        const { x, y, z } = RopeHardware.JUMAR_GRIP;
        into.set(x, y, z).applyMatrix4(from);
        return eased(out) * (this.holding ? 1 - eased(this.lifted) : 1);
      }
      default:
        into.copy(target);
        return out < ClimberRopes.GRIPPED ? eased(out) : 0;
    }
  }

  /** How far a device in the hand is turned to how it hangs on the harness, and to how it hangs
   * on the rope, each 0 to 1: just off either, and just before it's on either. */
  private turned(side: 0 | 1): readonly [number, number] {
    const { job, progress } = this.work.both[side];
    const { CLIP_TAKEN, CLIP_ON, UNCLIP_OFF, UNCLIP_RACKED } = RopeWork;
    const { TURNING } = ClimberRopes;
    const eased = (share: number): number => ClimberRopes.eased(share);
    if (job === "clip") {
      return [
        eased(1 - (progress - CLIP_TAKEN) / TURNING),
        eased((progress - CLIP_ON + TURNING) / TURNING),
      ];
    }
    if (job === "unclip") {
      return [
        eased((progress - UNCLIP_RACKED + TURNING) / TURNING),
        eased(1 - (progress - UNCLIP_OFF) / TURNING),
      ];
    }
    return [0, 0];
  }

  /** The jumar slid up the rope in the right hand: in the fist, the way the stroke goes, and the
   * rope through it, held there. */
  private slid(rope: SoftRope, device: Device, body: RopeBody): void {
    if (device.rope === null) {
      return;
    }
    const hand = this.hands[1];
    const way = this.upway(device.rope, device.param, new Vector3());
    const at = this.stroked(device.rope, body.root, false, new Vector3());
    const place = RopeHardware.frame(at, way, this.belay.clone().sub(at), device.place);
    const lifting = this.lifted < 1;
    const rode = new Vector3();
    if (lifting) {
      // Turning from how it rode the rope to the stroke's way as the hand lifts it.
      const from = this.frame.multiplyMatrices(body.root.matrixWorld, this.liftedFrom);
      rode.setFromMatrixPosition(from);
      this.turnFrom.setFromRotationMatrix(from);
      this.turnTo.setFromRotationMatrix(place);
      this.turnFrom.slerp(this.turnTo, ClimberRopes.eased(this.lifted));
      place.makeRotationFromQuaternion(this.turnFrom);
    } else {
      place.setPosition(0, 0, 0);
    }
    if (this.glue(1, place, body)) {
      // In the glove, the rope drawn through it there.
      rope.hold(this.stroke, new Vector3().setFromMatrixPosition(place), new Vector3(), this.owner);
      return;
    }
    const grip = RopeHardware.JUMAR_GRIP;
    const offset = new Vector3(grip.x, grip.y, grip.z).applyMatrix4(place);
    const wanted = hand.clone().sub(offset);
    if (lifting) {
      // Up from where it rode to the fist, as the hand pulls it up by its sling: where the
      // rope hangs out of the hand's reach too.
      wanted.lerpVectors(rode, wanted.clone(), ClimberRopes.eased(this.lifted));
    }
    const held = rope.hold(this.stroke, wanted, new Vector3(), this.owner);
    device.place.setPosition(held);
  }

  /**
   * Where the jumar is as the right hand slides it, in the world, the climber's frame `root`: in
   * front of the right hip, up the way the rope goes as far as the stroke has it; or, `grip`,
   * where the fist closes on its grip there. The way is the rope's as the physics has it, not as
   * the picture's rope hangs, which the jumar holds: so the hand doesn't chase the rope it moves.
   */
  private stroked(id: string, root: Object3D, grip: boolean, into: Vector3): Vector3 {
    const device = this.devices[1];
    const up = this.kit.lines.upper(id) === 1 ? 1 : -1;
    const way = this.upway(id, device.param, new Vector3());
    const turn = this.frame.copy(root.matrixWorld);
    const right = new Vector3().setFromMatrixColumn(turn, 0).normalize();
    const ahead = new Vector3().setFromMatrixColumn(turn, 2).normalize().negate();
    const { STROKE_FROM, STROKE_ASIDE, STROKE_AHEAD } = ClimberRopes;
    const at = into
      .copy(this.belay)
      .addScaledVector(right, STROKE_ASIDE)
      .addScaledVector(ahead, STROKE_AHEAD)
      .addScaledVector(way, STROKE_FROM + (this.stroke - device.param) * up);
    if (!grip) {
      return at;
    }
    const frame = RopeHardware.frame(at, way, this.belay.clone().sub(at), new Matrix4());
    const { x, y, z } = RopeHardware.JUMAR_GRIP;
    return into.set(x, y, z).applyMatrix4(frame);
  }

  /** The way up the rope `id` `param` metres along it, as the physics has the rope: from a
   * little below to a little above; a length of 1. */
  private upway(id: string, param: number, into: Vector3): Vector3 {
    const { lines } = this.kit;
    const up = lines.upper(id) === 1 ? 1 : -1;
    const below = lines.reference(id, param - up * ClimberRopes.UPWAY, this.other);
    lines.reference(id, param + up * ClimberRopes.UPWAY, into).sub(below);
    return into.lengthSq() > 1e-8 ? into.normalize() : into.set(0, 1, 0);
  }

  /**
   * A device on its rope, its cowstail clipped to it: tied within the cowstail's reach of the
   * belay loop, jerked closer by a tug, so it rides the rope where the rope hangs nearer and
   * holds it up where it would hang further; or, `loaded` with the climber hanging on it or
   * lowering, holding the rope taut towards where the physics has it.
   */
  private onRope(side: 0 | 1, rope: SoftRope, device: Device, loaded: boolean): void {
    if (device.rope === null) {
      return;
    }
    device.onRope = true;
    device.loaded = loaded;
    const reach = this.reachOf(side);
    if (loaded) {
      const taut = this.kit.lines.reference(device.rope, device.param, new Vector3());
      const wanted = taut.sub(this.belay).setLength(reach).add(this.belay);
      rope.hold(device.param, wanted, new Vector3(), this.owner);
      return;
    }
    rope.tether(
      device.param,
      this.belay,
      reach,
      side === 1 ? RopeHardware.JUMAR_KILOS : RopeHardware.CARABINER_KILOS,
      this.owner,
    );
  }

  /** How far a device on its rope reaches from the belay loop, in metres: its cowstail, and the
   * device to where the rope runs through it, less a tug's jerk. */
  private reachOf(side: 0 | 1): number {
    const tie = side === 1 ? RopeHardware.JUMAR_TIE : RopeHardware.CARABINER_TIE;
    return (
      ClimberRopes.COWSTAILS[side] +
      Math.hypot(tie.x, tie.y, tie.z) -
      ClimberRopes.TUG * this.work.tug
    );
  }

  /** A device riding its rope where the rope is now; its cowstail taut if it holds the rope at
   * its reach. */
  private riding(side: 0 | 1, rope: SoftRope, device: Device): void {
    const at = rope.point(device.param, new Vector3());
    device.taut = device.loaded || at.distanceTo(this.belay) > this.reachOf(side) - 0.01;
    this.aligned(side, rope, device.param, at, this.belay, device.place);
  }

  /** The jumar's place up its rope `id`, from `param`, as the physics wants it at `wanted`, `slid`
   * there as a carabiner would be: its cam doesn't let it run down the rope while its cowstail is
   * slack, as when the hand lets go of it at the top of a stroke and the body comes up to it. */
  private cammed(id: string, param: number, wanted: number, slid: number): number {
    const up = this.kit.lines.upper(id) === 1 ? 1 : -1;
    const ahead = (param - wanted) * up;
    if (ahead <= 0) {
      return slid;
    }
    const most = (Math.min(ahead, ClimberRopes.CAMMED) - ahead) * up + param;
    return up > 0 ? Math.max(most, slid) : Math.min(most, slid);
  }

  /** A device's place along its rope, `param`, slid towards `wanted` over `seconds`: smoothly,
   * and no faster than a carabiner runs along a rope. */
  private static slid(param: number, wanted: number, seconds: number): number {
    const gap = wanted - param;
    const step = gap * (1 - Math.exp(-seconds / ClimberRopes.SLIDES_IN));
    const most = ClimberRopes.SLIDING * seconds;
    return param + Math.min(Math.max(step, -most), most);
  }

  /** Lowering: the figure-8 on the belay loop, the rope through its big ring and up to the anchor
   * above, the jumar's rope's; the rope out of it to the right hand braking at the hip. */
  private lowering(view: ClimberView): void {
    const device = this.devices[1];
    const id = view.first ?? view.second;
    const rope = id === null ? null : this.kit.lines.rope(id);
    if (!this.work.eight || rope === null || id === null) {
      return;
    }
    const param = id === view.first ? device.param : this.devices[0].param;
    const up = this.kit.lines.upper(id) === 1 ? 1 : -1;
    const above = rope.point(param + up * 0.6, new Vector3());
    const hang = this.belay.clone().add(this.other.set(0, -0.05, 0));
    const eight = this.meshes.eight.matrix;
    RopeHardware.frame(hang, above.clone().sub(hang), this.hands[1].clone().sub(hang), eight);
    const big = RopeHardware.EIGHT_BIG;
    const through = new Vector3(big.x, big.y, big.z).applyMatrix4(eight);
    rope.hold(param, through, new Vector3(), this.owner);
    const brake = this.hands[1];
    rope.hold(
      param - up * (brake.distanceTo(through) * 1.1 + 0.06),
      brake,
      new Vector3(),
      this.owner,
    );
  }

  /** The hands that hold the rope itself, on it where they are: hanging, lowering, hauling,
   * running down it. */
  private ropeInHands(): void {
    const { lines } = this.kit;
    for (const side of [0, 1] as const) {
      const { job, out } = this.work.both[side];
      // A hand on its way to the rope doesn't hold it yet.
      if ((job !== "above" && job !== "haul" && job !== "slide") || out < ClimberRopes.GRIPPED) {
        continue;
      }
      const device = this.devices[this.bearer];
      if (device.rope === null) {
        continue;
      }
      const rope = lines.rope(device.rope);
      if (rope === null) {
        continue;
      }
      const up = lines.upper(device.rope) === 1 ? 1 : -1;
      const hand = this.hands[side];
      const from = rope.point(device.param, new Vector3());
      const way = job === "above" ? up : -up;
      rope.hold(
        device.param + way * (hand.distanceTo(from) * 1.04 + 0.04),
        hand,
        new Vector3(),
        this.owner,
      );
    }
  }

  /** Where a cowstail is tied to its device, in the world: or, to the figure-8 lowering. */
  private tieOf(side: 0 | 1, into: Vector3): Vector3 {
    const tie = side === 1 ? RopeHardware.JUMAR_TIE : RopeHardware.CARABINER_TIE;
    return into.set(tie.x, tie.y, tie.z).applyMatrix4(this.devices[side].place);
  }

  private static device(): Device {
    return {
      rope: null,
      param: 0,
      taut: false,
      onRope: false,
      loaded: false,
      place: new Matrix4(),
    };
  }

  /** A hand's way from one place to another, `share` along it, lifted in an arc as a hand goes
   * from the harness out to the rope: the less, the further down it goes, to a rope on the snow
   * not at all. */
  private static arc(from: Vector3, to: Vector3, share: number, into: Vector3): Vector3 {
    const eased = ClimberRopes.eased(share);
    const lift = ClimberRopes.LIFT * Math.min(Math.max(1 + (to.y - from.y) / 0.3, 0), 1);
    return into
      .lerpVectors(from, to, eased)
      .add(new Vector3(0, lift * Math.sin(Math.PI * eased), 0));
  }

  /** Where a shoulder is in the climber's frame, the body bent `stoop` of the way down. */
  private static shoulderAt(stoop: number, side: 0 | 1, into: Vector3): Vector3 {
    const { drop, back, lean } = ClimberRopes.STOOP;
    const hips = { x: 0, y: ClimberGait.HIPS - drop * stoop, z: back * stoop };
    return ClimberRig.shoulder(hips, lean * stoop, side, into);
  }

  /** How far the body bends down, 0 to 1, for a hand to reach `local`, in the climber's frame:
   * the least that brings it within the arm's reach; or, if none does, the nearest it comes. */
  private static stoopFor(local: Vector3, side: 0 | 1): number {
    const reach = ClimberRopes.ARM * 0.97;
    const at = new Vector3();
    const far = (stoop: number): number =>
      local.distanceTo(ClimberRopes.shoulderAt(stoop, side, at));
    if (far(0) <= reach) {
      return 0;
    }
    const tries = 8;
    let nearest = 0;
    let least = Infinity;
    for (let step = 1; step <= tries; step += 1) {
      const stoop = step / tries;
      const distance = far(stoop);
      if (distance <= reach) {
        // Between the last that didn't and this one, the least that does.
        let low = (step - 1) / tries;
        let high = stoop;
        for (let pass = 0; pass < 5; pass += 1) {
          const middle = (low + high) / 2;
          if (far(middle) <= reach) {
            high = middle;
          } else {
            low = middle;
          }
        }
        return high;
      }
      if (distance < least) {
        least = distance;
        nearest = stoop;
      }
    }
    return nearest;
  }

  /** A point of the climber's frame brought within the arm's reach of its shoulder, the body
   * bent `stoop` of the way down. */
  private static withinReach(local: Vector3, side: 0 | 1, stoop: number): void {
    const shoulder = ClimberRopes.shoulderAt(stoop, side, new Vector3());
    const far = local.distanceTo(shoulder);
    if (far > ClimberRopes.ARM) {
      local
        .sub(shoulder)
        .multiplyScalar(ClimberRopes.ARM / far)
        .add(shoulder);
    }
  }

  private static eased(share: number): number {
    const clamped = Math.min(Math.max(share, 0), 1);
    return clamped * clamped * (3 - 2 * clamped);
  }
}
