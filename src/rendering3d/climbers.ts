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
import { ClimberTools } from "./climber-tools";
import type { ToolLook, ToolPick } from "./climber-tools";
import type { GarmentModels } from "./garment-models";
import type { GearModels } from "./gear-models";
import type { GaitMode, Stance } from "./climber-gait";
import type { ToolKind } from "./hand-tools";
import type { Spot, Trail } from "./trail";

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
}

/**
 * The climbers in the 3D picture: each one's figure stood where the physics has them, between
 * its last two steps, turned the way they go, and walked by how far they went since the last
 * frame. On a ladder up a wall, or on a face, they turn to face the ice; hanging, they hang;
 * down, they lie. On a face of ice on their tools, each hand holds its tool where its pick is,
 * the left's to the left and the right's to the right, and the boots kick in under them; at a
 * face's foot or its lip the tools come off the pack into the hands (#344). Their rope work is
 * their `ClimberRopes`: the cowstails from the harness to the jumar and the carabiner, and the
 * hands clipping them, sliding the jumar and holding the rope (#329). The player's own figure is
 * the body they look down at, and their eyes are its eyes.
 */
export class Climbers {
  /** How far a climber on a wall stands off from it, in metres, and how fast a body turns. */
  private static readonly OFF_THE_WALL = 0.34;
  private static readonly TURN = 7;
  /** How far in a frame is a climber put somewhere, not walked there, in metres. */
  private static readonly JUMP = 1.5;
  /** How near the player another climber is stood aside, and how far aside, in metres. */
  private static readonly ELBOW_ROOM = 0.7;
  /** How far off another climber is drawn with the coarse figure, and how near one looks at
   * the player, in metres. */
  private static readonly FAR_OFF = 16;
  private static readonly NEAR_BY = 6;

  readonly group = new Group();
  private readonly drawn: readonly Drawn[];
  private readonly points = new SteppedPoints();
  private readonly feet = new Vector3();
  /** Where the player's eyes were last drawn: those near look at them. */
  private readonly seen = new Vector3(Number.NaN, 0, 0);
  private readonly scratch = new Vector3();

  constructor(
    private readonly world: SceneWorld,
    private readonly trail: Trail,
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
  ) {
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
      const { COLOURS } = ClimberRopes;
      const rope = new ClimberRopes(
        ropes,
        own ? COLOURS.player : outfit === ClimberFigure.SHERPA ? COLOURS.sherpa : COLOURS.other,
      );
      this.group.add(figure.root, rope.group);
      return {
        id,
        figure,
        gait: new ClimberGait(),
        tools: tools === null ? null : new ClimberTools(tools, figure.root),
        ropes: rope,
        heading: 0,
        way: 1,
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
      const wanted = up + (drawn.way > 0 ? 0 : Math.PI);
      const off = Math.atan2(Math.sin(wanted - drawn.heading), Math.cos(wanted - drawn.heading));
      drawn.heading += drawn.last === null ? off : off * Math.min(seconds * Climbers.TURN, 1);

      const { last } = drawn;
      const dx = last === null ? 0 : at.x - last.x;
      const dy = last === null ? 0 : at.y - last.y;
      const far = Math.hypot(dx, dy);
      const forwards = onAWall ? Math.sign(dy) : Math.sign(dx * drawn.way) || Math.sign(dy);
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
      const back = onAWall
        ? Climbers.OFF_THE_WALL
        : mode === "ground"
          ? this.offAWall(physics.along(drawn.id), drawn.way, view)
          : 0;
      const lying = mode === "down" ? 1 : 0;
      drawn.figure.place(
        place.x + Math.sin(drawn.heading) * back,
        place.y,
        place.z + Math.cos(drawn.heading) * back,
        drawn.heading,
        lying,
      );
      drawn.figure.root.updateMatrixWorld(true);
      const along = physics.along(drawn.id);
      const { way } = drawn;
      drawn.ropes.show(true);
      const hands = drawn.ropes.reach(view, drawn.figure, seconds, way);
      const tools = drawn.tools?.update(seconds, {
        picks: this.picksOf(drawn, view),
        poor: view.pickPoor,
        carried: view.gear.tools,
        ready: this.readyForIce(drawn.id, view),
      }) ?? [null, null];
      const stance = drawn.gait.step({
        metres,
        seconds,
        mode,
        ground: (ahead) => physics.terrain.point(along + way * ahead).y - view.y,
        holds: [tools[0] ?? hands.holds[0], tools[1] ?? hands.holds[1]],
      });
      // Far off, the coarse figure; near, a climber looks at the player.
      const away = Number.isNaN(this.seen.x)
        ? 0
        : this.scratch.set(place.x, place.y, place.z).distanceTo(this.seen);
      drawn.figure.detail(drawn.id === player || away < Climbers.FAR_OFF);
      const looking = drawn.id !== player && away < Climbers.NEAR_BY && !Number.isNaN(this.seen.x);
      const holding = mode === "across" || onAWall || mode === "hanging";
      drawn.figure.pose(stance, seconds, looking ? this.seen : null, [
        holding || tools[0] !== null ? 1 : hands.grips[0],
        holding || tools[1] !== null ? 1 : hands.grips[1],
      ]);
      if (drawn.tools !== null) {
        drawn.tools.place(drawn.figure);
        drawn.figure.axeOnPack = !drawn.tools.axeOut;
      }
      drawn.ropes.hold(view, drawn.figure);
      if (drawn.id === player) {
        this.feet.set(place.x, place.y, place.z);
      }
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

  /** How many triangles their rope work draws now: their cowstails and their devices. */
  get ropeTriangles(): number {
    return this.drawn.reduce((sum, { ropes }) => sum + ropes.triangles, 0);
  }

  /** The way the player's body faces about the vertical, as last drawn. */
  get playerHeading(): number {
    return this.drawn.find(({ id }) => id === this.world.player)?.heading ?? 0;
  }

  /** Where the player's feet are in the world, as last drawn. */
  get playerFeet(): Vector3 {
    return this.feet;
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
      own === undefined ? into.copy(this.feet) : own.figure.eyes(yaw - own.heading, pitch, into);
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
   * there (#344). */
  private picksOf({ figure }: Drawn, view: ClimberView): readonly ToolPick[] {
    if (!view.onIce) {
      return [];
    }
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
      return { plane, at, across, hand };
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
