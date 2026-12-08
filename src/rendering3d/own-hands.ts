import { Group, Matrix4, Mesh, Vector3 } from "three";
import type { BufferAttribute, BufferGeometry, Material, Object3D } from "three";

import { ClimberFigure } from "./climber-figure";
import { GloveHand } from "./glove-hand";
import type { HandModel } from "./glove-hand";
import { FINGERS, HandRig } from "./hand-rig";
import type { Finger } from "./hand-rig";
import { SunShadows } from "./sun-shadows";
import { ToolHands } from "./tool-hand";
import type { ShaftHold } from "./tool-hand";

/** The player's figure as its hands are drawn: where each hand is and how it's turned, whether
 * another glove is drawn in its place (a tool's, a device's), and swapping it for ours. */
export interface OwnBody {
  readonly root: Object3D;
  handFrame(side: 0 | 1, into: Matrix4): Matrix4;
  handHidden(side: 0 | 1): boolean;
  swapHand(side: 0 | 1, swapped: boolean): void;
}

/** A hand of ours: its glove and the suit's cuff, in a frame of its own, and how that frame sits
 * in the figure's hand's. */
interface Worn {
  readonly group: Group;
  readonly fit: Matrix4;
}

/**
 * The player's own hands as they see them, looking down at their work (#365): the scanned hand
 * in its liner glove (`HandModel`), the suit's cuff on its wrist, wherever a hand of the figure's
 * own would be drawn, a tool's glove or a device's aside. Open as a hand hangs or reaches, its
 * fingers curled a little, more towards the little finger, and drawn together; closed, as the
 * figure's hand grips, round a bar across the palm where the figure's fist has a rung or the rope
 * go through it (`ClimberFigure.FIST`), as round a tool's shaft (`ToolHands`), the forearm
 * straight back from it. Each worked out once, the left mirrored from the right, and set each
 * frame in the figure's hand's frame, the figure's own hand hidden.
 */
export class OwnHands {
  /** How bent each finger's joints are in a hand that hangs, radians from straight: its knuckle,
   * its middle joint and its last, more towards the little finger. */
  private static readonly CURL: Readonly<Record<Finger, readonly [number, number, number]>> = {
    index: [0.3, 0.75, 0.25],
    middle: [0.35, 0.85, 0.3],
    ring: [0.45, 0.9, 0.32],
    pinky: [0.55, 0.95, 0.35],
  };
  /** How bent the thumb's two outer joints are in a hand that hangs, radians from straight. */
  private static readonly THUMB = [0.15, 0.3] as const;
  /** How far the fingers are drawn together from their spread as the scan rests. */
  private static readonly GATHER = 0.5;
  /** What a closed hand closes round, in metres: a rung, or the rope with the glove's fingers
   * round it, across the palm. */
  private static readonly BAR = { middle: 0, width: 0.026, depth: 0.026 };
  /** How a hand closes round a bar across its palm: as round a tool's shaft, but the knuckles
   * along it and the forearm straight back from it. */
  private static readonly ROUND: ShaftHold = {
    ...ToolHands.HOLD,
    slant: 0.12,
    elbow: { back: 1, down: 0.05, out: 0.12 },
  };
  /** The way along a bar in its own frame (`ToolHands`'). */
  private static readonly ALONG = new Vector3(0, 1, 0);
  /** How far the figure's hand grips before ours is drawn closed. */
  private static readonly CLOSED = 0.85;
  /** How far down the hand from the figure's wrist an open glove's is: the figure's sleeve
   * reaches over its wrist (as `ClimberTools.TUCK`). */
  private static readonly TUCK = 0.035;
  /** How much of the suit's sleeve goes up the forearm from an open glove's cuff. */
  private static readonly SLEEVE = 0.07;

  /** The hands, open and closed, the left and the right; drawn in the figure's frame. */
  readonly group = new Group();
  private readonly open: readonly [Worn, Worn];
  private readonly closed: readonly [Worn, Worn];
  /** How many triangles one hand is drawn with, its cuff with it. */
  private readonly each: number;
  private readonly frame = new Matrix4();
  private shown = 0;

