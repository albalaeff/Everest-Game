import { Group, Mesh, Vector3 } from "three";
import type { BufferGeometry, Material } from "three";

import type { ClimberView, Point } from "../physics";
import { RopeGive } from "../rendering/rope-give";
import type { SceneWorld } from "../rendering/slope-scene";
import { SteppedPoints } from "../rendering/stepped-points";
import type { BetweenSteps } from "../rendering/stepped-points";
import type { ClimberId } from "../simulation";
import { ClimberFigure } from "./climber-figure";
import type { Face } from "./climber-figure";
import { ClimberGait } from "./climber-gait";
import type { GearModels } from "./gear-models";
import type { GaitMode, Reach, Stance } from "./climber-gait";
import { RopeHardware } from "./rope-hardware";
import type { RopeHold } from "./rope-line";
import { RopeStrand } from "./rope-strand";
import { RopeWork } from "./rope-work";
import type { DeviceAt, Hand } from "./rope-work";
import type { RouteKit } from "./route-kit";
import { SunShadows } from "./sun-shadows";
import type { Spot, Trail } from "./trail";

/** A climber's rope gear in the picture (#329): the cowstails, the jumar on the first and the
 * screwgate carabiner on the second, the figure-8 for lowering, and where each device was last
 * on the rope, in the world: one unclipped is taken back to the harness from there. */
interface RopeKitOn {
  readonly cowstails: readonly [RopeStrand, RopeStrand];
  readonly jumar: Mesh;
  readonly carabiner: Mesh;
  readonly eight: Mesh;
  readonly work: RopeWork;
  readonly give: RopeGive;
  readonly lastOn: readonly [Vector3, Vector3];
  /** How far through its strokes the jumar is, a stroke a stride. */
  stroke: number;
}

/** One climber of the picture: their figure, their steps, their rope gear and what the last
 * frame left. */
interface Drawn {
  readonly id: ClimberId;
  readonly figure: ClimberFigure;
  readonly gait: ClimberGait;
  readonly rope: RopeKitOn;
  heading: number;
  way: 1 | -1;
  /** The way along the route they're going, as the player looks: on a wall the body faces the
   * ice whichever way they go on it, up or down. */
  going: 1 | -1;
  last: Point | null;
}

/**
 * The climbers in the 3D picture: each one's figure stood where the physics has them, between
 * its last two steps, turned the way they go, and walked by how far they went since the last
 * frame. On a ladder up a wall, or on a face, they turn to face the ice; hanging, they hang;
 * down, they lie. The player's own figure is the body they look down at, and their eyes are its
 * eyes.
 *
 * Their rope work (#329) is seen done by hand (`RopeWork`): the right hand takes the jumar off
 * the harness and clips it to the rope, the left the carabiner, and an unclipped one goes back to
 * the harness; the right hand slides the jumar up the rope in strokes, pulling on it up steep
 * ground; lowering down a step, the figure-8 is on the harness, the left hand on the rope above
 * it and the right braking below; hanging, both hands are on the rope above them, the rope gives
 * under them and they bob on it (`RopeGive`); going down easy ground the left hand has the rope
 * round its arm; a rope that holds them back tugs them. Each cowstail runs from the harness's belay
 * loop to its device, a length of dynamic rope, slack or straight. Each device holds the fixed
 * line where it is (`holds`), for the line to be drawn through it.
 */
export class Climbers {
  /** How far a climber on a wall stands off from it, in metres, and how fast a body turns. */
  private static readonly OFF_THE_WALL = 0.34;
  private static readonly TURN = 7;
  /** How far in a frame is a climber put somewhere, not walked there, in metres. */
  private static readonly JUMP = 1.5;
  private static readonly COWSTAIL_POINTS = 12;
  /** The cowstails: how long each is from the belay loop to its device's hole, and the jumar's
   * and the carabiner's own length on top, so a device is no further from the harness than the
   * physics' reach lets it be (`technique.cowstail-reach`, 0.8 m), and how thick: 10 mm dynamic
   * rope. */
  private static readonly COWSTAIL = { jumar: 0.62, carabiner: 0.56, radius: 0.005 };
  /** How near another climber the player is stood aside, and how far aside, in metres. */
  private static readonly ELBOW_ROOM = 0.7;
  /** How far off another climber is drawn with the coarse figure, and how near one looks at
   * the player, in metres. */
  private static readonly FAR_OFF = 16;
  private static readonly NEAR_BY = 6;
  /** The cowstails' colours, none a fixed line's: the player's teal, the Sherpa's green, the
   * others' purple. */
  private static readonly COWSTAILS = { player: 0x1ea89a, sherpa: 0x4c9a2e, other: 0x8a4fc0 };
  /** How far back a rope's tug throws a climber, and how far a climber pulling up a steep rope
   * leans into it, at the most. */
  private static readonly TUG_METRES = 0.06;
  /** Up steep ground the arm pulls on the jumar between its strokes (#232): from what steepness,
   * as a sine, and at what steepness with all it does; a stroke's push is its share of it. */
  private static readonly PULL = { from: 0.17, whole: 0.7 };
  /** How far a body lowering down a step on the rope turns from the ice, at the most, in
   * radians. */
  private static readonly ROPE_TURN = 0.75;
  /** How far round a head turns on the neck, either way, in radians. */
  private static readonly NECK_TURN = 1.4;
  private static readonly PUSH = 0.7;

