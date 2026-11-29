import { Euler, Group, Matrix4, Mesh, Quaternion, Vector3 } from "three";
import type { BufferGeometry, Material } from "three";

import { Palette } from "../rendering/palette";
import { IceAxe } from "./ice-axe";
import type { Model } from "./models";
import type { SceneLight } from "./scene-light";
import { Solid } from "./solid";
import { Steam } from "./steam";
import { TentCloth } from "./tent-cloth";
import type { TentForm } from "./tent-form";

/** What a tent's kit is drawn with: cloth and plastic, metal, and what glows by its own light,
 * the stove's flame and the lantern's globe. */
export interface KitMaterials {
  readonly cloth: Material;
  readonly metal: Material;
  readonly glow: Material;
}

/** What the tent's inside shows of the climb: whether its stove burns, with the pot on it, and
 * the steam over it; whether the climber is in, their boots and crampons left in the vestibule;
 * how many meals and canisters of gas the camp has; and whether the lantern is lit. */
export interface KitState {
  readonly burning: boolean;
  readonly steam: number;
  readonly home: boolean;
  readonly meals: number;
  readonly canisters: number;
  readonly lit: boolean;
}

/**
 * What's in a camp's tent (#314), the 2D tent's kit in 3D, where its drawing has it along the
 * tent (`TentArt`): in the vestibule the boots and crampons, the stove on its board with the pot
 * and a mug, the gas, and the sack of snow; in the room the foam mat and the pad on it, the
 * sleeping bag behind the seat and the pillow in its hood, the pack against the wall with its axe,
 * second tool and jumar (a real pack's model where it loaded, `Models.PACK`, #334), the bottles by
 * the seat, the meals' pouches, the radio on the pad, the mesh pocket on the wall by the door with
 * the messenger and the weather meter in it, the gear loft under the roof, socks drying on a line,
 * and the lantern hung from the peak; and at Base Camp the guitar against the wall. In the tent's own frame (`TentForm`); what changes with the climb
 * shows or hides (`KitState`).
 */
export class TentKit {
  /** Where they sit, in metres from the door's end and across: in the room's middle, a metre and
   * more from its front wall, so the eyes take in the door, the floor and the walls; and where
   * they sit to cook, up at the door, their hands over the stove. */
  static readonly SEAT = { along: 2.05, across: 0.32 };
  static readonly COOK = { along: 1.42, across: 0 };
  /** Where the lantern hangs from the inner tent's peak, metres in, and how far under it. */
  static readonly LANTERN = { along: 2.25, under: 0.2 };
  /** The mats under the seat: their top, how wide, how long and where they begin. */
  static readonly MATS = { top: 0.1, wide: 0.52, long: 1.83, from: 1.24 };
  /** Where the pack stands by the wall behind the seat, metres across and in: its front turned
   * this much towards the door, its top leant this much onto the sloping wall, on the edge of its
   * foot this far out from its middle. */
  static readonly PACK = { across: -0.44, along: 2.45, turn: 0.2, lean: 0.18, foot: 0.2 };
  /** Where the boxes drawn for the pack where its model didn't load stand, across. */
  private static readonly PACK_BOXES = -0.66;
  /** How far in front of the pack's middle its axe and second tool stand: its front face, as the
   * model has it and as the boxes drawn instead of it have it. */
  private static readonly PACK_FRONT = { model: 0.26, boxes: 0.125 };
  /** How far the axe and tool lean back onto the model's front, which slopes back to its lid. */
  private static readonly ONTO_FRONT = 0.19;
  /** Where the stove stands in the vestibule (`TentArt.STOVE`), and the pot on it. */
  static readonly STOVE = { along: 0.84, across: -0.02 };
  private static readonly WOOD = 0xa8865a;
  private static readonly FOAM = 0xd6b23e;
  private static readonly PAD = 0x2f5a86;
  private static readonly BAG = 0xb1281f;
  private static readonly BAG_INSIDE = 0x2a1d1c;
  private static readonly GAS = 0x2d64b3;
  private static readonly POT = 0x99a2ac;
  private static readonly MUG = 0xd8682a;
  private static readonly POUCH = 0xd5762c;
  private static readonly FOIL = 0xc9cdd2;
  private static readonly SACK = 0x3a6fb0;
  private static readonly WOOL = 0x7d8490;
  /** A wool sock's heel and toe, and the band at its cuff. */
  private static readonly SOCK = { HEEL: 0x9a2f2a, CUFF: 0xd9d6cf };
  /** The wall pocket's back, its mesh and the binding along its mouth. */
  private static readonly POCKET = { back: 0x2b2f36, mesh: 0x1c1f24, trim: 0x111317 };
  private static readonly NALGENE = [0x3e7cc4, 0xe27a2b] as const;
  private static readonly GUITAR = { body: 0xa7743c, neck: 0x5a3a1e, top: 0xcf9b5c };
  private static readonly BOOT = { shell: 0xe0b52a, cuff: 0x1d1f24 };