  constructor(model: HandModel, cloth: Material) {
    const meshes = (glove: BufferGeometry, cuff: BufferGeometry): Group => {
      const group = new Group();
      group.matrixAutoUpdate = false;
      group.visible = false;
      for (const mesh of [new Mesh(glove, model.material), new Mesh(cuff, cloth)]) {
        mesh.matrixAutoUpdate = false;
        mesh.layers.set(SunShadows.CLIMBERS);
        group.add(mesh);
      }
      this.group.add(group);
      return group;
    };
    // Open: the scan's hand, curled a little more as a hand hangs, in its own frame, its wrist at
    // the middle; the left mirrored across its thumb's way.
    const rig = new HandRig(model.geometry, model.bones);
    const middle = rig.splay("middle");
    for (const finger of FINGERS) {
      const [knuckle, joint, last] = OwnHands.CURL[finger];
      const spread = -(rig.splay(finger) - middle) * OwnHands.GATHER;
      rig.bend(`${finger}1`, knuckle - rig.restBend(`${finger}1`), spread);
      rig.bend(`${finger}2`, joint - rig.restBend(`${finger}2`));
      rig.bend(`${finger}3`, last - rig.restBend(`${finger}3`));
    }
    const [thumb2, thumb3] = OwnHands.THUMB;
    rig.bend("thumb2", thumb2 - rig.restBend("thumb2"));
    rig.bend("thumb3", thumb3 - rig.restBend("thumb3"));
    rig.update();
    const glove = model.geometry.clone();
    for (const name of ["position", "normal"]) {
      glove.setAttribute(name, (glove.getAttribute(name) as BufferAttribute).clone());
    }
    rig.skin(glove);
    glove.computeBoundingSphere();
    const cuff = GloveHand.sleeve(rig, OwnHands.SLEEVE);
    cuff.computeBoundingSphere();
    const wrist = new Vector3();
    const mirror = (way: Vector3): Vector3 => way.clone().setX(-way.x);
    this.open = [
      {
        group: meshes(GloveHand.mirrored(glove, 0), GloveHand.mirrored(cuff, 0)),
        fit: OwnHands.fit(0, wrist, mirror(rig.along), mirror(rig.palmar), OwnHands.wristAt()),
      },
      {
        group: meshes(glove, cuff),
        fit: OwnHands.fit(1, wrist, rig.along, rig.palmar, OwnHands.wristAt()),
      },
    ];
    // Closed: round a bar, in the bar's frame (`ToolHands`'), its middle in the figure's fist.
    const round = new ToolHands(model, 0, OwnHands.BAR, cloth, OwnHands.ROUND);
    const closed = (side: 0 | 1): Worn => {
      const held = round.gloves[side];
      // The palm faces the bar, across it and the forearm, from the wrist's side.
      const palm = new Vector3().crossVectors(OwnHands.ALONG, held.forearm);
      if (palm.dot(held.wrist) > 0) {
        palm.negate();
      }
      const fist = OwnHands.fistAt(side);
      return {
        group: meshes(held.glove, held.cuff),
        fit: OwnHands.fit(side, new Vector3(), held.forearm.clone().negate(), palm, fist),
      };
    };
    this.closed = [closed(0), closed(1)];
    this.each = round.triangles;
  }

  /** How many triangles the hands are drawn with now. */
  get triangles(): number {
    return this.shown;
  }

  /** Once the figure is posed and every other glove placed: each hand of the figure's own that's
   * drawn, ours in its place, open or closed as it `grips`, 0 to 1, the left then the right. */
  place(body: OwnBody, grips: readonly [number, number]): void {
    this.shown = 0;
    for (const side of [0, 1] as const) {
      const free = !body.handHidden(side);
      const closed = grips[side] >= OwnHands.CLOSED;
      const worn = closed ? this.closed[side] : this.open[side];
      const other = closed ? this.open[side] : this.closed[side];
      other.group.visible = false;
      worn.group.visible = free;
      body.swapHand(side, free);
      if (!free) {
        continue;
      }
      worn.group.matrix.copy(body.handFrame(side, this.frame)).multiply(worn.fit);
      worn.group.matrixWorldNeedsUpdate = true;
      this.shown += this.each;
    }
  }

  /** How a glove's frame sits in the figure's hand's (`OwnBody.handFrame`): the glove's way
   * towards its fingers down the hand's `-y`, its palm's way towards the body's middle (the left
   * hand's `+x`, the right's `-x`), and its point `from` at `to`. */
  private static fit(
    side: 0 | 1,
    from: Vector3,
    fingers: Vector3,
    palm: Vector3,
    to: Vector3,
  ): Matrix4 {
    const basis = (along: Vector3, facing: Vector3): Matrix4 => {
      const x = along.clone().normalize();
      const y = facing.clone().addScaledVector(x, -facing.dot(x)).normalize();
      return new Matrix4().makeBasis(x, y, new Vector3().crossVectors(x, y));
    };
    const glove = basis(fingers, palm);
    const hand = basis(new Vector3(0, -1, 0), new Vector3(side === 0 ? 1 : -1, 0, 0));
    const turn = hand.multiply(glove.transpose());
    const moved = from.clone().applyMatrix4(turn);
    return turn.setPosition(to.clone().sub(moved));
  }

  /** Where an open glove's wrist goes in the figure's hand's frame. */
  private static wristAt(): Vector3 {
    return new Vector3(0, -OwnHands.TUCK, 0);
  }

  /** Where a closed hand's bar goes through the figure's fist, in its hand's frame. */
  private static fistAt(side: 0 | 1): Vector3 {
    const { palm, down } = ClimberFigure.FIST;
    return new Vector3(side === 0 ? palm : -palm, -down, 0);
  }
}
