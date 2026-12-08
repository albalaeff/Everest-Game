import { Matrix4, Mesh, Quaternion, Vector3 } from "three";
import type { BufferGeometry, Group, Material, Object3D } from "three";

import type { Point } from "../physics";
import type { Hand } from "../simulation";
import type { Hold } from "./climber-gait";
import { ClimberRig } from "./climber-rig";
import { HandTool } from "./hand-tools";
import type { ToolKind, ToolPose, ToolShape } from "./hand-tools";
import { SunShadows } from "./sun-shadows";
import type { ToolGlove, ToolHands } from "./tool-hand";

/** How a tool is drawn: its mesh's shape in its own frame, and its material; and the scanned
 * hands closed round its shaft, if the hand's model loaded, which the player's own hands hold it
 * with. */
export interface ToolLook {
  readonly geometry: BufferGeometry;
  readonly material: Material;
  readonly hands?: ToolHands | null;
}

/** A pick's blade as it goes into the ice or comes out of it, in the world, the tool as it's
 * drawn: a point down the middle of the blade a little back from its point, out of the ice; its
 * point, in the ice; and the way through its flat, a length of 1. The ice is cut where the line
 * between the two crosses it, along the blade's flat. */
export interface Blade {
  readonly from: Vector3;
  readonly point: Vector3;
  readonly flat: Vector3;
}

/** What a climber's picks do to the ice, as it happens: one strikes in along its blade, biting
 * poorly or not; one is pulled out of it. `own` says whether it's the player's. */
export interface StrikeSink {
  struck(blade: Blade, poor: boolean, own: boolean): void;
  pulled(blade: Blade, own: boolean): void;
}

/** A pick of a climber's in the ice, as their tools are told of it: where it is in the physics'
 * plane, where in the climber's own frame down the trail's middle, the way across the ice to
 * their right there, and the way into the ice there, each a length of 1, and whose hand's tool
 * it is. */
export interface ToolPick {
  readonly plane: Point;
  readonly at: Vector3;
  readonly across: Vector3;
  readonly into: Vector3;
  readonly hand: Hand;
}

/** What a climber's tools are told each frame: their picks in the ice, the one they hang from
 * first, and whether that one bites poorly; how many tools they carry; and whether the tools are
 * wanted out, on the ice or at a face of it to be climbed. */
export interface ToolsFrame {
  readonly picks: readonly ToolPick[];
  readonly poor: boolean;
  readonly carried: number;
  readonly ready: boolean;
}

/** Where the body the tools are on holds them: the point a hand closes on, in the world; where
 * each forearm is, in the body's own frame, its elbow and its wrist, and each shoulder the arm
 * reaches from; and a hand of its own hidden while the scanned glove is drawn on the tool in its
 * place. 0 the left, 1 the right. */
export interface ToolBody {
  readonly root: Object3D;
  hand(side: 0 | 1, into: Vector3): Vector3;
  forearm(side: 0 | 1, elbow: Vector3, wrist: Vector3): void;
  shoulder(side: 0 | 1, into: Vector3): Vector3;
  hideHand(side: 0 | 1, hidden: boolean): void;
}

/** A tool's scanned hands, and where they're drawn on it, the left's and the right's. */
interface Gloved {
  readonly hands: ToolHands;
  readonly drawn: readonly [Group, Group];
}

/**
 * A climber's ice tools as the 3D picture draws them (#344): the ice axe and, with a second tool,
 * the technical tool, each in its hand, as the physics has them, the axe in the right and the
 * second tool in the left; on the axe alone, the axe in whichever hand last swung it. Each is
 * drawn off the pack at a face of ice, swung into each pick its hand puts in, levered out of it
 * for the next, and strapped on again a while after the climber has left the ice (`HandTool`).
 * Each frame it tells the figure where its hands go, and once the figure is posed, it puts the
 * tools in them, or a tool in the ice where its pick is. The player's own hands, a hand's breadth
 * from their eyes, are the scanned glove closed round each shaft (`ToolHands`), the figure's own
 * hidden: the wrist goes where the glove's is, the elbow the way its forearm goes. Another
 * climber's hands are the figure's own, the shaft through the fist. A hand stays on its tool:
 * a pick the body has climbed past, below the shoulder and out of the arm's reach, as the lower
 * tool is stepping up or both are pulling over a lip, is taken out of the ice into the hand, and
 * a tool the hand can't reach where it is comes with the hand (#373). A pick that strikes the
 * ice, or comes out of it, is told to the picture's ice (`StrikeSink`).
 */
