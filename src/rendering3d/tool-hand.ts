import { Group, Matrix4, Mesh, Vector3 } from "three";
import type { BufferAttribute, BufferGeometry, Material } from "three";

import { GloveHand } from "./glove-hand";
import type { HandModel } from "./glove-hand";
import { HandGrip } from "./hand-grip";
import type { CaseShape, Grip } from "./hand-grip";
import { HandRig } from "./hand-rig";

/** A tool's shaft where a hand closes on it, in the tool's own frame (`ToolShape`'s: the shaft up
 * `y`, the pick out along `x`), in metres: where its middle is along `x`, how wide it is that way,
 * in the pick's plane, and how thick it is across that. */
export interface Shaft {
  readonly middle: number;
  readonly width: number;
  readonly depth: number;
}

/** How the right hand closes on a shaft (`ToolHands.HOLD` has the words for each), in metres,
 * in the frame `HandGrip` takes. */
export interface ShaftHold {
  readonly ahead: number;
  readonly above: number;
  readonly slant: number;
  readonly elbow: { readonly back: number; readonly down: number; readonly out: number };
  readonly thumb: { readonly across: number; readonly below: number; readonly out: number };
}

/** A hand closed round a tool's shaft, in the tool's own frame: the glove's skin and the suit's
 * cuff on its wrist; where the wrist's joint is, and the way from it up the forearm towards the
 * elbow, a length of 1. */
export interface ToolGlove {
  readonly glove: BufferGeometry;
  readonly cuff: BufferGeometry;
  readonly wrist: Vector3;
  readonly forearm: Vector3;
}

/**
 * A climber's hands on one of their ice tools: the scanned hand in its liner glove (`HandModel`),
 * the shaft in its palm, its fingers closed round the shaft's edge on the pick's side, each bone
 * stopping where it touches (`HandGrip`); the knuckles running down the shaft at a slant, as a hand
 * hangs from a tool; the thumb round the back of it; the wrist bent towards where the forearm
 * goes, down the shaft and back from the pick. Worked out once, in the tool's own frame, so a hand
 * goes wherever its tool goes, swung or in the ice: the right hand's, and the left's, the right's
 * mirrored across the pick's plane.
 */
export class ToolHands {
  /**
   * How the right hand closes on a shaft, in metres in the frame `HandGrip` takes, `x` across the
   * shaft from the pick's side, `y` up it, `z` out of its side the fingers close round to: the
   * index finger's knuckle, `ahead` of the shaft's back edge, so the palm lies across the shaft
   * and the ball of the thumb behind it, off it, as a palm does round a handle, and `above` the
   * grip; the way the knuckles run down from it, towards the pick's side, slanting across the palm
   * as they do round a tool hung from; the way the forearm goes from the wrist, back from the
   * pick, down the shaft and out from the body; where the thumb's pad rests, round the back of
   * the shaft.
   */
  static readonly HOLD: ShaftHold = {
    ahead: 0.026,
    above: 0.034,
    slant: 0.2,
    elbow: { back: 0.62, down: 0.78, out: 0.12 },
    thumb: { across: 0.45, below: 0.018, out: 0.004 },
  };
  /** How long a piece of the shaft the hand closes on: longer than the hand is wide, so its ends
   * don't come into it. */
  private static readonly LENGTH = 0.26;
  /** How much of the suit's sleeve goes up the forearm from the cuff, into the figure's own. */
  private static readonly SLEEVE = 0.07;
  /** Where the shaft is cut to measure it, about the grip: the middle cut of the three, by how
   * wide each is, is the shaft's, a pinky rest or a trigger at one end aside. */
  private static readonly CUTS = [-0.02, 0, 0.02];
  /** A shaft for a mesh with no cut at the grip: a technical tool's, near enough. */
  private static readonly PLAIN: Shaft = { middle: 0, width: 0.032, depth: 0.022 };

  /** The left hand and the right, each on the tool. */
  readonly gloves: readonly [ToolGlove, ToolGlove];
  /** How many triangles a hand is drawn with, its cuff with it. */
  readonly triangles: number;