  readonly group = new Group();
  /** How many triangles it has. */
  readonly triangles: number;
  private readonly flame: Mesh;
  private readonly steam: Steam;
  private readonly globe: Mesh;
  private readonly boots: Mesh;
  private readonly pouches: readonly Mesh[];
  private readonly canisters: readonly Mesh[];

  constructor(
    private readonly form: TentForm,
    materials: KitMaterials,
    light: SceneLight,
    /** Whether it's Base Camp's, with the guitar. */
    guitar: boolean,
    /** The pack's model, if it loaded: boxes stand for it if not. */
    pack: Model | null = null,
  ) {
    const cloth = new Solid();
    const metal = new Solid();
    this.floorKit(cloth, metal, pack !== null);
    this.vestibule(cloth, metal);
    this.walls(cloth, metal);
    if (guitar) {
      this.guitar(cloth, metal);
    }
    const mesh = (solid: Solid, material: Material): Mesh => {
      const made = new Mesh(solid.build(), material);
      this.group.add(made);
      return made;
    };
    mesh(cloth, materials.cloth);
    mesh(metal, materials.metal);
    this.flame = mesh(this.flameShape(), materials.glow);
    const { STOVE } = TentKit;
    this.steam = new Steam(light, STOVE.across, 0.275, -STOVE.along, 0.065);
    this.group.add(this.steam.points);
    this.globe = mesh(this.globeShape(), materials.glow);
    this.boots = mesh(this.bootsShape(), materials.cloth);
    this.pouches = [0, 1, 2, 3, 4, 5].map((index) => mesh(this.pouch(index), materials.cloth));
    this.canisters = [0, 1].map((index) => mesh(this.canister(index), materials.metal));
    if (pack !== null) {
      const model = new Mesh(pack.geometry, pack.material);
      TentKit.packStanding().decompose(model.position, model.quaternion, model.scale);
      this.group.add(model);
    }
    let triangles = 0;
    for (const child of this.group.children) {
      if (child instanceof Mesh) {
        const geometry = child.geometry as BufferGeometry;
        triangles += (geometry.index?.count ?? 0) / 3;
      }
    }
    this.triangles = triangles;
  }

  /** The kit as the climb has it now, `seconds` into the picture, a metre a metre from the eye
   * so many of the screen's `pixels`. */
  update(state: KitState, seconds: number, pixels: number): void {
    this.flame.visible = state.burning;
    this.flame.scale.set(1, 0.85 + 0.15 * Math.sin(seconds * 23) * Math.sin(seconds * 7.3), 1);
    this.steam.update(state.steam, pixels);
    this.globe.visible = state.lit;
    this.boots.visible = state.home;
    for (const [index, pouch] of this.pouches.entries()) {
      pouch.visible = index < state.meals;
    }
    for (const [index, canister] of this.canisters.entries()) {
      canister.visible = index < state.canisters;
    }
  }

  /** Where a point on the inner tent's wall is on one side, `side` −1 or 1, `along` in and
   * `up` metres over the floor; and the way the wall faces there, into the tent. */
  private onWall(side: -1 | 1, along: number, up: number): { at: Vector3; facing: number } {
    let low = 0;
    let high = 1;
    for (let step = 0; step < 30; step += 1) {
      const middle = (low + high) / 2;
      if (this.form.inner({ along, share: side * middle }).y > up) {
        low = middle;
      } else {
        high = middle;
      }
    }
    const { x, y, z } = this.form.inner({ along, share: side * low });
    return { at: new Vector3(x - side * 0.02, y, z), facing: side * (Math.PI / 2) };
  }