  readonly group = new Group();
  /** Where each climber's gear holds each fixed line this frame, by the rope's id. */
  readonly holds = new Map<string, RopeHold[]>();
  private readonly drawn: readonly Drawn[];
  private readonly points = new SteppedPoints();
  private readonly feet = new Vector3();
  /** Where the player's eyes were last drawn: those near look at them. */
  private readonly seen = new Vector3(Number.NaN, 0, 0);
  private readonly scratch = new Vector3();
  private readonly belay = new Vector3();
  private readonly hand = new Vector3();
  private readonly onRope = new Vector3();
  private readonly way3 = new Vector3();
  private readonly frameX = new Vector3();
  private readonly frameY = new Vector3();
  private readonly frameZ = new Vector3();
  private readonly chain: Vector3[] = Array.from(
    { length: Climbers.COWSTAIL_POINTS },
    () => new Vector3(),
  );

  constructor(
    private readonly world: SceneWorld,
    private readonly trail: Trail,
    private readonly kit: RouteKit,
    rope: Material,
    figures: Material,
    faces: { readonly sherpa: Face | null; readonly other: Face | null } = {
      sherpa: null,
      other: null,
    },
    gear: GearModels | null = null,
    metal: Material = rope,
  ) {
    const hardware = new RopeHardware();
    this.drawn = world.climbers.map((id) => {
      const sherpa = world.npcs.includes(id);
      const own = id === world.player;
      const outfit = own
        ? ClimberFigure.PLAYER
        : sherpa
          ? ClimberFigure.SHERPA
          : ClimberFigure.OTHER;
      const face = own ? null : outfit === ClimberFigure.SHERPA ? faces.sherpa : faces.other;
      const figure = new ClimberFigure(outfit, figures, own, face, gear);
      const colour = own
        ? Climbers.COWSTAILS.player
        : sherpa
          ? Climbers.COWSTAILS.sherpa
          : Climbers.COWSTAILS.other;
      const cowstails = [0, 1].map(
        () => new RopeStrand(Climbers.COWSTAIL_POINTS, Climbers.COWSTAIL.radius, colour, rope),
      );
      const [first, second] = cowstails;
      if (first === undefined || second === undefined) {
        throw new RangeError("A climber has two cowstails");
      }
      const device = (geometry: BufferGeometry): Mesh => {
        const mesh = new Mesh(geometry, metal);
        mesh.matrixAutoUpdate = false;
        mesh.frustumCulled = false;
        mesh.layers.set(SunShadows.CLIMBERS);
        return mesh;
      };
      const ropeKit: RopeKitOn = {
        cowstails: [first, second],
        jumar: device(hardware.jumar),
        carabiner: device(hardware.carabiner),
        eight: device(hardware.eight),
        work: new RopeWork(),
        give: new RopeGive(world.ropeStretch),
        lastOn: [new Vector3(), new Vector3()],
        stroke: 0,
      };
      this.group.add(
        figure.root,
        first.mesh,
        second.mesh,
        ropeKit.jumar,
        ropeKit.carabiner,
        ropeKit.eight,
      );
      return {
        id,
        figure,
        gait: new ClimberGait(),
        rope: ropeKit,
        heading: 0,
        way: 1,
        going: 1,
        last: null,
      };
    });
  }