export class ClimberTools {
  /** The tools' shapes, in their own frames: the Grivel axe off the pack, and the technical
   * tool's model (`public/models/gear/ice-tool.glb`), held on its handle between the pinky rest
   * and the trigger, each blade's middle measured off its mesh (`climber-tools.test.ts`); the
   * ones drawn in code are near enough. */
  static readonly SHAPES: Readonly<Record<ToolKind, ToolShape>> = {
    axe: { grip: 0.08, tip: { x: 0.14, y: 0.375 }, blade: { x: 0.09, y: 0.399 } },
    tool: { grip: 0.115, tip: { x: 0.139, y: 0.366 }, blade: { x: 0.089, y: 0.392 } },
  };
  /** How far across the physics' plane the ground is looked at on each side of a pick, to tell
   * a face's from the ground's over its lip, and how near a pick is to be on it, in metres. */
  private static readonly BESIDE = 0.02;
  private static readonly ON = 0.01;
  /** Where the right shoulder is in a climber's frame, the arm reaching from it, and the left's
   * mirrors it; how far past the wrist a hand closes on what it holds (`ClimberFigure.hand`). */
  private static readonly SHOULDER = new Vector3(0.19, 1.43, 0.03);
  private static readonly PALM = 0.085;
  /** How long the tools stay in the hand off the ice before they go back on the pack, in seconds. */
  private static readonly STOW_AFTER = 1.5;
  /** How near two picks are to be the same one, in metres. */
  private static readonly SAME = 1e-3;
  /** How far up the glove's forearm the figure's own forearm ends, into the glove's cuff, so the
   * arm runs on into the hand, in metres. */
  private static readonly TUCK = 0.035;
  /** How far an arm reaches from its shoulder to its wrist, a little short of straight, in
   * metres: the figure's bones (`ClimberRig`). */
  private static readonly ARM = (ClimberRig.UPPER_ARM + ClimberRig.FOREARM) * 0.99;
  /** How far a hand is let be drawn off the tool it holds, the figure's wrist from the glove's or
   * its fist from the grip, in metres, before the tool comes with it: less than the cuff hides. */
  private static readonly OFF_THE_HAND = 0.02;
  /** How far to the side of a climber's middle each hand's pick goes in, in metres, unless the
   * player looked elsewhere; how far each hand reaches, out to its own side and across to the
   * other's; and how far apart, to the side, two picks at about one height stay, the tools' heads
   * side by side. */
  static readonly ASIDE = 0.2;
  private static readonly REACH = { out: 0.45, over: 0.1 };
  private static readonly APART = { side: 0.09, height: 0.25 };
  /** The way into the ice in front of a climber, in their own frame. */
  private static readonly WALL = new Vector3(0, 0, -1);