  /** Where a thing lies flat on the inner tent's wall on one side, `side` −1 or 1, `along` in
   * and its middle `up` metres over the floor: its own `x` out from the wall into the tent, its `y`
   * up the wall, its `z` along the tent toward the door. */
  private onWallFacing(side: -1 | 1, along: number, up: number): Matrix4 {
    const { form } = this;
    let low = 0;
    let high = 1;
    for (let step = 0; step < 30; step += 1) {
      const middle = (low + high) / 2;
      if (form.inner({ along, share: side * middle }).y > up) {
        low = middle;
      } else {
        high = middle;
      }
    }
    const at = (a: number, share: number): Vector3 => {
      const { x, y, z } = form.inner({ along: a, share: side * share });
      return new Vector3(x, y, z);
    };
    const point = at(along, low);
    // Up the wall toward its crest, and along it toward the door.
    const upWall = at(along, low - 0.01)
      .sub(at(along, low + 0.01))
      .normalize();
    const toDoor = new Vector3(0, 0, 1);
    const inward = new Vector3().crossVectors(upWall, toDoor).normalize();
    if (inward.x * side > 0) {
      inward.negate();
    }
    const alongWall = new Vector3().crossVectors(inward, upWall).normalize();
    return new Matrix4()
      .makeBasis(inward, upWall, alongWall)
      .setPosition(point.addScaledVector(inward, 0.006));
  }

  /** How the pack's model stands in the tent: turned to the door, its top leant onto the wall on
   * its left, resting on its foot's edge by the wall. */
  static packStanding(): Matrix4 {
    const { PACK } = TentKit;
    return new Matrix4().compose(
      new Vector3(PACK.across, Math.sin(PACK.lean) * PACK.foot, -PACK.along),
      new Quaternion().setFromEuler(new Euler(0, PACK.turn, PACK.lean)),
      new Vector3(1, 1, 1),
    );
  }

