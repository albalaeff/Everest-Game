import { Group, Matrix4, Mesh, Vector3 } from "three";
import type { Material, Object3D } from "three";

import type { ClimberView } from "../physics";
import type { Reach } from "./climber-gait";
import type { FixedLines } from "./fixed-lines";
import { RopeHardware } from "./rope-hardware";
import type { HardPoint } from "./rope-hardware";
import { RopeStrand } from "./rope-strand";
import { RopeWork } from "./rope-work";
import type { DeviceAt, HandJob } from "./rope-work";
import type { RopeWorld } from "./rope-world";
import type { SoftRope } from "./soft-rope";

/** What a climber's rope work is drawn on: their figure, posed. `ClimberFigure` is one. */
export interface RopeBody {
  readonly root: Object3D;
  hand(side: 0 | 1, into: Vector3): Vector3;
  belayLoop(into: Vector3): Vector3;
  gearLoop(side: 0 | 1, into: Vector3): Vector3;
}

/** What the climbers' rope work is made of, shared by all of them: the hardware's shapes, its
 * metal, and how a rope is drawn. */
export interface RopeKit {
  readonly hardware: RopeHardware;
  readonly metal: Material;
  readonly rope: Material;
  readonly world: RopeWorld;
  readonly lines: FixedLines;
}

/** Where each hand goes for the rope work this frame, in the climber's own frame, or nowhere
 * (it swings as the gait has it); and how hard each grips, 0 to 1: the left, then the right. */
export interface RopeHands {
  readonly holds: readonly [Reach | null, Reach | null];
  readonly grips: readonly [number, number];
}

/** A cowstail's device this frame: the rope it's on, or was last; how far along it, in the
 * picture's metres; whether its cowstail is taut; where it is in the world. */
interface Device {
  rope: string | null;
  param: number;
  /** How far along the physics has it, mapped onto the picture's rope, at the last frame. */
  mapped: number;
  taut: boolean;
  /** Whether it rides the rope where the rope goes, held by nothing but its own weight. */
  riding: boolean;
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
  /** Where a hand rests between jobs, and the shoulder it reaches from, in the climber's frame,
   * the right's; and how far an arm reaches. */
  private static readonly REST = new Vector3(0.27, 0.9, -0.08);
  private static readonly SHOULDER = new Vector3(0.19, 1.43, 0.03);
  private static readonly ARM = 0.53;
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
  /** How far a cowstail comes in from taut before it lets the rope go again, in metres, and how
   * far a rope's tug jerks a device towards the climber. */
  private static readonly SLACK = 0.06;
  private static readonly TUG = 0.07;
  /** How far apart the hands on the rope above are, hanging, along it, and how far along it the
   * hand going down holds it ahead of the carabiner, in metres. */
  private static readonly ABOVE = [0.48, 0.3] as const;
  private static readonly SLIDE = 0.18;
  /** Where the hands grip a carabiner, on its spine, in its frame. */
  private static readonly CARABINER_GRIP: HardPoint = { x: -0.022, y: -0.036, z: 0 };
  /** The jumar's top hole, where it hangs from a gear loop. */
  private static readonly JUMAR_TOP: HardPoint = { x: 0.004, y: 0.083, z: 0 };

  readonly group = new Group();
  private readonly work = new RopeWork();
  /** How many triangles each device draws. */
  private readonly sizes: {
    readonly carabiner: number;
    readonly jumar: number;
    readonly eight: number;
  };
  /** The left's cowstail, the carabiner's, and the right's, the jumar's. */
  private readonly cowstails: readonly [SoftRope, SoftRope];
  private readonly strands: readonly [RopeStrand, RopeStrand];
  private readonly devices: readonly [Device, Device];
  private readonly meshes: { readonly carabiner: Mesh; readonly jumar: Mesh; readonly eight: Mesh };
  /** Where the jumar is up its rope as the hand slides it, and whether it's being pushed. */
  private stroke = Number.NaN;
  private pushing = false;
  private readonly drawn: Vector3[] = [];
  private readonly scratch = new Vector3();
  private readonly other = new Vector3();
  private readonly belay = new Vector3();
  private readonly frame = new Matrix4();
  private readonly hands: [Vector3, Vector3] = [new Vector3(), new Vector3()];
  /** Where each hand last went for its job, in the climber's frame: it comes back from there. */
  private readonly lastHolds: [Vector3, Vector3] = [new Vector3(), new Vector3()];
  /** The cowstail whose device bears them on the rope: the jumar's if it's on one. */
  private bearer: 0 | 1 = 1;
  private shown = true;

