import { Group, Vector3 } from "three";
import type { Material } from "three";

import type { ClimberView, Point } from "../physics";
import type { SceneWorld } from "../rendering/slope-scene";
import { SteppedPoints } from "../rendering/stepped-points";
import type { BetweenSteps } from "../rendering/stepped-points";
import type { ClimberId, Hand } from "../simulation";
import { ClimberFigure } from "./climber-figure";
import { ClimberRopes } from "./climber-ropes";
import type { RopeKit } from "./climber-ropes";
import type { Face, Outfit } from "./climber-figure";
import { ClimberGait } from "./climber-gait";
import { ClimberRig } from "./climber-rig";
import { ClimberTools } from "./climber-tools";
import type { StrikeSink, ToolLook, ToolPick } from "./climber-tools";
import type { GarmentModels } from "./garment-models";
import type { GearModels } from "./gear-models";
import type { GaitMode, Hold, Reach, Stance } from "./climber-gait";
import type { ToolKind } from "./hand-tools";
import { LadderHolds } from "./ladder-holds";
import type { LadderLimbs } from "./ladder-holds";
import type { OwnHands } from "./own-hands";
import type { RopeSoundKind } from "./rope-work";
import type { RouteKit } from "./route-kit";
import type { Spot, Trail } from "./trail";
import type { Footfall, Footing, Underfoot } from "./underfoot";

/** The glacier's ground across the trail, where a climber the physics has at a point of its line,
 * so many metres to the right of the trail's middle, stands in the world (`FreeFooting`). */
export interface ClimberGround {
  spot(point: Point, side: number): Spot;
}

/** A sound of a climber's rope work in the last frame (#371): whose, what, and where in the
 * world, at the hand it's in by the harness. */
export interface RopeClink {
  readonly own: boolean;
  readonly kind: RopeSoundKind;
  readonly at: Spot;
}

/** One climber of the picture: their figure, their steps, and what the last frame left. */
interface Drawn {
  readonly id: ClimberId;
  readonly figure: ClimberFigure;
  readonly gait: ClimberGait;
  /** Their ice tools, in their hands or on the pack (#344), if the picture draws them. */
  readonly tools: ClimberTools | null;
  /** Their cowstails and their devices, and what their hands do with the rope (#329). */
  readonly ropes: ClimberRopes;
  heading: number;
  way: 1 | -1;
  last: Point | null;
  /** How far to the right of the trail they stood in the last frame, in metres. */
  across: number;
  /** How far they stand back from where the physics has them, a step behind the player down the
   * route or a step to their left, in metres, coming to it at a walk. */
  behind: number;
  beside: number;
  /** Their hands and feet on a ladder's rungs in the last frame, if they were up one. */
  rungs: LadderLimbs | null;
}

/**
 * The climbers in the 3D picture: each one's figure stood where the physics has them, along the
 * route and across the glacier (#338), between its last two steps, on the glacier's own ground
 * off the trail, turned the way they go, along it and across it, and walked by how far they went
 * since the last frame. On a ladder up a wall, or on a face, they turn to face the ice; hanging,
 * they hang; down, they lie. On a face of ice on their tools, each hand holds its tool where its
 * pick is, the left's to the left and the right's to the right, and the boots kick in under them;
 * at a face's foot or its lip the tools come off the pack into the hands (#344). Their rope work
 * is their `ClimberRopes`: the cowstails from the harness to the jumar and the carabiner, and the
 * hands clipping them, sliding the jumar and holding the rope (#329); up a ladder, a hand the
 * rope work doesn't need grips its rungs. The player's own figure is the body they look down at,
 * and their eyes are its eyes. On the snow the boots sink as far as it's soft (`Underfoot`), and
 * each boot put down is told, with what it came down on (`footfalls`, #352); so is what their
 * rope work was heard to do, and where (`clinks`, #371).
 */