  /** On the floor of the room: the mats, the sleeping bag and its pillow, the pack (boxes unless
   * it is `modelled`), its axe, tool and jumar, the bottles, the radio. */
  private floorKit(cloth: Solid, metal: Solid, modelled: boolean): void {
    const { SEAT, MATS } = TentKit;
    const middle = -(MATS.from + MATS.long / 2);
    const x = SEAT.across;
    // The foam mat, folded flat, its dimples in rows, and the pad on it, in its baffles.
    cloth.box(TentKit.FOAM, { at: [x, 0.012, middle], size: [MATS.wide, 0.02, MATS.long] });
    for (let row = 0; row < 14; row += 1) {
      const z = -(MATS.from + 0.07 + row * 0.13);
      cloth.box(0xb18d2a, { at: [x, 0.021, z], size: [MATS.wide - 0.01, 0.004, 0.012] });
    }
    for (let baffle = 0; baffle < 11; baffle += 1) {
      const z = -(MATS.from + 0.09 + baffle * 0.165);
      cloth.tube(
        TentKit.PAD,
        {
          at: [x, 0.062, z],
          size: [0.085, MATS.wide - 0.04, 0.085],
          turn: [0, 0, Math.PI / 2],
        },
        1,
        10,
      );
    }
    cloth.box(0x264a70, {
      at: [x, 0.055, middle],
      size: [MATS.wide - 0.02, 0.06, MATS.long - 0.02],
    });
    // The sleeping bag pushed back behind the seat, its foot bunched up, its hood at the back, a
    // stuff sack for a pillow in it.
    const bagFrom = 2.36;
    const bagTo = 3.42;
    const bag = bagTo - bagFrom;
    cloth.limb(TentKit.BAG, bag, 0.25, 0.19, 9, {
      at: [x, 0.17, -bagTo],
      size: [1, 1, 0.5],
      turn: [-Math.PI / 2, 0, 0],
    });
    cloth
      .ball(TentKit.BAG, { at: [x, 0.17, -(bagTo - 0.04)], size: [0.25, 0.12, 0.16] })
      .ball(TentKit.BAG_INSIDE, { at: [x, 0.215, -(bagTo - 0.16)], size: [0.13, 0.05, 0.12] })
      .ball(0x4f6377, { at: [x, 0.23, -(bagTo - 0.17)], size: [0.14, 0.055, 0.1] })
      .box(TentKit.BAG_INSIDE, {
        at: [x + 0.2, 0.17, -(bagFrom + bag * 0.45)],
        size: [0.01, 0.02, bag * 0.8],
      });
    // The pack against the wall, drawn as boxes where its model didn't load; its axe and second
    // tool strapped on, the jumar on a loop.
    const { PACK } = TentKit;
    const pack = { x: modelled ? PACK.across : TentKit.PACK_BOXES, along: PACK.along };
    const lean = PACK.lean;
    const front = modelled ? TentKit.PACK_FRONT.model : TentKit.PACK_FRONT.boxes;
    if (!modelled) {
      const turn: [number, number, number] = [0, PACK.turn, -lean];
      cloth
        .box(Palette.PACK, { at: [pack.x, 0.33, -pack.along], size: [0.3, 0.62, 0.24], turn })
        .ball(Palette.PACK, {
          at: [pack.x + 0.055, 0.64, -pack.along],
          size: [0.16, 0.08, 0.13],
          turn,
        })
        .box(Palette.PACK_LID, {
          at: [pack.x + 0.06, 0.66, -pack.along],
          size: [0.27, 0.06, 0.22],
          turn,
        })
        .box(Palette.STRAP, {
          at: [pack.x + 0.02, 0.45, -pack.along + 0.125],
          size: [0.3, 0.025, 0.012],
          turn,
        })
        .box(Palette.STRAP, {
          at: [pack.x - 0.01, 0.22, -pack.along + 0.125],
          size: [0.3, 0.025, 0.012],
          turn,
        });
    }
    // The axe and the second tool strapped on its front, heads up, the tool's pick the other way,
    // and the jumar on a loop at its side. On the model they are placed in its own frame, as it
    // stands and leans, against its front face.
    const strapped = (x: number, z: number, turn: Euler): Matrix4 =>
      new Matrix4().compose(
        new Vector3(x, 0.11, z),
        new Quaternion().setFromEuler(turn),
        new Vector3(1, 1, 1),
      );
    const standing = TentKit.packStanding();
    const onPack = (x: number, y: number, z: number, turn: Euler): Matrix4 =>
      standing
        .clone()
        .multiply(
          new Matrix4().compose(
            new Vector3(x, y, z),
            new Quaternion().setFromEuler(turn),
            new Vector3(1, 1, 1),
          ),
        );
    const back = -TentKit.ONTO_FRONT;
    const axe = modelled
      ? onPack(-0.06, 0.11, front, new Euler(back, 0, 0))
      : strapped(pack.x - 0.01, -pack.along + front + 0.01, new Euler(0, 0, -lean));
    const tool = modelled
      ? onPack(0.06, 0.11, front + 0.02, new Euler(back, Math.PI, 0.06))
      : strapped(pack.x - 0.12, -pack.along + front + 0.025, new Euler(0, Math.PI, lean + 0.06));
    const walking = new IceAxe(IceAxe.LONG.axe, Palette.AXE_SHAFT);
    const technical = new IceAxe(IceAxe.LONG.tool, Palette.TOOL_SHAFT, true);
    metal.merged(walking.metal(), axe).merged(technical.metal(), tool);
    cloth.merged(walking.grip(), axe).merged(technical.grip(), tool);
    type Pose = { at: [number, number, number]; turn: [number, number, number] };
    const posed = (local: Matrix4): Pose => {
      const at = new Vector3().setFromMatrixPosition(local);
      const turn = new Euler().setFromRotationMatrix(local);
      return { at: [at.x, at.y, at.z], turn: [turn.x, turn.y, turn.z] };
    };
    const jumar: Pose = modelled
      ? posed(onPack(0.2, 0.32, 0.1, new Euler(0, 0, -0.1)))
      : { at: [pack.x + 0.17, 0.3, -pack.along + 0.06], turn: [0, 0, -0.1] };
    const grip: Pose = modelled
      ? posed(onPack(0.202, 0.27, 0.125, new Euler(0, 0, -0.1)))
      : { at: [pack.x + 0.172, 0.25, -pack.along + 0.085], turn: [0, 0, -0.1] };
    metal.box(Palette.JUMAR, { ...jumar, size: [0.035, 0.16, 0.05] });
    cloth.box(Palette.GRIP, { ...grip, size: [0.03, 0.08, 0.025] });
    // The bottles by the seat, Nalgenes with their loop caps.
    for (const [index, colour] of TentKit.NALGENE.entries()) {
      const at = { x: -0.36 - index * 0.12, z: -(1.2 + index * 0.06) };
      cloth
        .tube(colour, { at: [at.x, 0.105, at.z], size: [0.09, 0.2, 0.09] }, 1, 14)
        .tube(0x111317, { at: [at.x, 0.22, at.z], size: [0.07, 0.035, 0.07] }, 1, 12)
        .ring(
          0x111317,
          { at: [at.x + 0.035, 0.235, at.z], size: [0.03, 1, 0.02], turn: [0, 0, Math.PI / 2] },
          0.006,
        );
    }
    // The radio on the floor beside the mat, in front of the seat, its antenna to the wall.
    cloth
      .box(0x15161a, {
        at: [x + 0.36, 0.022, -1.72],
        size: [0.055, 0.036, 0.13],
        turn: [0, 0.3, 0],
      })
      .tube(0x15161a, {
        at: [x + 0.4, 0.022, -1.86],
        size: [0.012, 0.16, 0.012],
        turn: [Math.PI / 2, 0.3, 0],
      });
  }