  /** A frame: every climber where they're drawn between the last two steps, in their stance.
   * `lookYaw` is where the player's head is turned, about the vertical; `own` is the player's
   * body where the way into a tent or out of it has it, if it does (#314). */
  update(
    seconds: number,
    between: BetweenSteps,
    lookYaw: number,
    own: { readonly at: Spot; readonly heading: number; readonly stance: Stance } | null = null,
  ): void {
    const { physics, player } = this.world;
    const views = this.drawn.map(({ id }) => physics.climber(id));
    this.points.follow(views, between);
    for (const held of this.holds.values()) {
      held.length = 0;
    }
    for (const [index, drawn] of this.drawn.entries()) {
      const view = views[index];
      if (view === undefined) {
        continue;
      }
      const at = { x: this.points.x(index), y: this.points.y(index) };
      if (drawn.id === player && own !== null) {
        this.placeOwn(drawn, own, at, seconds);
        continue;
      }
      const mode = this.mode(view);
      const up = this.trail.heading(at.x);
      if (drawn.id === player) {
        // The player goes the way they look along the route, with some give, so a glance
        // sideways doesn't turn them round.
        const along = Math.cos(lookYaw - up);
        drawn.going = along > 0.25 ? 1 : along < -0.25 ? -1 : drawn.going;
      }
      if (mode === "upright") {
        drawn.way = this.wallWay(drawn.id, view);
      } else if (drawn.id === player) {
        // The player's body faces the way they go.
        drawn.way = drawn.going;
      } else {
        drawn.way = view.facing;
      }
      let wanted = up + (drawn.way > 0 ? 0 : Math.PI);
      if (drawn.id === player && view.lowering) {
        // Going down a step on the rope, the body turns from the ice toward where they look, to
        // see down past the hip, as a climber on a rope does.
        const looked = Math.atan2(Math.sin(lookYaw - wanted), Math.cos(lookYaw - wanted));
        wanted += Math.min(Math.max(looked * 0.5, -Climbers.ROPE_TURN), Climbers.ROPE_TURN);
      }
      const off = Math.atan2(Math.sin(wanted - drawn.heading), Math.cos(wanted - drawn.heading));
      drawn.heading += drawn.last === null ? off : off * Math.min(seconds * Climbers.TURN, 1);

      const { last } = drawn;
      const dx = last === null ? 0 : at.x - last.x;
      const dy = last === null ? 0 : at.y - last.y;
      const far = Math.hypot(dx, dy);
      const forwards =
        mode === "upright" ? Math.sign(dy) : Math.sign(dx * drawn.way) || Math.sign(dy);
      const metres = far > Climbers.JUMP ? 0 : far * forwards;
      drawn.last = at;

      // Nobody stands inside anybody: one who has come up beside the player stands a step to
      // the left of the trail, off the rope's side.
      const self = views[this.drawn.findIndex(({ id }) => id === player)];
      const beside =
        drawn.id !== player &&
        self !== undefined &&
        Math.hypot(at.x - self.x, at.y - self.y) < Climbers.ELBOW_ROOM
          ? -Climbers.ELBOW_ROOM
          : 0;
      const place = this.trail.place(at, beside);
      const ropeWork = this.ropeWork(drawn, view, mode, seconds, metres);
      const back =
        (mode === "upright"
          ? Climbers.OFF_THE_WALL
          : mode === "ground"
            ? this.offAWall(physics.along(drawn.id), drawn.way, view)
            : 0) +
        Climbers.TUG_METRES * drawn.rope.work.tug;
      const lying = mode === "down" ? 1 : 0;
      drawn.figure.place(
        place.x + Math.sin(drawn.heading) * back,
        place.y - drawn.rope.give.metres,
        place.z + Math.cos(drawn.heading) * back,
        drawn.heading,
        lying,
      );
      drawn.figure.root.updateMatrixWorld(true);
      const along = physics.along(drawn.id);
      const { way } = drawn;
      const ground = (ahead: number): number =>
        physics.terrain.point(along + way * ahead).y - view.y;
      const stepped = drawn.gait.step({ metres, seconds, mode, ground });
      const stance = this.handsOnTheRope(drawn, view, stepped, ropeWork);
      // Far off, the coarse figure; near, a climber looks at the player.
      const away = Number.isNaN(this.seen.x)
        ? 0
        : this.scratch.set(place.x, place.y, place.z).distanceTo(this.seen);
      drawn.figure.detail(drawn.id === player || away < Climbers.FAR_OFF);
      const looking = drawn.id !== player && away < Climbers.NEAR_BY && !Number.isNaN(this.seen.x);
      const holding = mode === "across" || mode === "upright" || mode === "hanging";
      const [left, right] = drawn.rope.work.both;
      drawn.figure.pose(stance, seconds, looking ? this.seen : null, [
        holding || left.out > 0.5 ? 1 : 0,
        holding || right.out > 0.5 ? 1 : 0,
      ]);
      this.placeGear(drawn, view, ropeWork.load);
      if (drawn.id === player) {
        this.feet.set(place.x, place.y, place.z);
      }
    }
  }