export class Climbers {
  /** How far a climber on a wall stands off from it, in metres, and how fast a body turns; on
   * a ladder up it, their boots on its rungs, nearer, the hips a forearm's length from them. */
  private static readonly OFF_THE_WALL = 0.34;
  private static readonly OFF_THE_LADDER = 0.26;
  private static readonly TURN = 7;
  /** A climber on a face standing up for the tools they hold (#372): how far an arm reaches
   * from the shoulder to the wrist, a little short of straight, in metres, and in how many steps
   * from hanging back to up on the front points it's tried. */
  private static readonly STANDING = {
    ARM: (ClimberRig.UPPER_ARM + ClimberRig.FOREARM) * 0.97,
    STEPS: 8,
  };
  /** How far in a frame is a climber put somewhere, not walked there, in metres, or in a long
   * frame, how fast, in metres a second: no climber walks faster. */
  private static readonly JUMP = 1.5;
  private static readonly RUN = 5;
  /** How near the player another climber is stood aside, and how far aside, in metres. */
  private static readonly ELBOW_ROOM = 0.7;
  /** How fast one stood back goes there, or comes back, in metres a second: at a walk. */
  private static readonly STEPPING = 0.8;
  /** How far off another climber is drawn with the coarse figure, and how near one looks at
   * the player, in metres. */
  private static readonly FAR_OFF = 16;
  private static readonly NEAR_BY = 6;
  /** Where the rope work's steel is heard in a climber's own frame, in metres: at the hand it's
   * in, to its side of the harness, and up from the ground. */
  private static readonly HARNESS = { aside: 0.18, up: 0.95 };
  /** A climber's hands and feet on a ladder's rungs, in metres: a hand grips a rung a little
   * in from each rail, through its closed fingers, and is lifted off it and drawn back towards the body as
   * it moves to the next; a boot stands on a rung on its ball, the ankle over the sole and back
   * from the rung, and is drawn back and lifted as it steps up, its toe tipped down; how many
   * times the arm is posed again to bring the grip onto the rung. */
  private static readonly ON_RUNGS = {
    HAND: { aside: 0.12, lift: 0.05, off: 0.11 },
    FOOT: {
      aside: 0.1,
      over: 0.014 + ClimberGait.ANKLE,
      back: 0.07,
      lift: 0.06,
      off: 0.12,
      tip: 0.35,
    },
    passes: 2,
  };
  /** Half a boot's length, in metres: how far either way of a boot the ground's slope is found. */
  private static readonly UNDER_A_BOOT = 0.15;
  /** How far into the ice a pick's way into it is measured, through the trail's bends, in
   * metres. */
  private static readonly INTO = 0.1;

  readonly group = new Group();
  private readonly drawn: readonly Drawn[];
  private readonly points = new SteppedPoints();
  /** Where each climber stands across the glacier, drawn between the last two steps as their
   * place along the route is: the physics' side as x. */
  private readonly sides = new SteppedPoints();
  private readonly feet = new Vector3();
  /** Where the player's eyes were last drawn: those near look at them. */
  private readonly seen = new Vector3(Number.NaN, 0, 0);
  private readonly scratch = new Vector3();
  private readonly held = new Vector3();
  /** How far one stood back is from where the physics has them, in the physics' plane. */
  private readonly shift = { x: 0, y: 0 };
  /** Where each climber's devices are, the carabiner's then the jumar's, drawn between the last
   * two steps as the climbers are, so a device doesn't go up its rope in steps of 50 ms while its
   * climber walks smoothly; one off its rope is where its climber is. */
  private readonly devicePoints = new SteppedPoints();
  private readonly deviceViews: Point[] = [];
  private ownTurns = true;
  /** The glacier's ground across the trail, once the level is built: until then, the trail. */
  private ground: ClimberGround | null = null;
  /** What the boots come down on, once the ground is built, and those put down this frame. */
  private underfoot: Underfoot | null = null;
  private readonly fallen: Footfall[] = [];
  /** What their rope work was heard to do this frame (#371). */
  private readonly clinked: RopeClink[] = [];
  /** The player's own hands in the scanned glove, if the hand's model loaded (#365). */
  private readonly own: OwnHands | null;

  constructor(
    private readonly world: SceneWorld,
    private readonly trail: Trail,
    private readonly kit: RouteKit,
    ropes: RopeKit,
    figures: Material,
    faces: { readonly sherpa: Face | null; readonly other: Face | null } = {
      sherpa: null,
      other: null,
    },
    gear: GearModels | null = null,
    garments: {
      readonly model: GarmentModels;
      readonly material: (outfit: Outfit) => Material;
    } | null = null,
    tools: Readonly<Record<ToolKind, ToolLook>> | null = null,
    ice: StrikeSink | null = null,
  ) {
    this.own = ropes.own ?? null;
    const dressed = new Map<Outfit, Material>();
    this.drawn = world.climbers.map((id) => {
      const outfit =
        id === world.player
          ? ClimberFigure.PLAYER
          : world.npcs.includes(id)
            ? ClimberFigure.SHERPA
            : ClimberFigure.OTHER;
      const own = id === world.player;
      const face = own ? null : outfit === ClimberFigure.SHERPA ? faces.sherpa : faces.other;
      let wear = null;
      if (garments !== null) {
        const material = dressed.get(outfit) ?? garments.material(outfit);
        dressed.set(outfit, material);
        wear = { model: garments.model, material };
      }
      const figure = new ClimberFigure(outfit, figures, own, face, gear, wear);
      if (own && this.own !== null) {
        figure.root.add(this.own.group);
      }
      const { COLOURS } = ClimberRopes;
      const rope = new ClimberRopes(
        ropes,
        own ? COLOURS.player : outfit === ClimberFigure.SHERPA ? COLOURS.sherpa : COLOURS.other,
        own,
      );
      this.group.add(figure.root, rope.group);
      return {
        id,
        figure,
        gait: new ClimberGait(),
        tools: tools === null ? null : new ClimberTools(tools, figure.root, own, ice),
        ropes: rope,
        heading: 0,
        way: 1,
        last: null,
        across: 0,
        behind: 0,
        beside: 0,
        rungs: null,
      };
    });
  }