  /** In the vestibule: the stove on its board with the pot and the mug, the sack of snow. */
  private vestibule(cloth: Solid, metal: Solid): void {
    const { STOVE } = TentKit;
    const z = -STOVE.along;
    const x = STOVE.across;
    cloth.box(TentKit.WOOD, { at: [x, 0.008, z], size: [0.3, 0.014, 0.3] });
    metal
      .tube(TentKit.GAS, { at: [x, 0.06, z], size: [0.11, 0.09, 0.11] }, 0.92, 16)
      .tube(Palette.STEEL, { at: [x, 0.112, z], size: [0.05, 0.025, 0.05] }, 0.8, 12)
      .tube(0x2a2d33, { at: [x, 0.135, z], size: [0.075, 0.016, 0.075] }, 1, 14);
    for (let arm = 0; arm < 3; arm += 1) {
      const turn = (arm * 2 * Math.PI) / 3;
      metal.box(Palette.STEEL, {
        at: [x + 0.05 * Math.cos(turn), 0.145, z + 0.05 * Math.sin(turn)],
        size: [0.055, 0.006, 0.008],
        turn: [0, -turn, 0],
      });
    }
    // The pot on the stove, its handle out to the side, and its lid.
    metal
      .tube(TentKit.POT, { at: [x, 0.205, z], size: [0.135, 0.11, 0.135] }, 1, 18)
      .tube(0x7b838d, { at: [x, 0.264, z], size: [0.138, 0.008, 0.138] }, 1, 18)
      .tube(0x5c636c, { at: [x, 0.272, z], size: [0.02, 0.012, 0.02] }, 1, 8);
    cloth.box(0x15161a, { at: [x + 0.11, 0.23, z], size: [0.1, 0.012, 0.02] });
    cloth.tube(
      TentKit.MUG,
      { at: [x + 0.24, 0.05, z + 0.12], size: [0.085, 0.1, 0.085] },
      1.05,
      14,
    );
    // The sack of snow for melting, its mouth open on the snow in it.
    const sack = { x: 0.4, z: -0.5 };
    cloth
      .tube(TentKit.SACK, { at: [sack.x, 0.1, sack.z], size: [0.25, 0.2, 0.23] }, 0.9, 16)
      .ball(TentKit.SACK, { at: [sack.x, 0.012, sack.z], size: [0.125, 0.02, 0.115] })
      .tube(0x2d5a92, { at: [sack.x, 0.205, sack.z], size: [0.215, 0.02, 0.2] }, 0.94, 16)
      .ball(Palette.SNOW, { at: [sack.x, 0.215, sack.z], size: [0.1, 0.045, 0.092] })
      .box(0x15161a, { at: [sack.x + 0.1, 0.19, sack.z + 0.05], size: [0.018, 0.03, 0.014] });
  }