  /** The player's body where the way into a tent has it, `seconds` after the last frame: its
   * stance, and no rope gear in sight. */
  private placeOwn(
    drawn: Drawn,
    own: { readonly at: Spot; readonly heading: number; readonly stance: Stance },
    at: Point,
    seconds: number,
  ): void {
    drawn.heading = own.heading;
    drawn.last = at;
    drawn.figure.place(own.at.x, own.at.y, own.at.z, own.heading, 0);
    drawn.figure.root.updateMatrixWorld(true);
    drawn.figure.pose(own.stance, seconds);
    const { rope } = drawn;
    for (const part of [
      ...rope.cowstails.map((tube) => tube.mesh),
      rope.jumar,
      rope.carabiner,
      rope.eight,
    ]) {
      part.visible = false;
    }
    this.feet.set(own.at.x, own.at.y, own.at.z);
  }

  /** How many triangles the climbers' figures draw, each near. */
  get triangles(): number {
    return this.drawn.reduce((sum, { figure }) => sum + figure.triangles, 0);
  }

  /** The way the player's body faces about the vertical, as last drawn. */
  get playerHeading(): number {
    return this.drawn.find(({ id }) => id === this.world.player)?.heading ?? 0;
  }

  /** Where the player's feet are in the world, as last drawn. */
  get playerFeet(): Vector3 {
    return this.feet;
  }

  /** The way the player's body faces along the route: 1 up it, −1 down; on a wall or a face,
   * the way to the ice. */
  get playerFacing(): 1 | -1 {
    return this.drawn.find(({ id }) => id === this.world.player)?.way ?? 1;
  }

  /** The way the player goes along the route, as they look: 1 up it, −1 down. Their body faces
   * it, but on a wall, or a face, where it faces the ice either way: a push forward lowers them
   * down a step they look down, as it climbs a ladder they look up. */
  get playerWay(): 1 | -1 {
    return this.drawn.find(({ id }) => id === this.world.player)?.going ?? 1;
  }

  /** What the player's hands are doing with the rope, left then right, and where the jumar and
   * the carabiner are: for the page's stories. */
  get playerRope(): {
    readonly hands: readonly [Hand, Hand];
    readonly jumar: DeviceAt;
    readonly carabiner: DeviceAt;
  } | null {
    const own = this.drawn.find(({ id }) => id === this.world.player);
    if (own === undefined) {
      return null;
    }
    const { work } = own.rope;
    return { hands: work.both, jumar: work.jumar, carabiner: work.carabiner };
  }

  /** Where the player's eyes are in the world, the head turned to `yaw` about the vertical and
   * tipped `pitch`. */
  eyes(yaw: number, pitch: number, into: Vector3): Vector3 {
    const own = this.drawn.find(({ id }) => id === this.world.player);
    // A head turns so far on the neck and no further: looking further round, the eyes stay
    // where it's turned them, and only the look goes on, over the shoulder.
    const turned =
      own === undefined ? 0 : Math.atan2(Math.sin(yaw - own.heading), Math.cos(yaw - own.heading));
    const neck = Math.min(Math.max(turned, -Climbers.NECK_TURN), Climbers.NECK_TURN);
    const eyes = own === undefined ? into.copy(this.feet) : own.figure.eyes(neck, pitch, into);
    this.seen.copy(eyes);
    return eyes;
  }

  /** The rope work a frame on, from what the physics has the climber doing: and the weight on
   * the rope, all of it hanging or lowering, and on the jumar the arm's pull up steep ground
   * between its strokes (#232), which the rope's give follows. */
  private ropeWork(
    drawn: Drawn,
    view: ClimberView,
    mode: GaitMode,
    seconds: number,
    metres: number,
  ): { readonly load: number } {
    const { rope } = drawn;
    const clipped = view.first !== null || view.second !== null;
    const hanging = !view.dead && clipped && (view.hanging || view.hauled);
    const able = !view.dead && !view.down;
    rope.work.advance({
      seconds,
      first: view.first !== null,
      second: view.second !== null,
      clipping: view.clipping,
      jumarHeld: view.jumarHeld && !view.falling,
      lowering: view.lowering,
      hanging,
      hauling: view.haulHeld && !view.falling && able && clipped,
      downhill: mode === "ground" && view.moving && drawn.way < 0 && !view.lowering,
      heldBack: view.heldBack !== null,
      able,
    });
    const weighted = hanging || view.lowering;
    // The jumar's strokes go with the strides: a push up the rope, then a grip and a pull.
    rope.stroke = (rope.stroke + Math.abs(metres)) % 1;
    let load = weighted ? 1 : 0;
    if (!weighted && rope.work.both[1].job === "jumar" && view.moving) {
      const along = this.world.physics.along(drawn.id);
      const here = this.world.physics.terrain.point(along);
      const ahead = this.world.physics.terrain.point(along + drawn.way * 0.45);
      const rise = (ahead.y - here.y) / (Math.hypot(ahead.x - here.x, ahead.y - here.y) || 1);
      const { from, whole } = Climbers.PULL;
      const steep = Climbers.smooth((rise - from) / (whole - from));
      const step = (2 * rope.stroke) % 1;
      const gripping = Math.max(step - Climbers.PUSH, 0) / (1 - Climbers.PUSH);
      load = Math.sin(Math.PI * gripping) * steep;
    }
    const span = weighted ? this.span(view) : 0;
    rope.give.advance(seconds, weighted ? 1 : 0, span);
    return { load };
  }

