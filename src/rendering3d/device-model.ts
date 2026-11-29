import { Group, Mesh, Vector3 } from "three";
import type { BufferGeometry, Material } from "three";
import { RoundedBoxGeometry } from "three/examples/jsm/geometries/RoundedBoxGeometry.js";
import { mergeVertices } from "three/examples/jsm/utils/BufferGeometryUtils.js";

import type { DeviceDrawing, DrawnBox } from "../page/devices/device-drawing";
import { Solid } from "./solid";

/** What a device is made of in 3D: its plastic and rubber, its metal, and its screen's glass. */
export interface DeviceMaterials {
  readonly plastic: Material;
  readonly metal: Material;
  readonly glass: Material;
}

/** The plane the face's own screen and buttons are laid on (#326): the top left corner of the
 * drawing's view, a millimetre of the drawing across and down it, and the view's size in
 * millimetres, all in the model's frame. */
export interface DevicePlane {
  readonly corner: Vector3;
  readonly across: Vector3;
  readonly down: Vector3;
  readonly width: number;
  readonly height: number;
}

/** How the right hand holds a device (#326), in the model's frame, in metres: the case's width
 * and depth where the fingers wrap round its left side; the height of each finger's knuckle,
 * the index's first; where the thumb's root is, beside the case's right side, and where its tip
 * rests; and the caps the thumb presses, the others being pressed by the fingers round the
 * side, or the other hand. */
export interface Grip {
  readonly width: number;
  readonly depth: number;
  readonly fingers: readonly number[];
  readonly thumbRoot: Vector3;
  readonly thumbRest: Vector3;
  readonly thumbed: readonly string[];
}

/** A cap of the model: its mesh, where it rests, and how far it goes in while it's held. */
interface Cap {
  readonly mesh: Mesh;
  readonly rest: Vector3;
  readonly push: Vector3;
}

/**
 * One of the climber's devices in 3D (#326), cut from its 2D drawing (`DeviceDrawing`), which has
 * it in millimetres of the real one, and a depth the drawing doesn't: in its own frame in metres,
 * `x` across to the right as one looks at its face, `y` up, `z` out of its face, the middle of its
 * case at the origin. Its case and what doesn't move are one mesh; each button is a mesh of its
 * own, its cap, which goes in as far as the drawing's cap does while the face says it's held; its
 * glass is dark, for the page lays the face's own screen over it (`plane`), so the 3D device shows
 * and does what the 2D one does. A subclass builds one device.
 */
export abstract class DeviceModel {
  /** A millimetre, in metres; and how far out of a cap's middle a fingertip's middle is as it
   * presses it, a gloved finger's half-thickness and the cap's. */
  protected static readonly MM = 0.001;
  private static readonly TOUCH = 0.0068;

  readonly group = new Group();
  /** How the right hand holds it; none for a device that's worn, the watch. */
  readonly grip: Grip | null = null;
  private readonly caps = new Map<string, Cap>();
  private pressed = "";

  constructor(
    readonly drawing: DeviceDrawing,
    /** The middle of the case on the drawing, millimetres across and down. */
    private readonly middle: readonly [number, number],
    /** How deep the case is, front to back, in millimetres. */
    readonly depth: number,
    protected readonly materials: DeviceMaterials,
  ) {}

  /** The plane over the glass the face's screen and buttons lie on. */
  get plane(): DevicePlane {
    const { x, y, width, height } = this.drawing.view;
    const { MM } = DeviceModel;
    return {
      corner: this.at(x, y, this.glass),
      across: new Vector3(MM, 0, 0),
      down: new Vector3(0, -MM, 0),
      width,
      height,
    };
  }

  /** How far out of the case's middle its glass is, in millimetres. */
  protected get glass(): number {
    return this.depth / 2 + 0.6;
  }

  /** The caps the face holds down go in; the rest come back. */
  held(names: readonly string[]): void {
    const key = names.join(" ");
    if (key === this.pressed) {
      return;
    }
    this.pressed = key;
    for (const [name, { mesh, rest, push }] of this.caps) {
      mesh.position.copy(rest);
      if (names.includes(name)) {
        mesh.position.add(push);
      }
    }
  }