  /** On the walls and under the roof: the mesh pocket by the door with the messenger and the
   * meter in it, the gear loft, the socks on their line, and the lantern hung from the peak. */
  private walls(cloth: Solid, metal: Solid): void {
    const { form } = this;
    // The mesh pocket sewn on the wall by the door, the messenger and the weather meter in it,
    // their tops over its mesh.
    const { POCKET } = TentKit;
    cloth.merged(
      new Solid()
        .box(POCKET.back, { size: [0.006, 0.2, 0.3] })
        .box(0xc8262a, { at: [0.02, 0.025, -0.07], size: [0.026, 0.1, 0.052] })
        .box(0xd7b13a, { at: [0.02, 0.035, 0.07], size: [0.028, 0.12, 0.042] })
        .box(POCKET.mesh, { at: [0.038, -0.03, 0], size: [0.005, 0.13, 0.3] })
        .box(POCKET.trim, { at: [0.038, 0.036, 0], size: [0.008, 0.012, 0.3] }),
      this.onWallFacing(-1, form.room.from + 0.7, 0.46),
    );
    // The gear loft, a net of fine cord sagging under the roof, a hat and gloves in it.
    const loft = { from: 2.4, to: 3.05, half: 0.36 };
    const loftUp = Math.min(form.innerCrest(loft.from), form.innerCrest(loft.to)) - 0.2;
    const sagAt = (across: number, along: number): number => {
      const a = (across + loft.half) / (2 * loft.half);
      const b = (along - loft.from) / (loft.to - loft.from);
      return loftUp - 0.07 * Math.sin(Math.PI * a) * Math.sin(Math.PI * b);
    };
    for (let strand = 0; strand <= 9; strand += 1) {
      const along = loft.from + ((loft.to - loft.from) * strand) / 9;
      const cord = Array.from({ length: 9 }, (_, step) => {
        const across = -loft.half + (2 * loft.half * step) / 8;
        return new Vector3(across, sagAt(across, along), -along);
      });
      cloth.piece(TentKit.cord(cord, 0.0015), 0x2c3038);
    }
    for (let strand = 0; strand <= 8; strand += 1) {
      const across = -loft.half + (2 * loft.half * strand) / 8;
      const cord = Array.from({ length: 9 }, (_, step) => {
        const along = loft.from + ((loft.to - loft.from) * step) / 8;
        return new Vector3(across, sagAt(across, along), -along);
      });
      cloth.piece(TentKit.cord(cord, 0.0015), 0x2c3038);
    }
    cloth
      .ball(0x6b2f3c, { at: [-0.1, sagAt(-0.1, 2.62) + 0.025, -2.62], size: [0.09, 0.035, 0.085] })
      .ball(0x2a2c31, {
        at: [0.12, sagAt(0.12, 2.8) + 0.018, -2.8],
        size: [0.06, 0.018, 0.1],
        turn: [0, 0.4, 0],
      })
      .ball(0x2a2c31, {
        at: [0.2, sagAt(0.2, 2.74) + 0.018, -2.74],
        size: [0.06, 0.018, 0.1],
        turn: [0, 0.7, 0],
      });
    // The socks drying on a line along the left wall, from its loops by the door to the back,
    // hung by their cuffs.
    const line = { x: -0.6, from: 1.5, to: 3.0 };
    // Tied at its ends a little under the wall, sagging between them.
    const tied = Math.min(
      form.innerOver(line.x - 0.06, -line.from),
      form.innerOver(line.x - 0.06, -line.to),
    );
    const lineUp = (along: number): number =>
      tied - 0.05 * Math.sin((Math.PI * (along - line.from)) / (line.to - line.from));
    const cordPoints = Array.from({ length: 13 }, (_, step) => {
      const along = line.from + ((line.to - line.from) * step) / 12;
      return new Vector3(line.x, lineUp(along), -along);
    });
    cloth.piece(TentKit.cord(cordPoints, 0.0018), 0xd9dde3);
    for (const [index, along] of [1.86, 2.12].entries()) {
      cloth.merged(
        TentKit.sock(TentKit.WOOL),
        new Matrix4().compose(
          new Vector3(line.x, lineUp(along) - 0.004, -along),
          new Quaternion().setFromEuler(new Euler(0, Math.PI / 2 + 0.2 - index * 0.35, 0)),
          new Vector3(1, 1, 1),
        ),
      );
    }
    // The lantern, hung from the peak on a cord.
    const { LANTERN } = TentKit;
    const peak = form.innerCrest(LANTERN.along);
    const z = -LANTERN.along;
    cloth.box(0x111317, { at: [0, peak - 0.06, z], size: [0.004, 0.12, 0.004] });
    metal
      .tube(0x2a2d33, { at: [0, peak - 0.13, z], size: [0.05, 0.02, 0.05] }, 0.8, 12)
      .tube(0x2a2d33, { at: [0, peak - 0.235, z], size: [0.055, 0.025, 0.055] }, 1.2, 12);
  }