  /** How much rope is between a climber who hangs or lowers and the anchor above them. */
  private span(view: ClimberView): number {
    const rope = view.first ?? view.second;
    const on = view.first === null ? view.secondAt : view.firstAt;
    if (rope === null || on === null) {
      return 0;
    }
    const points = this.world.physics.rope(rope);
    const [from, to] = [points[0], points.at(-1)];
    if (from === undefined || to === undefined) {
      return 0;
    }
    const anchor = from.y >= to.y ? from : to;
    return Math.hypot(anchor.x - on.x, anchor.y - on.y);
  }

  /** The stance with the hands where their rope work has them, out from where the steps put
   * them as far as each hand has gone: crouched to the rope on the snow to clip it, and leaning
   * on it while it holds them back. */
  private handsOnTheRope(
    drawn: Drawn,
    view: ClimberView,
    stance: Stance,
    work: { readonly load: number },
  ): Stance {
    const { rope } = drawn;
    const wrists: [Reach, Reach] = [stance.wrists[0], stance.wrists[1]];
    let crouch = 0;
    for (const side of [0, 1] as const) {
      const hand = rope.work.both[side];
      if (hand.out <= 0) {
        continue;
      }
      const target = this.handTarget(drawn, view, side, hand);
      if (target === null) {
        continue;
      }
      if (hand.job === "clip") {
        // Down to the rope where it lies: a body bends at the knees and the hips to reach it.
        crouch = Math.max(
          crouch,
          Math.min(Math.max(1.0 - target.y, 0), 0.4) * Climbers.smooth(hand.progress),
        );
      }
      const share = Climbers.smooth(hand.out);
      const from = wrists[side];
      wrists[side] = {
        x: from.x + (target.x - from.x) * share,
        y: from.y + (target.y - from.y) * share,
        z: from.z + (target.z - from.z) * share,
      };
    }
    const pulling = rope.work.both[1].job === "jumar" ? work.load * 0.12 : 0;
    const straining = view.heldBack === null ? 0 : 0.08;
    return {
      ...stance,
      hips: { ...stance.hips, y: stance.hips.y - crouch * 0.6, z: stance.hips.z + crouch * 0.12 },
      lean: stance.lean + crouch * 1.1 + pulling + straining,
      wrists,
    };
  }

  /** Where a hand goes for its job, in the climber's own frame, within an arm's reach. */
  private handTarget(drawn: Drawn, view: ClimberView, side: 0 | 1, hand: Hand): Reach | null {
    const { figure, rope } = drawn;
    const local = (world: Vector3): Reach => {
      const point = figure.root.worldToLocal(this.scratch.copy(world));
      return Climbers.reachable(point, side);
    };
    const gearLoop = (): Reach => {
      const point = figure.root.worldToLocal(figure.gearLoop(side, this.scratch));
      return { x: point.x, y: point.y, z: point.z };
    };
    const tween = (from: Reach, to: Reach, share: number): Reach => {
      const eased = Climbers.smooth(share);
      return {
        x: from.x + (to.x - from.x) * eased,
        y: from.y + (to.y - from.y) * eased,
        z: from.z + (to.z - from.z) * eased,
      };
    };
    switch (hand.job) {
      case "clip": {
        const to = this.reachForRope(drawn);
        return to === null ? null : tween(gearLoop(), local(to), hand.progress);
      }
      case "unclip": {
        const last = rope.lastOn[side];
        return hand.progress < 0.4
          ? local(last)
          : tween(local(last), gearLoop(), (hand.progress - 0.4) / 0.6);
      }
      case "jumar": {
        if (view.firstAt === null) {
          return null;
        }
        // Out in front on the rope; each stride a push up it and a grip.
        const target = local(this.kit.onRope(view.firstAt, this.onRope));
        const step = (2 * rope.stroke) % 1;
        const push = Climbers.smooth(step / Climbers.PUSH) - step;
        return Climbers.reachable(
          { x: target.x, y: Math.max(target.y, 0.9), z: target.z - push * 0.18 },
          side,
        );
      }
      case "brake":
        return { x: 0.2, y: 0.8, z: 0.08 };
      case "above": {
        const on = this.bearing(view);
        if (on === null) {
          return null;
        }
        // Both hands up the rope from what holds them, as high as an arm goes over the head.
        const above = this.upTheRope(
          on.rope,
          this.kit.onRope(on.at, this.onRope),
          side === 0 ? 0.55 : 0.35,
        );
        const point = figure.root.worldToLocal(this.scratch.copy(above));
        return {
          x: Math.min(Math.max(point.x, -0.5), 0.5),
          y: Math.min(Math.max(point.y, 1.1), 2.15),
          z: Math.min(Math.max(point.z, -0.6), 0.45),
        };
      }
      case "haul": {
        const on = view.firstAt ?? view.secondAt;
        if (on === null) {
          return null;
        }
        const target = local(this.kit.onRope(on, this.onRope));
        return side === 0 ? { ...target, x: target.x - 0.08, z: target.z - 0.25 } : target;
      }
      case "wrap": {
        const on = view.secondAt ?? view.firstAt;
        if (on === null) {
          return null;
        }
        const target = local(this.kit.onRope(on, this.onRope));
        return {
          x: Math.min(Math.max(target.x, -0.35), 0.35),
          y: 1.0,
          z: Math.min(target.z, -0.3),
        };
      }
      case "free":
        return null;
    }
  }