  private readonly tools: Readonly<Record<ToolKind, HandTool>>;
  private readonly meshes: Readonly<Record<ToolKind, Mesh>>;
  private readonly gloves: Readonly<Record<ToolKind, Gloved | null>>;
  /** Where each tool's hand wants the figure's wrist this frame, in its frame. */
  private readonly wanted: Readonly<Record<ToolKind, Vector3>> = {
    axe: new Vector3(),
    tool: new Vector3(),
  };
  /** Each hand's how much it's on its tool this frame, 0 to 1. */
  private readonly holding: Record<ToolKind, number> = { axe: 0, tool: 0 };
  /** Each forearm as the figure was last posed, the left's and the right's: where its elbow and
   * its wrist are, and the way down it from the elbow, a length of 1, once it's known. */
  private readonly elbows = [new Vector3(), new Vector3()] as const;
  private readonly wrists = [new Vector3(), new Vector3()] as const;
  private readonly ways = [new Vector3(), new Vector3()] as const;
  /** Each shoulder as the figure was last posed, the left's and the right's, and whether it has
   * been. */
  private readonly shoulders = [new Vector3(), new Vector3()] as const;
  private posed = false;
  /** The body whose hands were last hidden, to show them again when the tools are put away. */
  private body: ToolBody | null = null;
  private readonly where = new Vector3();
  private readonly into = new Vector3();
  private readonly unturned = new Matrix4();
  /** Where each tool's pick was last seen in the plane: a new one is a swing. */
  private readonly seen: Record<ToolKind, Point | null> = { axe: null, tool: null };
  /** Where each tool's pick is in the world, as last seen; and the one it's coming out of, which
   * stays where it is in the ice as the body moves on. */
  private readonly inWorld: Readonly<Record<ToolKind, Vector3>> = {
    axe: new Vector3(),
    tool: new Vector3(),
  };
  private readonly leaving: Readonly<Record<ToolKind, Vector3>> = {
    axe: new Vector3(),
    tool: new Vector3(),
  };
  /** The way into the ice at each tool's pick, in the climber's frame, and in the world as last
   * seen; and at the one it's coming out of. */
  private readonly intos: Readonly<Record<ToolKind, Vector3>> = {
    axe: new Vector3(),
    tool: new Vector3(),
  };
  private readonly intoWorld: Readonly<Record<ToolKind, Vector3>> = {
    axe: new Vector3(),
    tool: new Vector3(),
  };
  private readonly leavingInto: Readonly<Record<ToolKind, Vector3>> = {
    axe: new Vector3(0, 0, -1),
    tool: new Vector3(0, 0, -1),
  };
  /** A blade, as the ice is told of it, and the pose it's found off. */
  private readonly blade = { from: new Vector3(), point: new Vector3(), flat: new Vector3() };
  private readonly bladePose: ToolPose = { grip: new Vector3(), turn: new Quaternion() };
  private idle = 0;
  private carried = 1;
  private readonly poses: Readonly<Record<ToolKind, ToolPose>> = {
    axe: { grip: new Vector3(), turn: new Quaternion() },
    tool: { grip: new Vector3(), turn: new Quaternion() },
  };
  private readonly shown: Record<ToolKind, boolean> = { axe: false, tool: false };
  private readonly scratch = new Vector3();
  /** How far to the side each tool's pick is, and where in the climber's frame, this frame. */
  private readonly asides: Record<ToolKind, number> = { axe: ClimberTools.ASIDE, tool: -0.2 };
  private readonly picked: Readonly<Record<ToolKind, Vector3>> = {
    axe: new Vector3(),
    tool: new Vector3(),
  };
  /** Where the player looked, to the side of their middle, for each hand's next pick (#344). */
  private readonly aimed: Record<Hand, number | null> = { left: null, right: null };

  /** The tools of the climber whose figure is `parent`; `own` says it's the player's, whose hands
   * are the scanned glove's; `ice` is told of their picks' strikes. */
  constructor(
    looks: Readonly<Record<ToolKind, ToolLook>>,
    private readonly parent: Object3D,
    private readonly own = false,
    private readonly ice: StrikeSink | null = null,
  ) {
    this.tools = {
      axe: new HandTool("axe", 1, ClimberTools.SHAPES.axe),
      tool: new HandTool("tool", -1, ClimberTools.SHAPES.tool),
    };
    const mesh = ({ geometry, material }: ToolLook): Mesh => {
      const made = new Mesh(geometry, material);
      made.layers.set(SunShadows.CLIMBERS);
      made.visible = false;
      made.matrixAutoUpdate = true;
      parent.add(made);
      return made;
    };
    this.meshes = { axe: mesh(looks.axe), tool: mesh(looks.tool) };
    this.gloves = {
      axe: ClimberTools.gloved(own ? looks.axe.hands : null, this.meshes.axe),
      tool: ClimberTools.gloved(own ? looks.tool.hands : null, this.meshes.tool),
    };
  }

  /** How far to the right of a climber's middle a pick goes in when they looked `aside` metres to
   * its right: as far as `hand` reaches, or either hand, for a hand not yet chosen. */
  static reach(hand: Hand | null, aside: number): number {
    const { out, over } = ClimberTools.REACH;
    const low = hand === "right" ? -over : -out;
    const high = hand === "left" ? over : out;
    return Math.min(Math.max(aside, low), high);
  }

  /** The player looked `aside` metres to the right of their middle as `hand` swung: its next
   * pick goes in there, as far as the hand reaches. */
  aimFor(hand: Hand, aside: number): void {
    this.aimed[hand] = ClimberTools.reach(hand, aside);
  }

  /** How far up on their front points the climber is for a swing of either tool's, 0 to 1
   * (`HandTool.swinging`, #372). */
  get swinging(): number {
    return Math.max(...this.carrying().map((kind) => this.tools[kind].swinging), 0);
  }

  /** Whether the axe is out of the pack: in the hand, or on its way off it or onto it. */
  get axeOut(): boolean {
    return this.tools.axe.shown;
  }

