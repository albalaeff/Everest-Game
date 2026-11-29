import { Mesh, Quaternion, Vector3 } from "three";
import type { BufferGeometry, Material, Object3D } from "three";

import type { Point } from "../physics";
import type { Hand } from "../simulation";
import type { Reach } from "./climber-gait";
import { HandTool } from "./hand-tools";
import type { ToolKind, ToolPose, ToolShape } from "./hand-tools";
import { SunShadows } from "./sun-shadows";

/** How a tool is drawn: its mesh's shape in its own frame, and its material. */
export interface ToolLook {
  readonly geometry: BufferGeometry;
  readonly material: Material;
}

/** A pick of a climber's in the ice, as their tools are told of it: where it is in the physics'
 * plane, where in the climber's own frame down the trail's middle, the way across the ice to
 * their right there, a length of 1, and whose hand's tool it is. */
export interface ToolPick {
  readonly plane: Point;
  readonly at: Vector3;
  readonly across: Vector3;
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

/** Where the body the tools are on holds them: the point a hand closes on, in the world. */
export interface ToolBody {
  readonly root: Object3D;
  hand(side: 0 | 1, into: Vector3): Vector3;
}

/**
 * A climber's ice tools as the 3D picture draws them (#344): the ice axe and, with a second tool,
 * the technical tool, each in its hand, as the physics has them, the axe in the right and the
 * second tool in the left; on the axe alone, the axe in whichever hand last swung it. Each is
 * drawn off the pack at a face of ice, swung into each pick its hand puts in, levered out of it
 * for the next, and strapped on again a while after the climber has left the ice (`HandTool`).
 * Each frame it tells the figure where its hands go, and once the figure is posed, it puts the
 * tools in them, or a tool in the ice where its pick is.
 */
export class ClimberTools {
  /** The tools' shapes, in their own frames: the Grivel axe off the pack, and the technical
   * tool's model (`public/models/gear/ice-tool.glb`); the ones drawn in code are near enough. */
  static readonly SHAPES: Readonly<Record<ToolKind, ToolShape>> = {
    axe: { grip: 0.08, tip: { x: 0.14, y: 0.375 } },
    tool: { grip: 0.09, tip: { x: 0.139, y: 0.366 } },
  };
  /** Where the right shoulder is in a climber's frame, the arm reaching from it, and the left's
   * mirrors it; how far past the wrist a hand closes on what it holds (`ClimberFigure.hand`). */
  private static readonly SHOULDER = new Vector3(0.19, 1.43, 0.03);
  private static readonly PALM = 0.085;
  /** How long the tools stay in the hand off the ice before they go back on the pack, in seconds. */
  private static readonly STOW_AFTER = 1.5;
  /** How near two picks are to be the same one, in metres. */
  private static readonly SAME = 1e-3;
  /** How far to the side of a climber's middle each hand's pick goes in, in metres, unless the
   * player looked elsewhere; how far each hand reaches, out to its own side and across to the
   * other's; and how far apart, to the side, two picks at about one height stay, the tools' heads
   * side by side. */
  private static readonly ASIDE = 0.2;
  private static readonly REACH = { out: 0.45, over: 0.1 };
  private static readonly APART = { side: 0.09, height: 0.25 };
  /** The way into the ice in front of a climber, in their own frame. */
  private static readonly WALL = new Vector3(0, 0, -1);

  private readonly tools: Readonly<Record<ToolKind, HandTool>>;
  private readonly meshes: Readonly<Record<ToolKind, Mesh>>;
  /** Where each tool's pick was last seen in the plane: a new one is a swing. */
  private readonly seen: Record<ToolKind, Point | null> = { axe: null, tool: null };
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

  constructor(looks: Readonly<Record<ToolKind, ToolLook>>, parent: Object3D) {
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

  /** Whether the axe is out of the pack: in the hand, or on its way off it or onto it. */
  get axeOut(): boolean {
    return this.tools.axe.shown;
  }

  /**
   * A frame, `seconds` after the last: each tool swung into a new pick of its hand's, levered out
   * of one gone from the ice, drawn off the pack at a face, or strapped on a while after; and
   * where each hand goes for it, in the climber's frame, or none for a hand with no tool shown.
   */
  update(seconds: number, frame: ToolsFrame): readonly [Reach | null, Reach | null] {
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
        if (same) {
          held.stayIn({ at, poor });
        } else {
          held.swingTo({ at, poor });
          this.seen[kind] = pick.plane;
        }
      } else if (was !== null) {
        held.release();
        this.seen[kind] = null;
      }
      if (frame.ready && held.where === "pack") {
        held.draw();
      }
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
    const holds: [Reach | null, Reach | null] = [null, null];
    for (const kind of ["axe", "tool"] as const) {
      const held = this.tools[kind];
      const pose = held.pose(ClimberTools.WALL, this.poses[kind]);
      this.shown[kind] = pose !== null && (kind === "axe" || frame.carried >= 2);
      if (pose !== null && this.shown[kind]) {
        holds[held.side < 0 ? 0 : 1] = this.wrist(pose.grip, held.side);
      }
    }
    return holds;
  }

  /** Once the figure is posed: each tool shown where its hand holds it, or its pick in the ice
   * where that is, and between the two over the strike. */
  place(body: ToolBody): void {
    for (const kind of ["axe", "tool"] as const) {
      const mesh = this.meshes[kind];
      mesh.visible = this.shown[kind];
      if (!mesh.visible) {
        continue;
      }
      const held = this.tools[kind];
      const { grip, turn } = this.poses[kind];
      const hand = body.root.worldToLocal(body.hand(held.side < 0 ? 0 : 1, this.scratch));
      const at = hand.lerp(grip, held.pinned);
      // The tool's own frame: its spike's point back down the shaft from the grip.
      mesh.position.set(0, -ClimberTools.SHAPES[kind].grip, 0).applyQuaternion(turn).add(at);
      mesh.quaternion.copy(turn);
    }
  }

  /** Nothing in the hands: in a tent, the tools are on the pack where it's leant. */
  stowed(): void {
    for (const kind of ["axe", "tool"] as const) {
      this.meshes[kind].visible = false;
      this.shown[kind] = false;
    }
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

  /** Where the wrist is for a hand to close on a grip: a palm's length back from it towards
   * its shoulder. */
  private wrist(grip: Vector3, side: 1 | -1): Reach {
    const { SHOULDER, PALM } = ClimberTools;
    const way = this.scratch.copy(grip).sub(SHOULDER.clone().setX(SHOULDER.x * side));
    const far = way.length();
    way.multiplyScalar(far > 1e-6 ? PALM / far : 0);
    return { x: grip.x - way.x, y: grip.y - way.y, z: grip.z - way.z };
  }
}