  /** Where the rope within reach of a climber lies nearest their harness, in the world: the
   * hand clips there. */
  private reachForRope(drawn: Drawn): Vector3 | null {
    const rope = this.world.physics.ropeWithin(drawn.id);
    const line = rope === null ? undefined : this.kit.line(rope);
    drawn.figure.belayLoop(this.belay);
    return line === undefined ? null : line.nearest(this.belay, this.onRope);
  }

  /** The cowstail and the place on the rope that bear a climber hanging or lowering: the jumar's,
   * if it's on, else the carabiner's. */
  private bearing(view: ClimberView): { readonly rope: string; readonly at: Point } | null {
    if (view.first !== null && view.firstAt !== null) {
      return { rope: view.first, at: view.firstAt };
    }
    if (view.second !== null && view.secondAt !== null) {
      return { rope: view.second, at: view.secondAt };
    }
    return null;
  }

  /** The point `metres` up a rope from `from`, toward its higher anchor, as it's drawn. */
  private upTheRope(rope: string, from: Vector3, metres: number): Vector3 {
    const line = this.kit.line(rope);
    if (line === undefined) {
      return from.clone().setY(from.y + metres);
    }
    const way = line.way(from, this.way3);
    if (way.y < 0) {
      way.negate();
    }
    return line.nearest(from, this.hand).addScaledVector(way, metres);
  }

  /** The jumar, the carabiner and the figure-8 where the rope work has them, the cowstails from
   * the harness to them, and each device's hold on the fixed line. */
  private placeGear(drawn: Drawn, view: ClimberView, load: number): void {
    const { figure, rope } = drawn;
    const { work, cowstails } = rope;
    figure.belayLoop(this.belay);
    for (const part of [...cowstails.map((tube) => tube.mesh), rope.jumar, rope.carabiner]) {
      part.visible = true;
    }
    const weighted =
      !view.dead &&
      (view.lowering ||
        ((view.hanging || view.hauled) && (view.first !== null || view.second !== null)));
    const hauling = work.both[1].job === "haul";
    // Lowering, the figure-8 on the belay loop, the rope through it, braked below by the hand;
    // the carabiner rides on the rope above it as the backup, and the jumar, which can't run
    // down a rope, is off it and on the harness.
    rope.eight.visible = view.lowering;
    const lowering = view.lowering ? this.bearing(view) : null;
    let ring: Vector3 | null = null;
    if (lowering !== null) {
      const above = this.upTheRope(lowering.rope, this.kit.onRope(lowering.at, this.onRope), 0.8);
      const y = this.frameY.copy(above).sub(this.belay).normalize();
      const forward = this.frameZ.set(-Math.sin(drawn.heading), 0, -Math.cos(drawn.heading));
      const x = this.frameX.crossVectors(y, forward).normalize();
      const z = forward.crossVectors(x, y);
      const at = this.scratch.copy(this.belay).addScaledVector(z, 0.05);
      rope.eight.matrix.makeBasis(x, y, z).setPosition(at);
      rope.eight.matrixWorldNeedsUpdate = true;
      ring = at.clone().addScaledVector(y, 0.052);
      this.pushHold(lowering.rope, {
        on: lowering.at,
        at: ring,
        load: 1,
        pulled: false,
        quiver: rope.give.quiver,
      });
      figure.hand(1, this.hand);
      this.pushHold(lowering.rope, {
        on: lowering.at,
        at: this.hand.clone(),
        load: 0,
        pulled: false,
        quiver: 0,
      });
    }
    // The jumar, on the first cowstail.
    const jumarWhere = lowering === null ? work.jumar : "harness";
    const jumarAt = this.devicePlace(
      drawn,
      1,
      jumarWhere,
      view.first,
      view.firstAt,
      Climbers.COWSTAIL.jumar + 0.17,
    );
    this.orient(rope.jumar, jumarAt, jumarWhere === "harness" ? null : view.first, "jumar");
    const jumarLoad = weighted && view.first !== null ? 1 : hauling ? 1 : load;
    this.hold(
      view.first,
      view.firstAt,
      jumarWhere,
      jumarAt,
      lowering === null ? jumarLoad : 0,
      hauling,
      weighted ? rope.give.quiver : 0,
    );
    this.cowstail(cowstails[0], this.jumarHole(rope.jumar), Climbers.COWSTAIL.jumar);
    // The carabiner, on the second.
    const carabinerAt =
      ring !== null && lowering !== null && view.second !== null
        ? this.upTheRope(view.second, ring, 0.3).clone()
        : this.devicePlace(
            drawn,
            0,
            work.carabiner,
            view.second,
            view.secondAt,
            Climbers.COWSTAIL.carabiner + RopeHardware.CARABINER_INSIDE,
          );
    this.orient(rope.carabiner, carabinerAt, view.second, "carabiner");
    const apart = view.second !== view.first;
    const carabinerLoad =
      lowering !== null ? 0 : weighted && (view.first === null || apart) ? 1 : 0;
    this.hold(
      view.second,
      view.secondAt,
      work.carabiner,
      carabinerAt,
      carabinerLoad,
      false,
      weighted && view.first === null ? rope.give.quiver : 0,
    );
    this.cowstail(cowstails[1], this.carabinerFoot(rope.carabiner), Climbers.COWSTAIL.carabiner);
  }