  /**
   * A frame, `seconds` after the last: each tool swung into a new pick of its hand's, levered out
   * of one gone from the ice, drawn off the pack at a face, or strapped on a while after; and
   * where each hand goes for it, in the climber's frame, or none for a hand with no tool to hold
   * or reach for.
   */
  update(seconds: number, frame: ToolsFrame): readonly [Hold | null, Hold | null] {
    this.carried = frame.carried;
    const { axe, tool } = this.tools;
    // On the axe alone, it's in the hand that last swung it.
    const lone = frame.carried < 2 ? frame.picks[0] : undefined;
    if (lone !== undefined) {
      axe.side = lone.hand === "left" ? -1 : 1;
    }
    for (const kind of this.carrying()) {
      const held = this.tools[kind];
      const hand: Hand = held.side < 0 ? "left" : "right";
      const pick = frame.picks.find((one) => one.hand === hand) ?? null;
      const poor = pick !== null && pick === frame.picks[0] && frame.poor;
      const was = this.seen[kind];
      if (pick !== null) {
        const same =
          was !== null &&
          Math.abs(was.x - pick.plane.x) < ClimberTools.SAME &&
          Math.abs(was.y - pick.plane.y) < ClimberTools.SAME;
        if (!same) {
          // A new pick goes in where the player looked for it, or to its hand's side.
          const aside =
            this.aimed[hand] ?? (hand === "left" ? -ClimberTools.ASIDE : ClimberTools.ASIDE);
          this.asides[kind] = this.besideTheOther(kind, pick, aside);
          this.aimed[hand] = null;
        }
        const at = this.picked[kind].copy(pick.at).addScaledVector(pick.across, this.asides[kind]);
        const into = this.intos[kind].copy(pick.into);
        if (same) {
          held.stayIn({ at, poor, into });
        } else {
          if (was !== null) {
            this.leftBehind(kind);
          }
          held.swingTo({ at, poor, into });
          this.seen[kind] = pick.plane;
        }
        this.parent.localToWorld(this.inWorld[kind].copy(at));
        this.intoWorld[kind].copy(into).transformDirection(this.parent.matrixWorld);
        if (same && this.outOfReach(kind, held)) {
          // Climbed up past it, as past the lower tool or over a lip onto both: out of the ice.
          this.leftBehind(kind);
          held.release();
        }
      } else if (was !== null) {
        this.leftBehind(kind);
        held.release();
        this.seen[kind] = null;
      }
      held.leaveFrom(
        this.parent.worldToLocal(this.where.copy(this.leaving[kind])),
        this.into.copy(this.leavingInto[kind]).transformDirection(this.inverse()),
      );
      if (frame.ready && held.where === "pack") {
        held.draw();
      }
      this.holding[kind] = 0;
    }
    const inHand = this.carrying().some((kind) => this.tools[kind].where === "hand");
    this.idle = !frame.ready && inHand ? this.idle + seconds : 0;
    for (const kind of this.carrying()) {
      const held = this.tools[kind];
      if (this.idle > ClimberTools.STOW_AFTER && held.where === "hand" && !held.moving) {
        held.stow();
      }
      held.advance(seconds);
    }
    // A second tool left behind in a camp is on the pack, unseen.
    if (frame.carried < 2 && tool.where !== "pack") {
      tool.stow();
    }
    const holds: [Hold | null, Hold | null] = [null, null];
    for (const kind of ["axe", "tool"] as const) {
      const held = this.tools[kind];
      const pose = held.pose(ClimberTools.WALL, this.poses[kind]);
      const carried = kind === "axe" || frame.carried >= 2;
      this.shown[kind] = pose !== null && carried && held.shown;
      this.holding[kind] = pose !== null && carried ? held.holding : 0;
      if (pose !== null && this.holding[kind] > 0) {
        holds[held.side < 0 ? 0 : 1] = this.reachFor(kind, pose, held.side);
      }
    }
    for (const kind of this.carrying()) {
      this.tell(kind);
    }
    return holds;
  }