  /** The guitar at Base Camp, stood on the floor and leant back against the wall behind the
   * pack, its face to the tent. */
  private guitar(cloth: Solid, metal: Solid): void {
    const { body, neck, top } = TentKit.GUITAR;
    const along = 3.02;
    const lean = 0.42;
    const wall = this.onWall(-1, along, 0.55);
    const place = new Matrix4().compose(
      new Vector3(wall.at.x + 0.22, 0.012, -along),
      new Quaternion().setFromEuler(new Euler(-lean, Math.PI / 2, 0, "YXZ")),
      new Vector3(1, 1, 1),
    );
    const round = Math.PI / 2;
    const shape = new Solid()
      .tube(body, { at: [0, 0.19, 0], size: [0.34, 0.095, 0.38], turn: [round, 0, 0] }, 1, 24)
      .tube(body, { at: [0, 0.44, 0], size: [0.27, 0.095, 0.28], turn: [round, 0, 0] }, 1, 24)
      .tube(top, { at: [0, 0.19, 0.048], size: [0.33, 0.004, 0.37], turn: [round, 0, 0] }, 1, 24)
      .tube(top, { at: [0, 0.44, 0.048], size: [0.26, 0.004, 0.27], turn: [round, 0, 0] }, 1, 24)
      .tube(
        0x150d07,
        { at: [0, 0.37, 0.051], size: [0.085, 0.003, 0.085], turn: [round, 0, 0] },
        1,
        16,
      )
      .box(0x2b1a0e, { at: [0, 0.12, 0.054], size: [0.11, 0.018, 0.012] })
      .box(neck, { at: [0, 0.8, 0.022], size: [0.052, 0.5, 0.026] })
      .box(neck, { at: [0, 1.1, 0.012], size: [0.078, 0.14, 0.018], turn: [-0.2, 0, 0] });
    cloth.merged(shape, place);
    metal.merged(
      new Solid().box(Palette.STEEL, { at: [0, 0.6, 0.06], size: [0.036, 0.94, 0.002] }),
      place,
    );
  }

  /** A wool sock hung from its cuff, flat as a sock hangs: a pale band at the cuff, the leg down
   * from the line, the heel and the toe in a darker yarn, the foot turned out. */
  private static sock(colour: number): Solid {
    const { HEEL, CUFF } = TentKit.SOCK;
    // The foot hangs from the heel a little off the vertical, as a wet sock's does.
    const hang = 0.55;
    const heel = -0.19;
    const foot = 0.12;
    return new Solid()
      .tube(CUFF, { at: [0, -0.012, 0], size: [0.086, 0.026, 0.024] }, 1, 12)
      .limb(colour, 0.17, 0.043, 0.04, 3, { at: [0, -0.02, 0], size: [1, 1, 0.28] })
      .ball(HEEL, { at: [-0.01, heel, 0], size: [0.044, 0.044, 0.013] })
      .limb(colour, foot, 0.04, 0.036, 2, {
        at: [0, heel, 0],
        size: [1, 1, 0.28],
        turn: [0, 0, hang],
      })
      .ball(HEEL, {
        at: [foot * Math.sin(hang), heel - foot * Math.cos(hang), 0],
        size: [0.036, 0.034, 0.012],
      });
  }