  /** The right hand from `model` closed round `shaft` with its middle `grip` metres up it, as
   * `holding` says, and the left mirrored from it; drawn in `model`'s material, the cuff in
   * `cloth`. */
  constructor(
    private readonly model: HandModel,
    grip: number,
    shaft: Shaft,
    private readonly cloth: Material,
    holding: ShaftHold = ToolHands.HOLD,
  ) {
    const rig = new HandRig(model.geometry, model.bones);
    const hold = new HandGrip(rig, ToolHands.grip(shaft, holding));
    const glove = model.geometry.clone();
    for (const name of ["position", "normal"]) {
      glove.setAttribute(name, (glove.getAttribute(name) as BufferAttribute).clone());
    }
    rig.skin(glove);
    // From the grip's frame into the tool's: turned half round its shaft, so the pick's side is
    // the tool's `+x`, and up to the grip.
    const toTool = new Matrix4()
      .makeRotationY(Math.PI)
      .setPosition(shaft.middle, grip, 0)
      .multiply(hold.place);
    glove.applyMatrix4(toTool);
    glove.computeBoundingSphere();
    const arm = rig.matrices[rig.bone("arm")] ?? new Matrix4();
    const cuff = GloveHand.sleeve(rig, ToolHands.SLEEVE).applyMatrix4(toTool.clone().multiply(arm));
    cuff.computeBoundingSphere();
    const wrist = new Vector3().applyMatrix4(toTool);
    const forearm = rig.along.clone().negate().transformDirection(arm).transformDirection(toTool);
    const right: ToolGlove = { glove, cuff, wrist, forearm };
    const left: ToolGlove = {
      glove: GloveHand.mirrored(glove, 2),
      cuff: GloveHand.mirrored(cuff, 2),
      wrist: wrist.clone().setZ(-wrist.z),
      forearm: forearm.clone().setZ(-forearm.z),
    };
    this.gloves = [left, right];
    const count = (geometry: BufferGeometry): number =>
      (geometry.index?.count ?? geometry.getAttribute("position").count) / 3;
    this.triangles = count(glove) + count(cuff);
  }

  /** A hand to draw on a tool: 0 the left, 1 the right, in the tool's own frame. */
  hand(side: 0 | 1): Group {
    const { glove, cuff } = this.gloves[side];
    const group = new Group();
    const meshes = [new Mesh(glove, this.model.material), new Mesh(cuff, this.cloth)];
    for (const mesh of meshes) {
      // Where its tool is, and nowhere else: a hand closed on the shaft goes with it.
      mesh.matrixAutoUpdate = false;
      group.add(mesh);
    }
    return group;
  }

  /** A tool's shaft where a hand closes on it, measured from its mesh, `grip` metres up it: cut
   * across there, and a little below and above, and the middle cut by width kept. */
  static shaft(geometry: BufferGeometry, grip: number): Shaft {
    const cuts = ToolHands.CUTS.map((off) => ToolHands.cut(geometry, grip + off))
      .filter((cut) => cut !== null)
      .sort((one, other) => one.width - other.width);
    return cuts[Math.floor(cuts.length / 2)] ?? ToolHands.PLAIN;
  }

  /** A shaft as the hand closes round it, in `HandGrip`'s terms, its middle at the grip: a long
   * box, its edges rounded nearly as far as it's thin. */
  static shape({ width, depth }: Shaft): CaseShape {
    return { width, height: ToolHands.LENGTH, depth, round: Math.min(width, depth) * 0.48 };
  }

  /** How the right hand holds a shaft, in `HandGrip`'s terms. */
  private static grip(shaft: Shaft, holding: ShaftHold): Grip {
    const { ahead, above, slant, elbow, thumb } = holding;
    const { width, depth } = shaft;
    return {
      ...ToolHands.shape(shaft),
      knuckle: new Vector3(width / 2 - ahead, above, 0),
      knuckles: new Vector3(-slant, -1, 0).normalize(),
      elbow: new Vector3(elbow.back, -elbow.down, -elbow.out).normalize(),
      thumbRest: new Vector3(
        (width / 2) * thumb.across,
        above - thumb.below,
        depth / 2 + thumb.out,
      ),
      thumbed: [],
    };
  }

  /** The shaft cut across at `height`: where the mesh's edges cross it, how far they spread each
   * way. None if nothing's there. */
  private static cut(geometry: BufferGeometry, height: number): Shaft | null {
    const position = geometry.getAttribute("position");
    const index = geometry.getIndex();
    const corners = index === null ? position.count : index.count;
    const one = new Vector3();
    const other = new Vector3();
    const low = new Vector3(Infinity, 0, Infinity);
    const high = new Vector3(-Infinity, 0, -Infinity);
    const corner = (at: number): number => (index === null ? at : index.getX(at));
    for (let first = 0; first + 2 < corners; first += 3) {
      for (let edge = 0; edge < 3; edge += 1) {
        one.fromBufferAttribute(position, corner(first + edge));
        other.fromBufferAttribute(position, corner(first + ((edge + 1) % 3)));
        if ((one.y - height) * (other.y - height) >= 0) {
          continue;
        }
        one.lerp(other, (height - one.y) / (other.y - one.y));
        low.min(one);
        high.max(one);
      }
    }
    if (!Number.isFinite(low.x)) {
      return null;
    }
    return { middle: (low.x + high.x) / 2, width: high.x - low.x, depth: high.z - low.z };
  }
}