  /**
   * The way into the ice at a pick at `pick`, a point of the physics' plane, the ground `height`
   * high at each `x` across it: into a face, the way the ground rises past it, where the pick is
   * below the face's top; otherwise square into the ground, down into it over a face's lip, a
   * length of 1.
   */
  static intoIce(height: (x: number) => number, pick: Point): Point {
    const { BESIDE, ON } = ClimberTools;
    const before = height(pick.x - BESIDE);
    const after = height(pick.x + BESIDE);
    if (pick.y < Math.max(before, after) - ON) {
      return { x: after > before ? 1 : -1, y: 0 };
    }
    const rise = (after - before) / (2 * BESIDE);
    const length = Math.hypot(rise, 1);
    return { x: rise / length, y: -1 / length };
  }

  /** Once the figure is posed: each tool shown where its hand holds it, or its pick in the ice
   * where that is, and between the two over the strike; the scanned glove on it in the player's
   * hand, the figure's own hidden. */
  place(body: ToolBody): void {
    this.body = body;
    for (const side of [0, 1] as const) {
      body.forearm(side, this.elbows[side], this.wrists[side]);
      body.shoulder(side, this.shoulders[side]);
      const way = this.ways[side].copy(this.wrists[side]).sub(this.elbows[side]);
      way.multiplyScalar(way.lengthSq() > 1e-8 ? 1 / way.length() : 0);
    }
    this.posed = true;
    const hidden: [boolean, boolean] = [false, false];
    for (const kind of ["axe", "tool"] as const) {
      const mesh = this.meshes[kind];
      mesh.visible = this.shown[kind];
      const gloved = this.gloves[kind];
      const held = this.tools[kind];
      const side = held.side < 0 ? 0 : 1;
      if (gloved !== null) {
        gloved.drawn[0].visible = side === 0;
        gloved.drawn[1].visible = side === 1;
      }
      if (!mesh.visible) {
        continue;
      }
      const { grip, turn } = this.poses[kind];
      // Where the hand is, the tool goes with it, unless its pick holds it in the ice: the glove's
      // wrist to the figure's, or the grip to the figure's fist.
      const off = this.scratch;
      if (gloved === null) {
        body.root.worldToLocal(body.hand(side, off)).sub(grip);
      } else {
        off.copy(this.wrists[side]).sub(this.wanted[kind]);
        hidden[side] = true;
      }
      // In the ice it stays at its pick, unless the arm can't reach it there: then it comes with
      // the hand as far as it must, as a pick does that's being pulled out.
      const apart = off.length();
      const follow = Math.max(
        1 - held.pinned,
        apart > ClimberTools.OFF_THE_HAND ? 1 - ClimberTools.OFF_THE_HAND / apart : 0,
      );
      const at = off.multiplyScalar(follow).add(grip);
      // The tool's own frame: its spike's point back down the shaft from the grip.
      mesh.position.set(0, -ClimberTools.SHAPES[kind].grip, 0).applyQuaternion(turn).add(at);
      mesh.quaternion.copy(turn);
    }
    body.hideHand(0, hidden[0]);
    body.hideHand(1, hidden[1]);
  }

  /** Nothing in the hands: in a tent, the tools are on the pack where it's leant. */
  stowed(): void {
    for (const kind of ["axe", "tool"] as const) {
      this.meshes[kind].visible = false;
      this.shown[kind] = false;
    }
    this.body?.hideHand(0, false);
    this.body?.hideHand(1, false);
  }

  /** Where to the side a new pick of `kind`'s goes, wanted `aside`: beside the other tool's,
   * to its own hand's side, where the other's is in the ice at about the same height, so the
   * heads don't go through each other. */
  private besideTheOther(kind: ToolKind, pick: ToolPick, aside: number): number {
    const other = kind === "axe" ? "tool" : "axe";
    const there = this.seen[other];
    if (there === null || this.carried < 2) {
      return aside;
    }
    const { side, height } = ClimberTools.APART;
    const theirs = this.asides[other];
    if (Math.abs(there.y - pick.plane.y) >= height || Math.abs(aside - theirs) >= side) {
      return aside;
    }
    return theirs + (pick.hand === "left" ? -side : side);
  }

  /** The tools the climber carries: the axe, and the second tool with it. */
  private carrying(): readonly ToolKind[] {
    return this.carried >= 2 ? ["axe", "tool"] : this.carried >= 1 ? ["axe"] : [];
  }