  /** Every climber stands on `ground` across the trail from now on: the level is built. */
  standOn(ground: ClimberGround): void {
    this.ground = ground;
  }

  /** The ground the climbers walk on, from now on: what their boots come down on, and how far
   * they sink into its snow (#352). */
  tread(underfoot: Underfoot): void {
    this.underfoot = underfoot;
  }

  /** The boots put down in the last frame, every climber's (#352). */
  get footfalls(): readonly Footfall[] {
    return this.fallen;
  }

  /** What every climber's rope work was heard to do in the last frame (#371). */
  get clinks(): readonly RopeClink[] {
    return this.clinked;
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
    const { deviceViews, devicePoints } = this;
    deviceViews.length = 0;
    for (const view of views) {
      deviceViews.push(view.secondAt ?? view, view.firstAt ?? view);
    }
    devicePoints.follow(deviceViews, between);
    this.fallen.length = 0;
    this.clinked.length = 0;
    this.sides.follow(
      views.map(({ side }) => ({ x: side, y: 0 })),
      between,
    );
    const mine = this.drawn.findIndex(({ id }) => id === player);
    const self = views[mine];
    const selfSide = this.sides.x(mine);
    const { ground } = this;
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
      const onAWall = mode === "upright" || mode === "ice";
      if (drawn.id === player) {
        this.ownTurns = !onAWall;
      }
      const up = this.trail.heading(at.x);
      if (onAWall) {
        drawn.way = this.wallWay(drawn.id, view);
      } else if (drawn.id === player) {
        // The player's body faces the way they look along the route, with some give, so a
        // glance sideways doesn't spin it.
        const along = Math.cos(lookYaw - up);
        drawn.way = along > 0.25 ? 1 : along < -0.25 ? -1 : drawn.way;
      } else {
        drawn.way = view.facing;
      }
      // Walking across the glacier, they turn the way they go: the share of the walk across, to
      // the right of the way they face along the route (#338). The player turns as they look.
      const aside =
        drawn.id === player || mode !== "ground"
          ? 0
          : Math.asin(Math.min(Math.max(view.across, -1), 1));
      const wanted = up + (drawn.way > 0 ? 0 : Math.PI) - drawn.way * aside;
      let off = Math.atan2(Math.sin(wanted - drawn.heading), Math.cos(wanted - drawn.heading));
      if (drawn.id === player && !onAWall) {
        // The player's body turns round the side they look to, as a body follows its head, and
        // not the other way, away from where they look.
        const toLook = Math.atan2(
          Math.sin(lookYaw - drawn.heading),
          Math.cos(lookYaw - drawn.heading),
        );
        if (Math.abs(off) > Math.PI / 2 && toLook * off < 0) {
          off -= Math.sign(off) * 2 * Math.PI;
        }
      }
      // By the same share each second, however many frames it's cut into.
      drawn.heading += drawn.last === null ? off : off * (1 - Math.exp(-seconds * Climbers.TURN));

      // Each stands where the physics has them across the glacier (#338). Nobody stands inside
      // anybody: one who has come up to the player, where the player stands across the glacier
      // too, on foot behind them or level with them, stands a step behind them down the route,
      // as climbers go one after another on a fixed line, clipped to it a step down from the
      // player's devices; one going on past them, or off the ground, a step to their left, and
      // stays there until they're clear of each other. Each comes to it at a walk.
      const across = this.sides.x(index);
      const ahead =
        self === undefined
          ? 0
          : (physics.along(drawn.id) - physics.along(player)) * (this.drawn[mine]?.way ?? 1);
      const crowding =
        drawn.id !== player &&
        self !== undefined &&
        Math.abs(across - selfSide) < Climbers.ELBOW_ROOM &&
        Math.hypot(at.x - self.x, at.y - self.y) < Climbers.ELBOW_ROOM;
      const following = crowding && mode === "ground" && ahead <= 0 && drawn.beside === 0;
      const stepping = Math.min(Climbers.STEPPING * seconds, Climbers.ELBOW_ROOM);
      drawn.behind = Climbers.toward(
        drawn.behind,
        following ? Math.max(Climbers.ELBOW_ROOM + ahead, 0) : 0,
        stepping,
      );
      drawn.beside = Climbers.toward(
        drawn.beside,
        crowding && !following ? Climbers.ELBOW_ROOM : 0,
        stepping,
      );
      const along = physics.along(drawn.id) - (this.drawn[mine]?.way ?? 1) * drawn.behind;
      const shift = this.shift;
      if (drawn.behind > 0) {
        const there = physics.terrain.point(along);
        const here = physics.terrain.point(physics.along(drawn.id));
        shift.x = there.x - here.x;
        shift.y = there.y - here.y;
      } else {
        shift.x = 0;
        shift.y = 0;
      }
      const stood = { x: at.x + shift.x, y: at.y + shift.y };
      const side = across - drawn.beside;
      const { last } = drawn;
      const dx = last === null ? 0 : stood.x - last.x;
      const dy = last === null ? 0 : stood.y - last.y;
      const far = Math.hypot(dx, dy);
      const moved = Math.hypot(far, side - drawn.across);
      const forwards =
        far < 1e-6 ? 1 : onAWall ? Math.sign(dy) : Math.sign(dx * drawn.way) || Math.sign(dy);
      const jumped = moved > Math.max(Climbers.JUMP, seconds * Climbers.RUN);
      const metres = jumped ? 0 : moved * forwards;
      drawn.last = stood;
      drawn.across = side;
      const place = ground?.spot(stood, side) ?? this.trail.place(stood, side);
      const back = onAWall
        ? mode === "upright" && view.ladder !== null
          ? Climbers.OFF_THE_LADDER
          : Climbers.OFF_THE_WALL
        : mode === "ground" && view.onTrail
          ? this.offAWall(along, drawn.way, view)
          : 0;
      const lying = mode === "down" ? 1 : 0;
      // Turned towards a rope they're clipping to, as one does to reach it (`ClimberRopes.turn`).
      drawn.figure.place(
        place.x + Math.sin(drawn.heading) * back,
        place.y,
        place.z + Math.cos(drawn.heading) * back,
        drawn.heading + drawn.ropes.turn,
        lying,
      );
      drawn.figure.root.updateMatrixWorld(true);
      const { way } = drawn;
      // Up a ladder, the hands and the feet on its rungs (`LadderHolds`); but a hand the rope
      // work needs, as the right sliding the jumar, goes from its rung to the rope, and back.
      const rungs = mode === "upright" ? this.onRungs(drawn, view, at) : null;
      drawn.ropes.show(true);
      // One stepped aside on foot, to go past the player or to let them by, takes their devices
      // off the rope the player is on as they step out, and clips them on again once back in
      // line: two climbers' devices don't go past each other along a rope.
      const roped =
        drawn.beside > 0 && mode === "ground" && Climbers.sharing(view, self)
          ? Climbers.unroped(view)
          : view;
      const work = drawn.ropes.reach(
        roped,
        drawn.figure,
        seconds,
        way,
        [Climbers.wristFor(rungs?.hands[0] ?? null), Climbers.wristFor(rungs?.hands[1] ?? null)],
        [
          roped.secondAt === null
            ? null
            : { x: devicePoints.x(2 * index) + shift.x, y: devicePoints.y(2 * index) + shift.y },
          roped.firstAt === null
            ? null
            : {
                x: devicePoints.x(2 * index + 1) + shift.x,
                y: devicePoints.y(2 * index + 1) + shift.y,
              },
        ],
        mode === "ground",
      );
      for (const { hand, kind } of drawn.ropes.sounds) {
        const { aside, up } = Climbers.HARNESS;
        const { x, y, z } = drawn.figure.root.localToWorld(
          this.scratch.set(hand === 0 ? -aside : aside, up, 0),
        );
        this.clinked.push({ own: drawn.id === player, kind, at: { x, y, z } });
      }
      const tools = drawn.tools?.update(seconds, {
        picks: this.picksOf(drawn, view),
        poor: view.pickPoor,
        carried: view.gear.tools,
        ready: this.readyForIce(drawn.id, view),
      }) ?? [null, null];
      // How high the ground is where they stand across it, at a point along the route.
      const height = (on: number): number => {
        const point = physics.terrain.point(on);
        return ground?.spot(point, side).y ?? point.y;
      };
      const { underfoot } = this;
      const stepped = drawn.gait.step({
        metres,
        seconds,
        mode,
        ground: (ahead) => height(along + way * ahead) - (ground?.spot(view, side).y ?? view.y),
        sink: (ahead) =>
          mode === "ground" && underfoot !== null ? underfoot.sink(along + way * ahead, side) : 0,
        holds: [tools[0] ?? work.holds[0], tools[1] ?? work.holds[1]],
        standing: mode === "ice" ? this.standing(drawn.tools?.swinging ?? 0, tools) : 0,
      });
      const hands: readonly [Reach | null, Reach | null] = [
        work.holds[0] === null ? (rungs?.hands[0] ?? null) : null,
        work.holds[1] === null ? (rungs?.hands[1] ?? null) : null,
      ];
      // Bent down for the rope where it lies lower than a hand reaches standing.
      const bent = ClimberRopes.stooped(stepped, mode === "ground" ? work.stoop : 0, [
        Climbers.holding(tools[0] ?? work.holds[0]),
        Climbers.holding(tools[1] ?? work.holds[1]),
      ]);
      const stance: Stance =
        rungs === null
          ? bent
          : {
              ...stepped,
              ankles: rungs.ankles,
              toes: rungs.toes,
              wrists: [
                Climbers.wristFor(hands[0]) ?? stepped.wrists[0],
                Climbers.wristFor(hands[1]) ?? stepped.wrists[1],
              ],
            };
      // Far off, the coarse figure; near, a climber looks at the player.
      const away = Number.isNaN(this.seen.x)
        ? 0
        : this.scratch.set(place.x, place.y, place.z).distanceTo(this.seen);
      drawn.figure.detail(drawn.id === player || away < Climbers.FAR_OFF);
      const looking = drawn.id !== player && away < Climbers.NEAR_BY && !Number.isNaN(this.seen.x);
      const holding = mode === "across" || onAWall || mode === "hanging";
      const grips: [number, number] = [
        holding || tools[0] !== null ? 1 : work.grips[0],
        holding || tools[1] !== null ? 1 : work.grips[1],
      ];
      drawn.figure.pose(stance, seconds, looking ? this.seen : null, grips);
      if (rungs !== null) {
        this.gripRungs(drawn.figure, stance, hands, looking ? this.seen : null, grips);
      }
      if (drawn.tools !== null) {
        drawn.tools.place(drawn.figure);
        drawn.figure.axeOnPack = !drawn.tools.axeOut;
      }
      drawn.ropes.hold(roped, drawn.figure);
      for (const hand of [0, 1] as const) {
        // A hand in the scanned glove on a device: the figure's own hidden, as on a tool.
        if (drawn.ropes.gloved(hand)) {
          drawn.figure.hideHand(hand, true);
        } else if (drawn.tools === null) {
          drawn.figure.hideHand(hand, false);
        }
      }
      if (drawn.id === player) {
        // The player's other hands, as they see them: the scanned glove too.
        this.own?.place(drawn.figure, grips);
      }
      if (drawn.id === player) {
        this.feet.set(place.x, place.y, place.z);
      }
      for (const foot of Climbers.landed(drawn, rungs?.limbs ?? null)) {
        // A boot stepped off a ladder's lowest rung is on the ground at its foot.
        const on = rungs?.limbs[2 + foot]?.up === 0 ? "ground" : mode;
        this.putDown(drawn, { view, stance, mode: on }, foot, { along, height });
      }
    }
  }

  /** How far up off hanging back on straight arms a climber on a face of ice stands (#372): all
   * the way while a tool swings, `swinging` of the way as it comes and goes, and else as far as
   * it takes for each hand to reach the tool it holds, `holds`, from its shoulder, which for a
   * tool high over the head is up on the front points. */
  private standing(swinging: number, holds: readonly [Hold | null, Hold | null]): number {
    const { ARM, STEPS } = Climbers.STANDING;
    const shoulder = this.scratch;
    for (let step = 0; step <= STEPS; step += 1) {
      const raised = Math.max(swinging, step / STEPS);
      const { hips, lean } = ClimberGait.onIce(raised);
      const reaches = holds.every(
        (hold, side) =>
          hold === null ||
          Climbers.holding(hold) < 0.5 ||
          ClimberRig.shoulder(hips, lean, side === 0 ? 0 : 1, shoulder).distanceTo(
            this.held.set(hold.x, hold.y, hold.z),
          ) <= ARM,
      );
      if (reaches || raised >= 1) {
        return raised;
      }
    }
    return 1;
  }

  /** The boots a climber put down this frame: walking, those the gait put down; up a ladder,
   * with its hands and feet on the rungs as `rungs` has them, each that has come onto its rung,
   * or off the lowest onto the ground, since the last frame (`LadderHolds.landed`). */
  private static landed(drawn: Drawn, rungs: LadderLimbs | null): readonly (0 | 1)[] {
    const before = drawn.rungs;
    drawn.rungs = rungs;
    if (rungs === null) {
      return drawn.gait.landed;
    }
    return before === null ? [] : LadderHolds.landed(before, rungs);
  }

  /** A boot of a climber's put down this frame (#352), moving as `mode` has them, they standing
   * `along` the ground, where it's `height` high at a point along the route: where in the world,
   * what on, and how far into it. Nothing off their feet. */
  private putDown(
    { id, figure, heading, way }: Drawn,
    {
      view,
      stance,
      mode,
    }: { readonly view: ClimberView; readonly stance: Stance; readonly mode: GaitMode },
    foot: 0 | 1,
    { along, height }: { readonly along: number; readonly height: (on: number) => number },
  ): void {
    const ankle = stance.ankles[foot];
    // The middle of its sole in the world, and where that is on the glacier: how far along the
    // ground, near enough, and to the right of the trail's middle, however the body is turned.
    const { x, y, z } = figure.root.localToWorld(
      this.scratch.set(ankle.x, ankle.y - ClimberGait.ANKLE, ankle.z - ClimberGait.SOLE),
    );
    const on = along + way * -ankle.z;
    const side = x - this.trail.aside(-z);
    const footing = this.landsOn(mode, view, on, side);
    if (footing === null) {
      return;
    }
    const sink = footing === "snow" ? (this.underfoot?.sink(on, side) ?? 0) : 0;
    this.fallen.push({
      own: id === this.world.player,
      foot,
      at: { x, y: y + sink, z },
      heading,
      slope: this.rise(on, way, height),
      footing,
      sink,
      pace: stance.pace,
    });
  }

  /** How steeply the ground rises under a boot `along` it, going `way` along the route, in
   * metres a metre: the ground `height` high at a point along it. */
  private rise(along: number, way: 1 | -1, height: (on: number) => number): number {
    const { terrain } = this.world.physics;
    const behind = along - way * Climbers.UNDER_A_BOOT;
    const ahead = along + way * Climbers.UNDER_A_BOOT;
    const run = Math.abs(terrain.point(ahead).x - terrain.point(behind).x);
    return (height(ahead) - height(behind)) / Math.max(run, 1e-3);
  }

  /** What a climber's boot comes down on, moving as they are, `along` the ground and `side`
   * metres to the right of the trail's middle: on the ground, what the ground is there; a rung,
   * over a crevasse or up a ladder against a wall; the ice, up a face; nothing, off their feet. */
  private landsOn(mode: GaitMode, view: ClimberView, along: number, side: number): Footing | null {
    switch (mode) {
      case "ground":
        return this.underfoot?.footing(along, side) ?? "snow";
      case "across":
        return "rung";
      case "upright":
        return view.ladder === null ? "face" : "rung";
      case "ice":
        return "face";
      default:
        return null;
    }
  }

  /** After the fixed lines' steps, before the cowstails' (`RopeWorld`): each climber's devices
   * on the ropes where the ropes went, and their cowstails tied to them. */
  tie(): void {
    for (const { ropes } of this.drawn) {
      ropes.tie();
    }
  }

  /** After the ropes' steps (`RopeWorld`): each climber's cowstails and devices where the ropes
   * left them. */
  gear(): void {
    for (const { ropes } of this.drawn) {
      ropes.draw();
    }
  }

  /** What the player's hands are doing with the rope, the left's job then the right's, and where
   * their carabiner and their jumar are (#329): for the page's stories. */
  get playerRopes(): { readonly hands: readonly string[]; readonly devices: readonly string[] } {
    const own = this.drawn.find(({ id }) => id === this.world.player);
    return {
      hands: own?.ropes.jobs ?? ["free", "free"],
      devices: own?.ropes.places ?? ["harness", "harness"],
    };
  }

  /** The player's body where the way into a tent has it, `seconds` after the last frame: its
   * stance, and no cowstails. */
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
    drawn.tools?.stowed();
    drawn.figure.axeOnPack = true;
    drawn.ropes.show(false);
    this.feet.set(own.at.x, own.at.y, own.at.z);
  }

  /** How many triangles the climbers' figures draw, each near. */
  get triangles(): number {
    return this.drawn.reduce((sum, { figure }) => sum + figure.triangles, 0);
  }

  /** How many triangles their rope work draws now: their cowstails and their devices, and the
   * player's own hands in the glove. */
  get ropeTriangles(): number {
    return this.drawn.reduce((sum, { ropes }) => sum + ropes.triangles, this.own?.triangles ?? 0);
  }

  /** The way the player's body faces about the vertical, as last drawn. */
  get playerHeading(): number {
    return this.drawn.find(({ id }) => id === this.world.player)?.heading ?? 0;
  }

  /** Where the player's feet are in the world, as last drawn. */
  get playerFeet(): Vector3 {
    return this.feet;
  }

  /** Whether the player's body turns after their head, on their feet, or holds the way it
   * faces, to a ladder or a face, as last drawn. */
  get playerTurns(): boolean {
    return this.ownTurns;
  }

  /** The way the player's body faces along the route: 1 up it, −1 down. */
  get playerWay(): 1 | -1 {
    return this.drawn.find(({ id }) => id === this.world.player)?.way ?? 1;
  }

  /** Where the player's eyes are in the world, the head turned to `yaw` about the vertical and
   * tipped `pitch`. */
  eyes(yaw: number, pitch: number, into: Vector3): Vector3 {
    const own = this.drawn.find(({ id }) => id === this.world.player);
    const eyes =
      own === undefined
        ? into.copy(this.feet)
        : own.figure.eyes(yaw - own.heading - own.ropes.turn, pitch, into);
    this.seen.copy(eyes);
    return eyes;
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

  /** A climber up a ladder that stands against a wall, their hands and feet on its rungs
   * (`LadderHolds`): where each hand grips and each ankle is, in their own frame, how far each
   * boot tips, and the holds themselves. Each hand or foot that moves comes off its rung towards
   * them and goes onto the next. None off a ladder. */
  private onRungs(
    { figure }: Drawn,
    view: ClimberView,
    at: Point,
  ): {
    readonly hands: readonly [Reach, Reach];
    readonly ankles: readonly [Reach, Reach];
    readonly toes: readonly [number, number];
    readonly limbs: LadderLimbs;
  } | null {
    if (view.ladder === null) {
      return null;
    }
    const [from, to] = this.world.physics.ladder(view.ladder);
    if (from === undefined || to === undefined) {
      return null;
    }
    const rungs = this.kit.rungs(from, to, at);
    const limbs = new LadderHolds(rungs).limbs(rungs.up);
    const { HAND, FOOT } = Climbers.ON_RUNGS;
    const local = (up: number): Vector3 =>
      figure.root.worldToLocal(this.kit.onLadder(from, to, up, this.scratch));
    const hand = (side: 0 | 1): Reach => {
      const { up, moving } = limbs[side];
      const lift = Math.sin(Math.PI * moving);
      const rung = local(up);
      return {
        x: rung.x + (side === 0 ? -1 : 1) * HAND.aside,
        y: rung.y + HAND.lift * lift,
        z: rung.z + HAND.off * lift,
      };
    };
    const foot = (side: 0 | 1): Reach => {
      const { up, moving } = side === 0 ? limbs[2] : limbs[3];
      const lift = Math.sin(Math.PI * moving);
      const rung = local(up);
      // On the ground under the lowest rung, the boot flat on it; on a rung, its sole on top.
      const over = up === 0 ? ClimberGait.ANKLE : FOOT.over;
      return {
        x: rung.x + (side === 0 ? -1 : 1) * FOOT.aside,
        y: rung.y + over + FOOT.lift * lift,
        z: rung.z + FOOT.back + FOOT.off * lift,
      };
    };
    const tip = (side: 0 | 1): number =>
      FOOT.tip * Math.sin(Math.PI * (side === 0 ? limbs[2] : limbs[3]).moving);
    return {
      hands: [hand(0), hand(1)],
      ankles: [foot(0), foot(1)],
      toes: [tip(0), tip(1)],
      limbs,
    };
  }

  /** Where the wrist goes for a hand to grip at `grip`, before the hand's own turn is known: a
   * little under it and back towards the body; `gripRungs` finds it. None for no grip. */
  /** `from` brought `most` nearer `to`, or to it. */
  /** Whether a climber on their feet is on a rope another is on too: neither hanging on it,
   * lowering down it nor hauling on it. */
  private static sharing(view: ClimberView, other: ClimberView | undefined): boolean {
    if (other === undefined || view.hanging || view.lowering || view.hauling) {
      return false;
    }
    const theirs = [other.first, other.second];
    return (
      (view.first !== null && theirs.includes(view.first)) ||
      (view.second !== null && theirs.includes(view.second))
    );
  }

  /** A climber as the physics has them, but their devices off the ropes. */
  private static unroped(view: ClimberView): ClimberView {
    return {
      ...view,
      first: null,
      second: null,
      firstAt: null,
      secondAt: null,
      clipping: null,
      jumarHeld: false,
    };
  }

  private static toward(from: number, to: number, most: number): number {
    return from < to ? Math.min(from + most, to) : Math.max(from - most, to);
  }

  private static wristFor(grip: Reach | null): Reach | null {
    return grip === null ? null : { x: grip.x, y: grip.y - 0.08, z: grip.z + 0.04 };
  }

  /** How much a hand is on what it holds, 0 to 1: nothing held, 0; a hold that doesn't say, all. */
  private static holding(hold: Hold | null): number {
    return hold === null ? 0 : (hold.share ?? 1);
  }

  /** Poses a climber up a ladder again until each hand that holds a rung grips it where
   * `hands` says, in their own frame: the wrist moved by however far the grip is off, as the
   * arm's reach and the hand's turn allow, a few times over. */
  private gripRungs(
    figure: ClimberFigure,
    stance: Stance,
    hands: readonly [Reach | null, Reach | null],
    lookAt: Vector3 | null,
    grips: readonly [number, number],
  ): void {
    let wrists = stance.wrists;
    const moved = (side: 0 | 1): Reach => {
      const wrist = wrists[side];
      const want = hands[side];
      if (want === null) {
        return wrist;
      }
      const grip = figure.fist(side, this.scratch);
      return {
        x: wrist.x + want.x - grip.x,
        y: wrist.y + want.y - grip.y,
        z: wrist.z + want.z - grip.z,
      };
    };
    for (let pass = 0; pass < Climbers.ON_RUNGS.passes; pass += 1) {
      wrists = [moved(0), moved(1)];
      figure.pose({ ...stance, wrists }, 0, lookAt, grips);
    }
  }

  /** How a climber is moving, as the picture poses them. */
  private mode(view: ClimberView): GaitMode {
    if (view.dead || view.down) {
      return "down";
    }
    if (view.falling || view.hanging || view.hauled) {
      return "hanging";
    }
    if (view.onIce && !view.lowering) {
      return "ice";
    }
    if (view.lowering) {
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

  /** The player looked at `world`, a point of the ice, as `hand` swung (#344): its next pick
   * goes in there, as far to the side as the hand reaches. */
  aimFor(hand: Hand, world: Vector3): void {
    const own = this.drawn.find(({ id }) => id === this.world.player);
    if (own?.tools === undefined || own.tools === null) {
      return;
    }
    own.tools.aimFor(hand, this.rightward(own, world));
  }

  /** Where in the world a pick of the player's goes into the ice at `plane`, a point of the
   * physics' plane, aimed by a look that met the ice at `world` (#344): as far to the side of
   * their middle as they looked, within either hand's reach. None before the player is drawn. */
  pickSpot(plane: Point, world: Vector3, into: Vector3): Vector3 | null {
    const own = this.drawn.find(({ id }) => id === this.world.player);
    if (own === undefined) {
      return null;
    }
    const aside = ClimberTools.reach(null, this.rightward(own, world));
    const spot = this.trail.place(plane, aside * this.right(own));
    return into.set(spot.x, spot.y, spot.z);
  }

  /** How far to a climber's right of the trail's middle a point of the world on the ice is, the
   * ice's faces running straight across the trail, as the world's `x` does (`Trail.place`). */
  private rightward(drawn: Drawn, world: Vector3): number {
    return (world.x - this.trail.aside(-world.z)) * this.right(drawn);
  }

  /** Which way along the world's `x` a climber's right is: 1 facing up the valley, -1 down it. */
  private right({ figure }: Drawn): 1 | -1 {
    return this.scratch.set(1, 0, 0).applyQuaternion(figure.root.quaternion).x < 0 ? -1 : 1;
  }

  /** A climber's picks in the ice, the one they hang from first: each where it is in the
   * physics' plane, and in their own frame down the trail's middle, with the way across the ice
   * there, and the way into it, into a face or down into the ground over its lip (#344). */
  private picksOf({ figure }: Drawn, view: ClimberView): readonly ToolPick[] {
    if (!view.onIce) {
      return [];
    }
    const { terrain } = this.world.physics;
    const height = (x: number): number => terrain.height(x);
    return view.picks.map((plane, index) => {
      const hand = view.pickHands[index] ?? "right";
      const spot = this.trail.place(plane);
      const at = figure.root.worldToLocal(new Vector3(spot.x, spot.y, spot.z));
      const across = figure.root
        .worldToLocal(new Vector3(spot.x + 1, spot.y, spot.z))
        .sub(at)
        .normalize();
      // Across the ice to the climber's right, whichever way they face.
      if (across.x < 0) {
        across.negate();
      }
      const way = ClimberTools.intoIce(height, plane);
      const deeper = this.trail.place({
        x: plane.x + way.x * Climbers.INTO,
        y: plane.y + way.y * Climbers.INTO,
      });
      const into = figure.root
        .worldToLocal(new Vector3(deeper.x, deeper.y, deeper.z))
        .sub(at)
        .normalize();
      return { plane, at, across, into, hand };
    });
  }

  /** Whether a climber's tools are wanted out of the pack: on the ice, or on their feet at the
   * foot or the lip of a face of ice with no ladder, to climb it (#344). */
  private readyForIce(id: ClimberId, view: ClimberView): boolean {
    if (view.onIce) {
      return true;
    }
    if (view.falling || view.lowering || view.ladder !== null || view.dead || view.down) {
      return false;
    }
    const wall = this.world.physics.iceWall(id);
    return wall === "foot" || wall === "lip";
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
}