  /** Where a device is in the world: in its hand, on the rope as near the physics' place for it
   * as its cowstail lets it be, or on its gear loop. Kept, while on the rope, for an unclip. */
  private devicePlace(
    drawn: Drawn,
    side: 0 | 1,
    where: DeviceAt,
    rope: string | null,
    at: Point | null,
    reach: number,
  ): Vector3 {
    const { figure } = drawn;
    const last = drawn.rope.lastOn[side];
    const hand = drawn.rope.work.both[side];
    if (where === "hand") {
      return figure
        .hand(side, new Vector3())
        .add(this.scratch.set(0, side === 1 ? 0.065 : 0.04, 0));
    }
    if (where === "rope" && (rope === null || at === null)) {
      // Unclipped a moment ago: still where it was, the hand on its way to it.
      return hand.job === "unclip" ? last.clone() : figure.gearLoop(side, new Vector3());
    }
    if (where === "rope" && at !== null) {
      const lies = this.kit.onRope(at, new Vector3());
      const out = lies.clone().sub(this.belay);
      const far = out.length();
      // The cowstail no longer than it is: the rope's drawn up to it.
      const placed = far > reach ? this.belay.clone().addScaledVector(out, reach / far) : lies;
      last.copy(placed);
      return placed;
    }
    return figure.gearLoop(side, new Vector3());
  }

  /** A device's turn: on the rope along it, the jumar's grip and the carabiner's foot toward the
   * harness; in a hand or on the harness, hanging. */
  private orient(mesh: Mesh, at: Vector3, rope: string | null, kind: "jumar" | "carabiner"): void {
    const line = rope === null ? undefined : this.kit.line(rope);
    const along = this.frameY;
    if (line === undefined) {
      along.set(0, 1, 0);
    } else {
      line.way(at, along);
      if (along.y < -0.05 || (Math.abs(along.y) <= 0.05 && along.z > 0)) {
        along.negate();
      }
    }
    const toHarness = this.frameX.copy(this.belay).sub(at);
    if (kind === "jumar") {
      // The rope runs along +y; the grip and its hole hang toward the harness, +x.
      const y = along;
      const x = toHarness.addScaledVector(y, -toHarness.dot(y));
      if (x.lengthSq() < 1e-8) {
        x.set(0, -1, 0).addScaledVector(y, -y.y);
      }
      x.normalize();
      const z = this.frameZ.crossVectors(x, y);
      mesh.matrix.makeBasis(x, y, z).setPosition(at);
    } else {
      // Hanging from the rope by its top, its long way down toward the harness, the rope
      // through it along +z.
      const y = toHarness.negate();
      if (y.lengthSq() < 1e-8) {
        y.set(0, 1, 0);
      }
      y.normalize();
      const z = this.frameZ.copy(along).addScaledVector(y, -along.dot(y));
      if (z.lengthSq() < 1e-8) {
        z.set(0, 0, 1);
      }
      z.normalize();
      const x = this.way3.crossVectors(y, z);
      mesh.matrix.makeBasis(x, y, z).setPosition(at);
    }
    mesh.matrixWorldNeedsUpdate = true;
  }