  /** Where the wrist goes for a hand to hold a tool where its pose has it. The scanned glove's
   * wrist, where it is on the tool, a little up its forearm, and the elbow the way that goes; or,
   * the figure's own hand, a palm's length back from the grip down the forearm as it was last
   * drawn, or towards the shoulder before it has been. */
  private reachFor(kind: ToolKind, { grip, turn }: ToolPose, side: 1 | -1): Hold {
    const at = side < 0 ? 0 : 1;
    const glove: ToolGlove | undefined = this.gloves[kind]?.hands.gloves[at];
    const wanted = this.wanted[kind];
    const share = this.holding[kind];
    if (glove !== undefined && this.shown[kind]) {
      const elbow = this.into.copy(glove.forearm).applyQuaternion(turn);
      wanted
        .copy(glove.wrist)
        .setY(glove.wrist.y - ClimberTools.SHAPES[kind].grip)
        .applyQuaternion(turn)
        .add(grip)
        .addScaledVector(elbow, ClimberTools.TUCK);
      return {
        x: wanted.x,
        y: wanted.y,
        z: wanted.z,
        elbow: { x: elbow.x, y: elbow.y, z: elbow.z },
        share,
      };
    }
    const way = this.ways[at];
    if (way.lengthSq() < 0.5) {
      const { SHOULDER } = ClimberTools;
      way
        .copy(grip)
        .sub(this.where.set(SHOULDER.x * side, SHOULDER.y, SHOULDER.z))
        .normalize();
    }
    wanted.copy(grip).addScaledVector(way, -ClimberTools.PALM);
    return { x: wanted.x, y: wanted.y, z: wanted.z, share };
  }

  /** Whether a tool settled in the ice is out of its hand's reach below the shoulder, as the hand
   * last reached for it: the body has climbed up past its pick. One above the shoulder they hang
   * from, however far they stretch for it. */
  private outOfReach(kind: ToolKind, held: HandTool): boolean {
    if (!this.posed || held.where !== "ice" || held.moving) {
      return false;
    }
    const shoulder = this.shoulders[held.side < 0 ? 0 : 1];
    const wanted = this.wanted[kind];
    return wanted.y < shoulder.y && wanted.distanceTo(shoulder) >= ClimberTools.ARM;
  }

  /** A tool's pick is coming out of the ice where it was last seen in it, which stays where it
   * is in the world as the body moves on. */
  private leftBehind(kind: ToolKind): void {
    this.leaving[kind].copy(this.inWorld[kind]);
    this.leavingInto[kind].copy(this.intoWorld[kind]);
  }

  /** The climber's frame's turn back out of the world's, for a way in the world. */
  private inverse(): Matrix4 {
    return this.unturned.copy(this.parent.matrixWorld).invert();
  }

  /** Tells the ice of a tool's pick that struck it this frame, or came out of it: along its
   * blade, as the tool rests in the ice at that pick once the weight is on it, which is where
   * it's drawn while the pick is in. */
  private tell(kind: ToolKind): void {
    const { ice } = this;
    const held = this.tools[kind];
    if (ice === null) {
      return;
    }
    const struck = held.hit ? held.inIce : null;
    const out = held.pulledOut;
    const pose =
      struck !== null || out !== null
        ? held.settled(ClimberTools.WALL, this.bladePose, struck === null)
        : null;
    if (pose === null) {
      return;
    }
    const { grip, turn } = pose;
    const shape = ClimberTools.SHAPES[kind];
    const { blade } = this;
    this.parent.updateMatrixWorld();
    const { matrixWorld } = this.parent;
    const inWorld = (x: number, y: number, into: Vector3): Vector3 =>
      into
        .set(x, y - shape.grip, 0)
        .applyQuaternion(turn)
        .add(grip)
        .applyMatrix4(matrixWorld);
    inWorld(shape.blade.x, shape.blade.y, blade.from);
    inWorld(shape.tip.x, shape.tip.y, blade.point);
    blade.flat.set(0, 0, 1).applyQuaternion(turn).transformDirection(matrixWorld);
    if (struck !== null) {
      ice.struck(blade, struck.poor, this.own);
    } else {
      ice.pulled(blade, this.own);
    }
  }

  /** The scanned hands drawn on a tool, hidden until it's in one of them; none without them. */
  private static gloved(hands: ToolHands | null | undefined, mesh: Mesh): Gloved | null {
    if (hands === null || hands === undefined) {
      return null;
    }
    const drawn = [hands.hand(0), hands.hand(1)] as const;
    for (const group of drawn) {
      group.visible = false;
      group.traverse((part) => part.layers.set(SunShadows.CLIMBERS));
      mesh.add(group);
    }
    return { hands, drawn };
  }
}