  /** Where a cap is in the model's frame, for a thumb to go to it; none if it has none. */
  capAt(name: string, into: Vector3): Vector3 | null {
    const cap = this.caps.get(name);
    return cap === undefined ? null : into.copy(cap.rest);
  }

  /** Where a finger's tip goes to press a cap: on its face, out of the case the way it goes in
   * from; none if it has no such cap. */
  touch(name: string, into: Vector3): Vector3 | null {
    const cap = this.caps.get(name);
    if (cap === undefined) {
      return null;
    }
    return into.copy(cap.push).normalize().multiplyScalar(-DeviceModel.TOUCH).add(cap.rest);
  }

  /** The names of its caps. */
  get capNames(): readonly string[] {
    return [...this.caps.keys()];
  }

  /** Builds the device: the case and the fixed parts, the glass, and the caps. */
  protected build(fixed: Solid): void {
    const { plastic, glass } = this.materials;
    this.group.add(new Mesh(fixed.build(), plastic));
    const pane = new Solid().box(0x050607, {
      at: this.at(
        this.drawing.screen.x + this.drawing.screen.width / 2,
        this.drawing.screen.y + this.drawing.screen.height / 2,
        this.glass - 0.15,
      ).toArray(),
      size: [
        this.drawing.screen.width * DeviceModel.MM,
        this.drawing.screen.height * DeviceModel.MM,
        0.3 * DeviceModel.MM,
      ],
    });
    this.group.add(new Mesh(pane.build(), glass));
  }

  /** A cap, the button `name` of the drawing: its parts in a solid of its own, made about the
   * origin, at `at`, going in along `inward` as far as the drawing's cap does. */
  protected cap(
    name: string,
    parts: Solid,
    at: Vector3,
    inward: Vector3,
    material?: Material,
  ): void {
    const { push } = this.drawing.control(name);
    const travel = Math.hypot(push[0], push[1]) || 0.6;
    const mesh = new Mesh(parts.build(), material ?? this.materials.plastic);
    mesh.position.copy(at);
    this.group.add(mesh);
    this.caps.set(name, {
      mesh,
      rest: at.clone(),
      push: inward
        .clone()
        .normalize()
        .multiplyScalar(travel * DeviceModel.MM),
    });
  }

  /** A point of the drawing, `x` millimetres across and `y` down, `z` millimetres out of the
   * case's middle plane, in the model's metres. */
  protected at(x: number, y: number, z: number): Vector3 {
    const { MM } = DeviceModel;
    return new Vector3((x - this.middle[0]) * MM, -(y - this.middle[1]) * MM, z * MM);
  }

  /** A box with rounded edges over a box of the drawing, `thick` millimetres deep, its middle
   * `z` millimetres out, its edges rounded `radius` millimetres. */
  protected rounded(box: DrawnBox, thick: number, radius: number): BufferGeometry {
    const { MM } = DeviceModel;
    return DeviceModel.roundedBox(
      box.width * MM,
      box.height * MM,
      thick * MM,
      Math.min(radius, thick / 2 - 0.01, box.width / 2, box.height / 2) * MM,
    );
  }

  /** A box with rounded edges, in metres, its points shared between its faces' triangles, as a
   * `Solid`'s other pieces' are, so it joins them in one mesh. */
  static roundedBox(width: number, height: number, depth: number, radius: number): BufferGeometry {
    // A small radius, a key's, needs fewer steps round its edge to look round.
    const geometry = new RoundedBoxGeometry(width, height, depth, radius < 0.002 ? 2 : 4, radius);
    geometry.deleteAttribute("uv");
    const shared = mergeVertices(geometry);
    geometry.dispose();
    return shared;
  }

  /** The middle of a box of the drawing, `z` millimetres out. */
  protected middleOf(box: DrawnBox, z: number): Vector3 {
    return this.at(box.x + box.width / 2, box.y + box.height / 2, z);
  }
}