  constructor(
    private readonly kit: RopeKit,
    colour: number,
  ) {
    const { hardware, metal, rope, world } = kit;
    this.cowstails = [0, 1].map((side) => {
      const length = ClimberRopes.COWSTAILS[side] ?? 0.5;
      return world.rope({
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
      });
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
      jumar: mesh(hardware.jumar),
      eight: mesh(hardware.eight),
    };
    this.group.add(
      this.strands[0].mesh,
      this.strands[1].mesh,
      this.meshes.carabiner,
      this.meshes.jumar,
      this.meshes.eight,
    );
    const drawn = (geometry: Mesh["geometry"]): number =>
      (geometry.index?.count ?? geometry.getAttribute("position").count) / 3;
    this.sizes = {
      carabiner: drawn(hardware.carabiner),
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
    return (
      this.strands[0].triangles +
      this.strands[1].triangles +
      sizes.carabiner +
      sizes.jumar +
      (this.meshes.eight.visible ? sizes.eight : 0)
    );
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
   * as its rung up a ladder, or else by the hip.
   */
  reach(
    view: ClimberView,
    body: RopeBody,
    seconds: number,
    way: 1 | -1,
    free: readonly [Reach | null, Reach | null] = [null, null],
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
      const at = side === 1 ? view.firstAt : view.secondAt;
      const device = this.devices[side];
      if (rope !== null && at !== null) {
        // Where the rope lies nearest where the physics has the device, at the belay loop's
        // height: found along the whole rope as it's clipped, and after that moved on as far as
        // the physics moves it, a taut cowstail's device holding the rope where it does.
        const beside = { x: at.x, y: at.y + ClimberRopes.HARNESS };
        const mapped = lines.param(rope, beside);
        if (device.rope !== rope) {
          device.param = lines.along(rope, beside, null);
        } else {
          const moved = device.param + mapped - device.mapped;
          device.param = device.taut ? moved : lines.along(rope, beside, moved);
        }
        device.rope = rope;
        device.mapped = mapped;
      }
    }
    this.bearer = first ? 1 : second ? 0 : this.bearer;
    this.slide(seconds);
    const holds: [Reach | null, Reach | null] = [null, null];
    const grips: [number, number] = [0, 0];
    for (const side of [0, 1] as const) {
      const hand = this.work.both[side];
      if (hand.out <= 0) {
        continue;
      }
      const last = this.lastHolds[side];
      const target = this.target(side, body, hand.job, hand.progress);
      if (target !== null) {
        last.copy(body.root.worldToLocal(target));
        ClimberRopes.withinReach(last, side);
      }
      const from = free[side];
      const rest =
        from === null
          ? this.scratch.copy(ClimberRopes.REST).setX(ClimberRopes.REST.x * (side * 2 - 1))
          : this.scratch.set(from.x, from.y, from.z);
      const local = rest.lerp(last, ClimberRopes.eased(hand.out));
      holds[side] = { x: local.x, y: local.y, z: local.z };
      grips[side] = hand.out;
    }
    return { holds, grips };
  }

  /**
   * After the pose: each device where the hands and the cowstails put it, holding its rope
   * where it does; each cowstail's ends held at the belay loop and at its device.
   */
  hold(view: ClimberView, body: RopeBody): void {
    const { lines } = this.kit;
    body.belayLoop(this.belay);
    body.hand(0, this.hands[0]);
    body.hand(1, this.hands[1]);
    const loaded = view.hanging || view.lowering || (view.falling && !view.dead);
    for (const side of [0, 1] as const) {
      const device = this.devices[side];
      const at = side === 1 ? this.work.jumar : this.work.carabiner;
      const rope = device.rope === null ? null : lines.rope(device.rope);
      device.riding = false;
      if (side === 1 && this.work.eight) {
        this.racked(side, body);
      } else if (at === "harness" || rope === null || device.rope === null) {
        this.racked(side, body);
      } else if (at === "hand") {
        this.inHand(side, rope, device);
      } else if (at === "held") {
        this.slid(rope, device);
      } else {
        this.onRope(side, rope, device, loaded);
      }
    }
    this.lowering(view);
    this.ropeInHands();
    for (const side of [0, 1] as const) {
      const cowstail = this.cowstails[side];
      cowstail.end(0, this.belay);
      cowstail.end(1, this.tie(side, this.scratch));
    }
  }

  /** After the ropes' steps: each cowstail drawn where it hangs, and each device where it is, one
   * riding its rope where the rope went. */
  draw(): void {
    if (!this.shown) {
      return;
    }
    const { lines } = this.kit;
    for (const side of [0, 1] as const) {
      const device = this.devices[side];
      const rope = device.rope === null ? null : lines.rope(device.rope);
      if (device.riding && rope !== null) {
        this.riding(side, rope, device);
      }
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
    this.meshes.carabiner.matrix.copy(this.devices[0].place);
    this.meshes.jumar.matrix.copy(this.devices[1].place);
    this.meshes.eight.visible = this.work.eight;
    for (const mesh of [this.meshes.carabiner, this.meshes.jumar, this.meshes.eight]) {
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
  private slide(seconds: number): void {
    const device = this.devices[1];
    const job = this.work.both[1].job;
    if (job !== "jumar" || device.rope === null) {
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
      case "jumar":
        return this.gripOn(1, rope, this.stroke, body, target);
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
          const share = Math.min((progress - CLIP_TAKEN) / (CLIP_ON - CLIP_TAKEN), 1);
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

  /** A device hanging from its gear loop on the harness: the carabiner from its top bend, the
   * jumar from its top hole, its grip out from the hip. */
  private racked(side: 0 | 1, body: RopeBody): void {
    const loop = body.gearLoop(side, new Vector3());
    const outward = body.root
      .localToWorld(new Vector3((side * 2 - 1) * 2, 1, 0))
      .sub(body.root.localToWorld(new Vector3(0, 1, 0)));
    const place = this.devices[side].place;
    RopeHardware.frame(loop, new Vector3(0, 1, 0), outward, place);
    if (side === 1) {
      const top = ClimberRopes.JUMAR_TOP;
      const offset = new Vector3(top.x, top.y, top.z).applyMatrix4(place).sub(loop);
      place.setPosition(loop.sub(offset));
    }
  }

  /** A device in the hand off the rope, on its way to it or from it: its grip in the fist, its
   * top towards the rope. */
  private inHand(side: 0 | 1, rope: SoftRope, device: Device): void {
    const hand = this.hands[side];
    const onRope = rope.point(device.param, new Vector3());
    const towards = onRope.sub(hand);
    if (towards.lengthSq() < 1e-6) {
      towards.set(0, 1, 0);
    }
    const outward = new Vector3(0, 1, 0).cross(towards).normalize();
    RopeHardware.frame(new Vector3(), towards, outward, device.place);
    const grip = side === 1 ? RopeHardware.JUMAR_GRIP : ClimberRopes.CARABINER_GRIP;
    const offset = new Vector3(grip.x, grip.y, grip.z).applyMatrix4(device.place);
    device.place.setPosition(hand.clone().sub(offset));
  }

  /** The jumar slid up the rope in the right hand: the rope through it where the fist holds it. */
  private slid(rope: SoftRope, device: Device): void {
    const hand = this.hands[1];
    const at = rope.point(this.stroke, new Vector3());
    this.aligned(1, rope, this.stroke, at, this.belay, device.place);
    const grip = RopeHardware.JUMAR_GRIP;
    const offset = new Vector3(grip.x, grip.y, grip.z).applyMatrix4(device.place).sub(at);
    const wanted = hand.clone().sub(offset);
    const held = rope.hold(this.stroke, wanted, new Vector3());
    device.place.setPosition(held);
  }

  /**
   * A device on its rope, its cowstail clipped to it: riding the rope where it goes while its
   * cowstail's slack; where the cowstail's taut, as it comes taut away from where the physics
   * has the rope, or `loaded` with the climber hanging on it or lowering, holding the rope
   * where the cowstail reaches, jerked closer by a tug.
   */
  private onRope(side: 0 | 1, rope: SoftRope, device: Device, loaded: boolean): void {
    if (device.rope === null) {
      return;
    }
    const tie = side === 1 ? RopeHardware.JUMAR_TIE : RopeHardware.CARABINER_TIE;
    const reach = ClimberRopes.COWSTAILS[side] + Math.hypot(tie.x, tie.y, tie.z);
    // Where the rope lies, or, with the climber's weight on it, where the physics has it taut.
    const lying = loaded
      ? this.kit.lines.reference(device.rope, device.mapped, new Vector3())
      : rope.point(device.param, new Vector3());
    const far = lying.distanceTo(this.belay);
    device.taut = loaded || far > reach || (device.taut && far > reach - ClimberRopes.SLACK);
    if (!device.taut) {
      device.riding = true;
      rope.weigh(
        device.param,
        side === 1 ? RopeHardware.JUMAR_KILOS : RopeHardware.CARABINER_KILOS,
      );
      this.riding(side, rope, device);
      return;
    }
    const pulled = reach - ClimberRopes.TUG * this.work.tug;
    const wanted = lying.sub(this.belay).setLength(pulled).add(this.belay);
    const held = rope.hold(device.param, wanted, new Vector3());
    this.aligned(side, rope, device.param, held, this.belay, device.place);
  }

  /** A device riding its rope where the rope is now. */
  private riding(side: 0 | 1, rope: SoftRope, device: Device): void {
    const at = rope.point(device.param, new Vector3());
    this.aligned(side, rope, device.param, at, this.belay, device.place);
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
    rope.hold(param, through, new Vector3());
    const brake = this.hands[1];
    rope.hold(param - up * (brake.distanceTo(through) * 1.1 + 0.06), brake, new Vector3());
  }

  /** The hands that hold the rope itself, on it where they are: hanging, lowering, hauling,
   * running down it. */
  private ropeInHands(): void {
    const { lines } = this.kit;
    for (const side of [0, 1] as const) {
      const { job } = this.work.both[side];
      if (job !== "above" && job !== "haul" && job !== "slide") {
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
      rope.hold(device.param + way * (hand.distanceTo(from) * 1.04 + 0.04), hand, new Vector3());
    }
  }

  /** Where a cowstail is tied to its device, in the world: or, to the figure-8 lowering. */
  private tie(side: 0 | 1, into: Vector3): Vector3 {
    const tie = side === 1 ? RopeHardware.JUMAR_TIE : RopeHardware.CARABINER_TIE;
    return into.set(tie.x, tie.y, tie.z).applyMatrix4(this.devices[side].place);
  }

  private static device(): Device {
    return { rope: null, param: 0, mapped: 0, taut: false, riding: false, place: new Matrix4() };
  }

  /** A hand's way from one place to another, `share` along it, lifted in an arc as a hand goes
   * from the harness out to the rope. */
  private static arc(from: Vector3, to: Vector3, share: number, into: Vector3): Vector3 {
    const eased = ClimberRopes.eased(share);
    return into
      .lerpVectors(from, to, eased)
      .add(new Vector3(0, 0.09 * Math.sin(Math.PI * eased), 0));
  }

  /** A point of the climber's frame brought within the arm's reach of its shoulder. */
  private static withinReach(local: Vector3, side: 0 | 1): void {
    const shoulder = ClimberRopes.SHOULDER.clone().setX(ClimberRopes.SHOULDER.x * (side * 2 - 1));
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