  /** A device's hold on its rope, for the line to be drawn through it: on the rope, or in the
   * hand that slides it. */
  private hold(
    rope: string | null,
    on: Point | null,
    where: DeviceAt,
    at: Vector3,
    load: number,
    pulled: boolean,
    quiver: number,
  ): void {
    if (rope === null || on === null || where === "harness") {
      return;
    }
    this.pushHold(rope, { on, at, load, pulled, quiver });
  }

  private pushHold(rope: string, hold: RopeHold): void {
    let held = this.holds.get(rope);
    if (held === undefined) {
      held = [];
      this.holds.set(rope, held);
    }
    held.push(hold);
  }

  /** Where the jumar's cowstail is clipped to it: the hole at its foot. */
  private jumarHole(jumar: Mesh): Vector3 {
    const { out, down } = RopeHardware.JUMAR_HOLE;
    return new Vector3(out, down, 0.008).applyMatrix4(jumar.matrix);
  }

  /** Where the carabiner's cowstail is tied into it: the inside of its foot. */
  private carabinerFoot(carabiner: Mesh): Vector3 {
    return new Vector3(0, -RopeHardware.CARABINER_INSIDE, 0).applyMatrix4(carabiner.matrix);
  }

  /** A cowstail from the harness's belay loop to `to`: a length of rope `length` long, hanging
   * in a curve as far as it's slack, straight when it's taut. */
  private cowstail(strand: RopeStrand, to: Vector3, length: number): void {
    const from = this.belay;
    const span = from.distanceTo(to);
    const slack = Math.max(length - span, 0);
    const sag = Math.min(slack * 0.45, 0.25);
    const last = this.chain.length - 1;
    for (const [index, point] of this.chain.entries()) {
      const share = index / last;
      point.lerpVectors(from, to, share).y -= sag * 4 * share * (1 - share);
    }
    strand.along(this.chain);
  }

  /** How far back from where the physics has their feet a climber on the ground stands, in
   * metres: a body's depth off a wall that rises just in front of them, so they stand at its
   * foot and not in it; nought in the open. */
  private offAWall(along: number, way: 1 | -1, view: ClimberView): number {
    const { terrain } = this.world.physics;
    let back = 0;
    for (const ahead of [0.6, 1.2, 2]) {
      const point = terrain.point(along + way * ahead);
      if (point.y - view.y > 0.5) {
        back = Math.max(back, Climbers.OFF_THE_WALL + 0.08 - Math.abs(point.x - view.x));
      }
    }
    return back;
  }

  /** How a climber is moving, as the picture poses them. */
  private mode(view: ClimberView): GaitMode {
    if (view.dead || view.down) {
      return "down";
    }
    if (view.falling || view.hanging || view.hauled) {
      return "hanging";
    }
    if (view.onIce || view.lowering) {
      return "upright";
    }
    if (view.ladder !== null) {
      const [from, to] = this.world.physics.ladder(view.ladder);
      const steep =
        from !== undefined && to !== undefined && Math.abs(to.y - from.y) > Math.abs(to.x - from.x);
      return steep ? "upright" : "across";
    }
    return "ground";
  }

  /** Which way along the route a climber on a wall faces: towards the ice, the way the wall
   * rises, whichever way they're going on it. */
  private wallWay(id: ClimberId, view: ClimberView): 1 | -1 {
    const { physics } = this.world;
    if (view.ladder !== null) {
      const [from, to] = physics.ladder(view.ladder);
      return (to?.y ?? 0) >= (from?.y ?? 0) ? 1 : -1;
    }
    const face = physics.face(physics.along(id));
    return face === null || face.top >= face.foot ? 1 : -1;
  }

  /** A point in a climber's own frame brought within the reach of the arm on `side`: in front
   * of them and to that side, between the knees and above the head. */
  private static reachable(point: { x: number; y: number; z: number }, side: 0 | 1): Reach {
    const out = side === 1 ? 1 : -1;
    const x = out * Math.min(Math.max(out * point.x, -0.15), 0.62);
    return {
      x,
      y: Math.min(Math.max(point.y, 0.3), 1.95),
      z: Math.min(Math.max(point.z, -0.68), 0.15),
    };
  }

  private static smooth(share: number): number {
    const clamped = Math.min(Math.max(share, 0), 1);
    return clamped * clamped * (3 - 2 * clamped);
  }
}