  /** A thin cord along points: a line, a net's strand. */
  private static cord(points: readonly Vector3[], radius: number): BufferGeometry {
    return TentCloth.tube(points, radius, points.length * 3);
  }

  /** The stove's flame, a ring of blue under the pot. */
  private flameShape(): Solid {
    const { STOVE } = TentKit;
    return new Solid()
      .tube(
        0x6fb8ff,
        { at: [STOVE.across, 0.152, -STOVE.along], size: [0.09, 0.02, 0.09] },
        1.3,
        14,
      )
      .tube(
        0xd6ecff,
        { at: [STOVE.across, 0.148, -STOVE.along], size: [0.05, 0.012, 0.05] },
        1.2,
        12,
      );
  }

  /** The lantern's globe, lit. */
  private globeShape(): Solid {
    const { LANTERN } = TentKit;
    const peak = this.form.innerCrest(LANTERN.along);
    return new Solid().ball(
      0xfff0c8,
      { at: [0, peak - 0.185, -LANTERN.along], size: [0.045, 0.05, 0.045] },
      12,
    );
  }

  /** The climber's boots and crampons, left in the vestibule while they're in. */
  private bootsShape(): Solid {
    const { shell, cuff } = TentKit.BOOT;
    const solid = new Solid();
    for (const [index, x] of [-0.18, -0.36].entries()) {
      const z = -(0.58 + index * 0.04);
      solid
        .box(Palette.RAND, { at: [x, 0.03, z], size: [0.12, 0.05, 0.31] })
        .ball(shell, { at: [x, 0.11, z - 0.04], size: [0.065, 0.08, 0.14] })
        .tube(shell, { at: [x, 0.22, z + 0.04], size: [0.12, 0.2, 0.13] }, 0.95, 12)
        .tube(cuff, { at: [x, 0.34, z + 0.04], size: [0.115, 0.06, 0.12] }, 0.9, 12);
    }
    // The crampons beside them, their straps loose.
    for (const x of [-0.6, -0.72]) {
      solid
        .box(Palette.STEEL, { at: [x, 0.02, -0.4], size: [0.1, 0.008, 0.3] })
        .box(0xd9a21c, { at: [x, 0.03, -0.36], size: [0.13, 0.006, 0.025] })
        .box(0xd9a21c, { at: [x, 0.03, -0.5], size: [0.13, 0.006, 0.025] });
    }
    return solid;
  }

  /** A meal's pouch on the pile left of the seat, between the pack's foot and the door. */
  private pouch(index: number): Solid {
    const across = -0.28 + (index % 2) * 0.05;
    const along = 1.72 + Math.floor(index / 2) * 0.03 + (index % 2) * 0.2;
    const up = 0.02 + Math.floor(index / 2) * 0.04;
    return new Solid()
      .box(TentKit.POUCH, {
        at: [across, up, -along],
        size: [0.17, 0.035, 0.24],
        turn: [0, 0.3 * (index % 3), 0],
      })
      .box(TentKit.FOIL, {
        at: [across, up + 0.004, -along - 0.1],
        size: [0.17, 0.036, 0.05],
        turn: [0, 0.3 * (index % 3), 0],
      });
  }

  /** A canister of gas by the stove. */
  private canister(index: number): Solid {
    const x = -0.32 - index * 0.13;
    return new Solid()
      .tube(TentKit.GAS, { at: [x, 0.045, -0.78], size: [0.11, 0.09, 0.11] }, 0.92, 14)
      .tube(Palette.STEEL, { at: [x, 0.098, -0.78], size: [0.035, 0.018, 0.035] }, 0.8, 10);
  }
}
