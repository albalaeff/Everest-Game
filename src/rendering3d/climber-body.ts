import {
  BufferAttribute,
  Color,
  Euler,
  MathUtils,
  Matrix4,
  Quaternion,
  SRGBColorSpace,
  Vector3,
} from "three";
import type { BufferGeometry } from "three";
import { mergeGeometries } from "three/examples/jsm/utils/BufferGeometryUtils.js";

import { Palette } from "../rendering/palette";
import { ClimberRig } from "./climber-rig";
import type { GearModels, GearPart } from "./gear-models";
import type { HeadFit } from "./head-model";
import { IceAxe } from "./ice-axe";
import { Sculpt } from "./sculpt";
import type { Kind, Look, Point, Quilt } from "./sculpt";
import { Solid } from "./solid";

/** What a climber wears and carries, as colours: the suit or the jacket and its dark panels,
 * the trousers, the pack and its trim, the helmet, the boots' gaiters, the gloves, the buff,
 * the skin and the hair; whether it's a one-piece down suit or a jacket over softshell
 * trousers; ski goggles or a Sherpa's glacier glasses; and whether the pack is a load
 * carrier's, tall, a rope coiled on top. */
export interface Outfit {
  readonly suit: number;
  readonly panels: number;
  readonly legs: number;
  readonly onePiece: boolean;
  readonly pack: number;
  readonly packTrim: number;
  readonly helmet: number;
  readonly boots: number;
  readonly gloves: number;
  readonly buff: number;
  readonly skin: number;
  readonly hair: number;
  readonly eyewear: "goggles" | "glasses";
  readonly load: boolean;
}

/** How a piece of real gear is worn: mirrored side to side; with a turn of a part's own before
 * it's placed, by role; its points shared with a second bone by their height in the frame; and
 * whether it's the axe on the pack, drawn apart (#344). */
interface Wearing {
  readonly mirror?: boolean;
  readonly extra?: Readonly<Record<string, Matrix4>>;
  readonly blend?: { readonly bone: number; readonly share: (y: number) => number };
  readonly axe?: boolean;
  /** The roles whose points' own colours are a brightness the look's colour is dyed by. */
  readonly dyed?: readonly string[];
}

/** A climber made into meshes: the body; for the player's own eyes the head apart, drawn only
 * into the shadow; and the axe on the pack apart, which goes when it's in the hand (#344). */
export interface Built {
  readonly body: BufferGeometry;
  readonly head: BufferGeometry | null;
  readonly axe: BufferGeometry | null;
  readonly triangles: number;
}

/**
 * A climber as people on Everest look, sculpted in code (`Sculpt`) on the rest pose of their
 * skeleton (`ClimberRig.REST`): a body 1.78 m tall in a down suit, or a down jacket over softshell
 * trousers, its baffles quilted; gloves with their fingers; double boots with gaiters and
 * crampons; a harness, its carabiners hanging; a pack on shoulder straps, a Sherpa's a tall load
 * with a rope coiled on top; a helmet with its lamp, goggles or glacier glasses, and a buff over
 * the face. The figure is sculpted once for each outfit and each distance, when the level loads.
 * Given real gear (`GearModels`), it wears that instead of the sculpt's: the helmet and the
 * goggles fitted to its head, crampons under its boots, the axe on its pack. Dressed in real
 * garments (`GarmentModels`), near it leaves out its own suit and the pack's straps, which the
 * garments draw; far off it keeps them.
 */
export class ClimberBody {
  /** The cells the near figure is made of, in metres: the body; the pack, plainer; the hands and
   * the face, finer, and the player's own hands finer still, a hand's breadth from the eyes on
   * a ladder's rungs; and the far figure's. */
  static readonly NEAR = 0.018;
  static readonly PACK = 0.022;
  static readonly HANDS = 0.013;
  static readonly OWN_HANDS = 0.008;
  static readonly FACE_CELL = 0.012;
  static readonly FAR = 0.034;
  /** The player: a red down jacket over charcoal softshell trousers, a dark pack (albalaeff's
   * fourth reference, 28 Nov 2026; jacket and trousers, 29 Nov). */
  static readonly PLAYER: Outfit = {
    suit: 0xc8321f,
    panels: 0x1b1c21,
    legs: 0x2e3036,
    onePiece: false,
    pack: 0x3b2f4a,
    packTrim: 0x1d1a24,
    helmet: 0xe6e3dc,
    boots: 0xd8a01f,
    gloves: 0x4f525a,
    buff: 0x1f2026,
    skin: 0xc4977a,
    hair: 0x2a221c,
    eyewear: "goggles",
    load: false,
  };
  /** Pemba: a blue down jacket over black trousers, a tall orange load pack, glacier glasses. */
  static readonly SHERPA: Outfit = {
    suit: 0x2c6fcf,
    panels: 0x15171d,
    legs: 0x1c1e25,
    onePiece: false,
    pack: 0xd0761c,
    packTrim: 0x2b241f,
    helmet: 0x2c2f38,
    boots: 0x34363e,
    gloves: 0x23242a,
    buff: 0x6e2232,
    skin: 0x8a583a,
    hair: 0x15110e,
    eyewear: "glasses",
    load: true,
  };
  /** Another climber: a yellow down jacket over navy trousers, a dark green pack. */
  static readonly OTHER: Outfit = {
    suit: 0xe9b917,
    panels: 0x1b1c21,
    legs: 0x232c3e,
    onePiece: false,
    pack: 0x34463a,
    packTrim: 0x1a1d1b,
    helmet: 0xd9441f,
    boots: 0xc23b24,
    gloves: 0x1c1d22,
    buff: 0x22324d,
    skin: 0xc4977a,
    hair: 0x2a221c,
    eyewear: "goggles",
    load: false,
  };
  /** The parts made apart from the body near, each at its own cell: the face, the gloves and the
   * pack with what's strapped to it. */
  private static readonly FACE: readonly string[] = ["head", "helmet", "goggles", "buff"];
  private static readonly GLOVES: readonly string[] = ["gloveL", "gloveR"];
  private static readonly PACKED: readonly string[] = ["pack", "packStraps"];
  private static readonly APART: readonly (readonly string[])[] = [
    ClimberBody.FACE,
    ClimberBody.GLOVES,
    ClimberBody.PACKED,
  ];
  /** What the player's own eyes don't see of their body: the head and the neck, drawn only
   * into the shadow. */
  private static readonly HEAD: readonly string[] = ["neck", ...ClimberBody.FACE];
  private static readonly UP: Point = [0, 1, 0];
  /** The sculpted boots, drawn far off only when real ones are worn near. */
  private static readonly BOOTS: readonly string[] = ["bootL", "bootR"];
  /** The sculpted jacket and trousers, drawn far off only when real ones are worn near
   * (`GarmentModels`), and the pack's shoulder straps, chest strap and hip belt, which the
   * garments draw pressed into the jacket (`GarmentMaterial`). The harness is still laid on the
   * suit's form, its waist belt hidden under the jacket. */
  private static readonly SUIT: readonly string[] = [
    "carry",
    "trunk",
    "hem",
    "collar",
    "hood",
    "armL",
    "armR",
    "yokeL",
    "yokeR",
    "legL",
    "legR",
    "kneeL",
    "kneeR",
  ];
  /** How the real pack is carried (#334): its size, a Sherpa's load bigger; its foot's height, and
   * where its back panel lies, in the pack bone's frame, on the jacket's back; its top drawn in
   * this much towards the shoulders, as its load lifters pull it; and how far in from its front's
   * furthest the axe lies on it. */
  private static readonly CARRY = {
    size: 0.8,
    load: 0.92,
    foot: -0.27,
    back: 0.155,
    lift: 0.07,
    axe: 0.04,
  };
  /** The real pack's own measures, in its own metres from its middle: its back panel and its front
   * at their furthest, its width at its foot and under its lid, and its height
   * (`.agent-runs/pack/climber.mjs`). */
  private static readonly PACK_MODEL = {
    back: -0.1,
    front: 0.25,
    foot: 0.34,
    lid: 0.27,
    height: 0.78,
  };
  /** How much lower than its model a real helmet is made, to sit on a head as worn, and how much
   * smaller all round, its shell a centimetre or so off the skull, as a fitted helmet's is. */
  private static readonly HELMET_LOW = 0.78;
  private static readonly HELMET_SNUG = 0.93;
  /** How much wider the goggles' band is made, to go round the helmet rather than the head. */
  private static readonly BAND_WIDER = 1.07;
  /** Steel as a crampon's and an axe's head are made: satin, grey, the sky's blue only in what
   * it mirrors. */
  private static readonly STEEL = 0x9a9ea5;
  private static readonly built = new Map<string, Built>();

  /** `fit`: the measures of the real head it wears (`HeadModel`), or none: a sculpted one.
   * `gear`: the real gear it wears, or none: the sculpt's. `dressed`: whether it wears the real
   * jacket and trousers near (`GarmentModels`), drawn apart; if not, the sculpt's suit. */
  constructor(
    private readonly outfit: Outfit,
    private readonly fit: HeadFit | null = null,
    private readonly gear: GearModels | null = null,
    private readonly dressed = false,
  ) {}

  /** The climber, near or far; for the player's own eyes, its head apart. */
  build(detail: "near" | "far", own = false): Built {
    const { outfit, fit } = this;
    const real = this.gear !== null;
    const dressed = this.dressed && detail === "near";
    const key = `${JSON.stringify(outfit)}|${JSON.stringify(fit)}|${real}|${dressed}|${detail}|${own}`;
    const known = ClimberBody.built.get(key);
    if (known !== undefined) {
      return known;
    }
    const { sculpt, gear } = ClimberBody.sculpt(outfit, fit, this.gear);
    const names = sculpt.names;
    const hidden = new Set([
      ...(own ? ClimberBody.HEAD : []),
      ...(real && detail === "near" ? [...ClimberBody.BOOTS, ...ClimberBody.PACKED] : []),
      ...(dressed ? ClimberBody.SUIT : []),
    ]);
    const shown = (parts: readonly string[]): string[] =>
      parts.filter((name) => names.includes(name) && !hidden.has(name));
    const groups =
      detail === "far"
        ? [{ cell: ClimberBody.FAR, parts: shown(names), soft: 0.016 }]
        : [
            {
              cell: ClimberBody.NEAR,
              parts: shown(
                names.filter((name) => !ClimberBody.APART.some((apart) => apart.includes(name))),
              ),
              soft: 0.012,
            },
            { cell: ClimberBody.PACK, parts: shown(ClimberBody.PACKED), soft: 0.012 },
            {
              cell: own ? ClimberBody.OWN_HANDS : ClimberBody.HANDS,
              parts: shown(ClimberBody.GLOVES),
              soft: 0.008,
            },
            { cell: ClimberBody.FACE_CELL, parts: shown(ClimberBody.FACE), soft: 0.008 },
          ];
    const pieces: BufferGeometry[] = groups
      .filter(({ parts }) => parts.length > 0)
      .map(({ cell, parts, soft }) => sculpt.mesh(cell, { parts, soft }).geometry);
    const axes: BufferGeometry[] = [];
    for (const { geometry, head, small, axe } of gear) {
      if (axe) {
        axes.push(geometry);
      } else if ((!own || !head) && (detail === "near" || !small)) {
        pieces.push(geometry);
      }
    }
    const body = ClimberBody.merged(pieces);
    let head: BufferGeometry | null = null;
    if (own) {
      head = ClimberBody.merged([
        sculpt.mesh(ClimberBody.NEAR * 1.5, {
          parts: ClimberBody.HEAD.filter((name) => names.includes(name)),
        }).geometry,
        ...gear.filter((piece) => piece.head).map(({ geometry }) => geometry),
      ]);
    }
    const index = body.getIndex();
    const axe = axes.length === 0 ? null : ClimberBody.merged(axes);
    const made: Built = {
      body,
      head,
      axe,
      triangles:
        (index?.count ?? body.getAttribute("position").count) / 3 +
        (axe === null ? 0 : (axe.getIndex()?.count ?? 0) / 3),
    };
    ClimberBody.built.set(key, made);
    return made;
  }

  /**
   * An ice tool in the hand (#344), for the figure's material to draw with no skeleton, in the
   * tool's own frame: the spike's point at the origin, the shaft up `+y` and the pick out along
   * `+x`. The ice axe is the real one off the pack, if there's real gear; without it, and for the
   * second tool, one drawn in code (`IceAxe`): a walking axe's straight shaft, or a technical
   * tool's, bent back under its head.
   */
  static tool(kind: "axe" | "tool", gear: GearModels | null): BufferGeometry {
    if (kind === "axe" && gear !== null) {
      const looks = ClimberBody.gearLooks(ClimberBody.PLAYER);
      return ClimberBody.merged(
        gear.piece("axe").map(({ role, geometry }) => {
          const look = looks[role] ?? { colour: ClimberBody.STEEL, kind: "metal" as const };
          const placed = ClimberBody.placed(geometry, ClimberBody.OFF_THE_PACK, look.colour, false);
          const steel = look.kind === "metal" ? ClimberBody.thickened(placed) : placed;
          return ClimberBody.unskinned(steel, look.kind);
        }),
      );
    }
    const drawn =
      kind === "axe"
        ? new IceAxe(IceAxe.LONG.axe, Palette.AXE_SHAFT)
        : new IceAxe(IceAxe.LONG.tool, Palette.TOOL_SHAFT, true);
    return ClimberBody.merged([
      ClimberBody.unskinned(drawn.metal().build(), "metal"),
      ClimberBody.unskinned(drawn.grip().build(), "rubber"),
    ]);
  }

  /** The real axe's pick, as its model has it, is a sheet of steel a millimetre and a half
   * thick, which seen from the hand is a cut-out: a real one's is four and a half, its edges
   * rounded. How thick it's made, how far its edges' light is turned round them, and how broad
   * a plate of steel is to be one, in metres. */
  private static readonly PICK = { thick: 0.0045, round: 0.8, broad: 0.05 };

  /** The axe as the real gear has it, on the pack head down, turned into a tool's own frame: its
   * spike's point, 30 cm up the pack and 9 cm to its right, to the origin, the head up. */
  private static readonly OFF_THE_PACK = new Matrix4()
    .makeTranslation(0.09, 0.3, 0)
    .multiply(new Matrix4().makeRotationX(Math.PI));

  /** A broad plate of the real axe's steel that its model cut thinner than a real one's, as
   * thick as a real one (`PICK`), the way its sides face turned to match, and the light on its
   * edges turned round towards the side of the plate each is on, so they read rounded; any
   * other part as it is. In the tool's own frame, the plate across `z`. */
  private static thickened(geometry: BufferGeometry): BufferGeometry {
    const { thick, round, broad } = ClimberBody.PICK;
    geometry.computeBoundingBox();
    const box = geometry.boundingBox;
    if (box === null) {
      return geometry;
    }
    const half = Math.max(Math.abs(box.min.z), Math.abs(box.max.z));
    const wide = Math.max(box.max.x - box.min.x, box.max.y - box.min.y);
    if (half <= 0 || 2 * half >= thick || wide < broad) {
      return geometry;
    }
    const scale = thick / (2 * half);
    const position = geometry.getAttribute("position");
    const normal = geometry.getAttribute("normal");
    const facing = new Vector3();
    for (let point = 0; point < position.count; point += 1) {
      const z = position.getZ(point);
      position.setZ(point, z * scale);
      facing.set(normal.getX(point), normal.getY(point), normal.getZ(point) / scale).normalize();
      if (Math.abs(facing.z) < 0.5) {
        facing.z += Math.sign(z) * round;
        facing.normalize();
      }
      normal.setXYZ(point, facing.x, facing.y, facing.z);
    }
    position.needsUpdate = true;
    normal.needsUpdate = true;
    geometry.computeBoundingBox();
    geometry.computeBoundingSphere();
    return geometry;
  }

  /** A rigid piece's points made ready for the figure's material with no skeleton: of one stuff,
   * and open to the sky all round. */
  private static unskinned(geometry: BufferGeometry, kind: Kind): BufferGeometry {
    const { count } = geometry.getAttribute("position");
    const stuff = Sculpt.KINDS.indexOf(kind);
    geometry.setAttribute("aColor2", geometry.getAttribute("aColor").clone());
    geometry.setAttribute("aKind", new BufferAttribute(new Float32Array(count).fill(stuff), 1));
    geometry.setAttribute("aKind2", new BufferAttribute(new Float32Array(count).fill(stuff), 1));
    geometry.setAttribute(
      "aSide",
      new BufferAttribute(new Float32Array(count).fill(-Sculpt.SIDE), 1),
    );
    geometry.setAttribute("aOcclusion", new BufferAttribute(new Float32Array(count).fill(1), 1));
    return geometry;
  }

  /** One geometry of several. */
  private static merged(pieces: readonly BufferGeometry[]): BufferGeometry {
    return mergeGeometries([...pieces]);
  }

  /** The outfit's sculpt, and its rigid gear: steel and hardware, each piece on one bone; real
   * gear's, if there is any. */
  private static sculpt(
    outfit: Outfit,
    fit: HeadFit | null,
    worn: GearModels | null,
  ): {
    readonly sculpt: Sculpt;
    readonly gear: readonly {
      readonly geometry: BufferGeometry;
      readonly head: boolean;
      readonly small: boolean;
      readonly axe: boolean;
    }[];
  } {
    const rig = ClimberRig.rest();
    const B = ClimberRig.BONES;
    const real = fit !== null;
    const scratch = new Vector3();
    /** A point given in a bone's own frame, in the rest pose. */
    const p = (bone: number, x: number, y: number, z: number): Point => {
      rig.from(bone, x, y, z, scratch);
      return [scratch.x, scratch.y, scratch.z];
    };
    /** A direction given in a bone's own frame, in the rest pose. */
    const dir = (bone: number, x: number, y: number, z: number): Point => {
      scratch.set(x, y, z).applyQuaternion(rig.turns[bone] ?? new Quaternion());
      return [scratch.x, scratch.y, scratch.z];
    };
    const turned = (bone: number, pitch = 0, yaw = 0, roll = 0): Quaternion =>
      (rig.turns[bone]?.clone() ?? new Quaternion()).multiply(
        new Quaternion().setFromEuler(new Euler(pitch, yaw, roll)),
      );
    const { UP } = ClimberBody;
    const sculpt = new Sculpt();

    const suit: Look = { colour: outfit.suit, kind: "nylon" };
    const panels: Look = { colour: outfit.panels, kind: "softshell" };
    const legs: Look = { colour: outfit.legs, kind: outfit.onePiece ? "nylon" : "softshell" };
    const strap: Look = { colour: 0x16171c, kind: "webbing" };
    const down: Quilt = { pitch: 0.085, depth: 0.0038 };
    const sleeve: Quilt = { pitch: 0.068, depth: 0.0034 };
    const legQuilt: Quilt | undefined = outfit.onePiece
      ? { pitch: 0.075, depth: 0.0034 }
      : undefined;
    const quilted = (quilt: Quilt | undefined): { readonly quilt?: Quilt } =>
      quilt === undefined ? {} : { quilt };

    // The trunk: hips and seat, belly, ribs, and the shoulders' tops, each moving with its bones.
    const seat = outfit.onePiece ? suit : legs;
    sculpt
      .part("trunk", 0.045)
      .ellipsoid(
        p(B.pelvis, 0, -0.035, 0.012),
        [0.178, 0.125, 0.145],
        seat,
        B.pelvis,
        quilted(legQuilt),
      )
      .ellipsoid(p(B.pelvis, -0.068, -0.075, 0.062), [0.088, 0.095, 0.085], seat, [
        [B.pelvis, 0.7],
        [B.thighL, 0.3],
      ])
      .ellipsoid(p(B.pelvis, 0.068, -0.075, 0.062), [0.088, 0.095, 0.085], seat, [
        [B.pelvis, 0.7],
        [B.thighR, 0.3],
      ])
      .ellipsoid(
        p(B.spine, 0, 0, -0.004),
        [0.172, 0.125, 0.14],
        suit,
        [
          [B.spine, 0.8],
          [B.pelvis, 0.2],
        ],
        {
          quilt: down,
        },
      )
      .ellipsoid(p(B.chest, 0, 0, 0), [0.19, 0.155, 0.143], suit, B.chest, { quilt: down })
      .ellipsoid(
        p(B.chest, -0.085, 0.112, 0.012),
        [0.125, 0.085, 0.122],
        suit,
        [
          [B.chest, 0.55],
          [B.clavicleL, 0.45],
        ],
        {
          quilt: down,
        },
      )
      .ellipsoid(
        p(B.chest, 0.085, 0.112, 0.012),
        [0.125, 0.085, 0.122],
        suit,
        [
          [B.chest, 0.55],
          [B.clavicleR, 0.45],
        ],
        {
          quilt: down,
        },
      );
    if (!outfit.onePiece) {
      // The jacket over the hips, its hem just under the harness: below it, the trousers.
      sculpt
        .part("hem")
        .band(
          "trunk",
          0.005,
          [{ at: p(B.pelvis, 0, 0.0975, 0), normal: UP, half: 0.1025 }],
          suit,
          B.pelvis,
        );
    }

    // The neck in its buff, the suit's collar standing round it and its hood rolled behind.
    const buff: Look = { colour: outfit.buff, kind: "softshell" };
    sculpt
      .part("neck", 0.02)
      .cone(
        p(B.neck, 0, -0.04, 0.004),
        p(B.neck, 0, 0.095, -0.012),
        real ? 0.066 : 0.058,
        real ? 0.06 : 0.052,
        buff,
        [
          [B.neck, 0.75],
          [B.head, 0.25],
        ],
      );
    sculpt.join("neck", "trunk", p(B.neck, 0, -0.02, 0), 0.1, 0.05);
    sculpt
      .part("collar", 0.01)
      .cylinder(p(B.neck, 0, -0.05, 0.006), p(B.neck, 0, 0.05, -0.002), 0.09, 0.082, 0.014, suit, [
        [B.chest, 0.5],
        [B.neck, 0.5],
      ])
      .cylinder(
        p(B.neck, 0, -0.03, 0.004),
        p(B.neck, 0, 0.2, -0.006),
        0.066,
        0.066,
        0.004,
        suit,
        B.neck,
        {
          carve: true,
        },
      );
    sculpt.part("hood").ellipsoid(
      p(B.neck, 0, 0.025, 0.088),
      [0.112, 0.062, 0.058],
      suit,
      [
        [B.chest, 0.6],
        [B.neck, 0.4],
      ],
      {
        turn: turned(B.neck, -0.35),
        quilt: { pitch: 0.05, depth: 0.003 },
      },
    );

    for (const left of [true, false]) {
      const out = left ? -1 : 1;
      const clavicle = left ? B.clavicleL : B.clavicleR;
      const upper = left ? B.upperArmL : B.upperArmR;
      const fore = left ? B.forearmL : B.forearmR;
      const hand = left ? B.handL : B.handR;
      const thigh = left ? B.thighL : B.thighR;
      const shin = left ? B.shinL : B.shinR;
      const foot = left ? B.footL : B.footR;
      const arm = left ? "armL" : "armR";
      const leg = left ? "legL" : "legR";

      // The sleeve, quilted, from the shoulder down to the cuff.
      sculpt
        .part(arm, 0.03)
        .ball(p(upper, 0, 0.012, 0), 0.083, suit, [
          [upper, 0.6],
          [clavicle, 0.4],
        ])
        .cone(p(upper, 0, 0, 0), p(upper, 0, -0.29, 0), 0.077, 0.066, suit, upper, {
          quilt: sleeve,
        })
        .ball(p(fore, 0, 0, 0), 0.064, suit, [
          [upper, 0.5],
          [fore, 0.5],
        ])
        .cone(p(fore, 0, 0, 0), p(fore, 0, -0.2, 0), 0.064, 0.057, suit, fore, { quilt: sleeve });
      sculpt.join(arm, "trunk", p(clavicle, out * 0.13, -0.015, 0.02), 0.13, 0.075);
      if (outfit.onePiece) {
        sculpt
          .part(left ? "yokeL" : "yokeR")
          .band(
            arm,
            0.003,
            [{ at: p(upper, 0, 0.01, 0), normal: dir(upper, 0, 1, 0), half: 0.055 }],
            panels,
            [
              [upper, 0.6],
              [clavicle, 0.4],
            ],
          );
      }

      // The glove: its gauntlet over the cuff, the hand, four fingers bent to grip and the
      // thumb, the palm's leather. The palm faces the body.
      const glove: Look = { colour: outfit.gloves, kind: "softshell" };
      const palm: Look = { colour: 0x3a2b22, kind: "leather" };
      const turn = rig.turns[hand];
      const gloved = sculpt
        .part(left ? "gloveL" : "gloveR", 0.012)
        .cylinder(p(fore, 0, -0.19, 0), p(hand, 0, -0.008, 0), 0.054, 0.047, 0.01, glove, [
          [fore, 0.6],
          [hand, 0.4],
        ])
        .box(
          p(hand, 0, -0.06, -0.004),
          [0.022, 0.044, 0.041],
          0.018,
          glove,
          hand,
          turn === undefined ? {} : { turn },
        )
        .box(
          p(hand, -out * 0.018, -0.062, -0.002),
          [0.006, 0.037, 0.035],
          0.005,
          palm,
          hand,
          turn === undefined ? {} : { turn },
        );
      for (const [finger, across] of [-0.031, -0.0105, 0.0105, 0.031].entries()) {
        const length = [0.95, 1, 0.97, 0.84][finger] ?? 1;
        const knuckle = p(hand, -out * 0.004, -0.094, across * 0.9);
        const middle = p(hand, -out * 0.017, -0.094 - 0.034 * length, across * 0.9);
        const tip = p(hand, -out * 0.033, -0.094 - 0.054 * length, across * 0.85);
        gloved
          .cone(knuckle, middle, 0.0112, 0.0105, glove, hand)
          .cone(middle, tip, 0.0105, 0.0098, glove, hand);
      }
      gloved
        .cone(
          p(hand, -out * 0.011, -0.034, -0.032),
          p(hand, -out * 0.027, -0.066, -0.05),
          0.0135,
          0.012,
          glove,
          hand,
        )
        .cone(
          p(hand, -out * 0.027, -0.066, -0.05),
          p(hand, -out * 0.038, -0.088, -0.045),
          0.012,
          0.011,
          glove,
          hand,
        );

      // The leg, quilted in a down suit, plain in softshell trousers, with its knee.
      sculpt
        .part(leg, 0.03)
        .cone(
          p(thigh, 0, 0.07, 0),
          p(thigh, 0, -ClimberRig.THIGH, 0),
          0.099,
          0.073,
          legs,
          thigh,
          quilted(legQuilt),
        )
        .ball(p(shin, 0, 0, 0), 0.072, legs, [
          [thigh, 0.5],
          [shin, 0.5],
        ])
        .cone(
          p(shin, 0, 0, 0),
          p(shin, 0, worn === null ? -0.25 : -0.36, 0),
          0.07,
          0.064,
          legs,
          shin,
          quilted(legQuilt),
        );
      sculpt.join(leg, "trunk", p(B.pelvis, out * 0.1, -0.07, 0.01), 0.16, 0.06);
      if (outfit.onePiece) {
        sculpt.part(left ? "kneeL" : "kneeR").band(
          leg,
          0.0035,
          [
            { at: p(shin, 0, 0, 0), normal: dir(shin, 0, 1, 0), half: 0.08 },
            { at: p(shin, 0, 0, 0.07), normal: dir(shin, 0, 0, 1), half: 0.07 },
          ],
          panels,
          [
            [thigh, 0.5],
            [shin, 0.5],
          ],
        );
      }

      // The double boot: its gaiter to mid-shin, the shell, the rubber rand and the sole. With
      // real boots it is the far figure's only (`BOOTS`).
      const gaiter: Look = { colour: outfit.boots, kind: "softshell" };
      const rubber: Look = { colour: 0x17171b, kind: "rubber" };
      const trim: Look = { colour: 0x1c1d22, kind: "softshell" };
      const footTurn = rig.turns[foot];
      const flat = footTurn === undefined ? {} : { turn: footTurn };
      sculpt
        .part(left ? "bootL" : "bootR", 0.016)
        .cylinder(
          p(shin, 0, -0.21, 0.003),
          p(shin, 0, -0.4, 0.002),
          0.071,
          0.068,
          0.012,
          gaiter,
          shin,
        )
        .cylinder(
          p(shin, 0, -0.2, 0.003),
          p(shin, 0, -0.224, 0.003),
          0.075,
          0.075,
          0.006,
          trim,
          shin,
        )
        .ball(p(foot, 0, 0.012, 0.006), 0.07, gaiter, [
          [foot, 0.5],
          [shin, 0.5],
        ])
        .box(p(foot, 0, -0.028, -0.043), [0.058, 0.055, 0.148], 0.05, gaiter, foot, flat)
        .box(p(foot, 0, -0.068, -0.044), [0.0605, 0.022, 0.1535], 0.02, rubber, foot, flat)
        .box(p(foot, 0, -0.088, -0.044), [0.062, 0.012, 0.158], 0.008, rubber, foot, flat);
    }

    // The harness: its waist belt and leg loops.
    const webbing: Look = { colour: 0x4b5568, kind: "webbing" };
    const harness = sculpt
      .part("harness")
      .band(
        "trunk",
        0.011,
        [{ at: p(B.pelvis, 0, 0.008, 0), normal: UP, half: 0.024 }],
        webbing,
        B.pelvis,
      );
    for (const left of [true, false]) {
      const thigh = left ? B.thighL : B.thighR;
      harness.band(
        left ? "legL" : "legR",
        0.01,
        [{ at: p(thigh, 0, -0.095, 0), normal: dir(thigh, 0, 1, 0), half: 0.017 }],
        webbing,
        thigh,
      );
    }

    // The pack, its lid and pocket, the padded back, the straps round it; a Sherpa's is a tall
    // load with a rope coiled on top. With real gear, a real pack is worn near (#334) and this is
    // its likeness far off, its size, a little inside it, so it shades the real one only from
    // within.
    const P = B.pack;
    const packLook: Look = { colour: outfit.pack, kind: "cordura" };
    const trimLook: Look = { colour: outfit.packTrim, kind: "cordura" };
    const pocket: Look = { colour: ClimberBody.darker(outfit.pack, 0.78), kind: "cordura" };
    const pack = sculpt.part("pack", 0.02);
    const { CARRY, PACK_MODEL } = ClimberBody;
    const packSize = outfit.load ? CARRY.load : CARRY.size;
    const depth = (PACK_MODEL.front - PACK_MODEL.back) * packSize;
    const tall = PACK_MODEL.height * packSize;
    // The outside of its front, where the axe is strapped.
    const back = worn === null ? (outfit.load ? 0.43 : 0.39) : CARRY.back + depth - CARRY.axe;
    if (worn !== null) {
      const inset = 0.045;
      pack
        .box(
          p(P, 0, CARRY.foot + tall * 0.42, CARRY.back + depth / 2),
          [(PACK_MODEL.foot / 2) * packSize - inset, tall * 0.42 - inset, depth / 2 - inset],
          0.06,
          packLook,
          P,
        )
        .ellipsoid(
          p(P, 0, CARRY.foot + tall * 0.86, CARRY.back + depth * 0.42),
          [(PACK_MODEL.lid / 2) * packSize - inset, tall * 0.1, depth * 0.38],
          trimLook,
          P,
        );
    } else if (outfit.load) {
      pack
        .box(p(P, 0, 0.05, 0.305), [0.17, 0.33, 0.125], 0.08, packLook, P)
        .ellipsoid(p(P, 0, 0.385, 0.31), [0.165, 0.06, 0.135], trimLook, P)
        .box(p(P, 0, -0.07, 0.43), [0.12, 0.15, 0.022], 0.02, pocket, P);
    } else {
      pack
        .box(p(P, 0, -0.01, 0.285), [0.15, 0.26, 0.105], 0.07, packLook, P)
        .ellipsoid(p(P, 0, 0.245, 0.29), [0.152, 0.058, 0.122], trimLook, P)
        .box(p(P, 0, -0.08, 0.385), [0.105, 0.13, 0.02], 0.02, pocket, P);
    }
    pack.box(p(P, 0, -0.02, 0.172), [0.12, 0.22, 0.022], 0.02, strap, P);
    sculpt
      .part("packStraps")
      .band("pack", 0.006, [{ at: p(P, 0, 0.09, 0), normal: UP, half: 0.011 }], strap, P)
      .band("pack", 0.006, [{ at: p(P, 0, -0.12, 0), normal: UP, half: 0.011 }], strap, P);
    // Its shoulder straps over the suit, the strap across the chest and the hip belt.
    const carry = sculpt.part("carry");
    for (const out of [-1, 1]) {
      carry.band(
        "trunk",
        0.016,
        [
          { at: p(B.chest, out * 0.098, 0, 0), normal: [1, 0, 0], half: 0.027 },
          { at: p(B.chest, 0, 0.06, 0), normal: UP, half: 0.18 },
        ],
        strap,
        [
          [B.chest, 0.75],
          [out < 0 ? B.clavicleL : B.clavicleR, 0.25],
        ],
      );
    }
    carry
      .band(
        "trunk",
        0.012,
        [
          { at: p(B.chest, 0, 0.085, 0), normal: UP, half: 0.009 },
          { at: p(B.chest, 0, 0, -0.2), normal: [0, 0, 1], half: 0.12 },
          { at: p(B.chest, 0, 0, 0), normal: [1, 0, 0], half: 0.1 },
        ],
        strap,
        B.chest,
      )
      .band(
        "trunk",
        0.018,
        [{ at: p(B.pelvis, 0, 0.082, 0), normal: UP, half: 0.022 }],
        trimLook,
        B.pelvis,
      );

    // The head: a real one (`HeadModel`), drawn apart, or else sculpted: the skull under its cap
    // or hair, the face, the ears. Over it the helmet with its vents, goggles or glacier glasses,
    // and the buff, over the mouth or pulled down round the neck when the face is a real one.
    const H = B.head;
    const skin: Look = { colour: outfit.skin, kind: "skin" };
    const hair: Look = { colour: outfit.hair, kind: "softshell" };
    if (!real) {
      sculpt
        .part("head", 0.02)
        .ellipsoid(p(H, 0, 0.1, 0.004), [0.077, 0.104, 0.096], hair, H)
        .ellipsoid(p(H, 0, 0.042, -0.048), [0.061, 0.058, 0.06], skin, H)
        .ellipsoid(p(H, 0, 0.122, -0.079), [0.066, 0.024, 0.026], skin, H)
        .ball(p(H, -0.042, 0.078, -0.07), 0.028, skin, H)
        .ball(p(H, 0.042, 0.078, -0.07), 0.028, skin, H)
        .cone(p(H, 0, 0.112, -0.093), p(H, 0, 0.078, -0.115), 0.0105, 0.0135, skin, H)
        .ellipsoid(p(H, -0.078, 0.092, 0.004), [0.012, 0.03, 0.02], skin, H)
        .ellipsoid(p(H, 0.078, 0.092, 0.004), [0.012, 0.03, 0.02], skin, H);
    }
    const [eyeX, eyeY, eyeZ] = fit?.eyes ?? [-0.032, 0.114, -0.088];
    const crown = eyeY + 0.03;
    const brow = eyeZ - 0.03;
    const shell: Look = { colour: outfit.helmet, kind: "plastic" };
    // The helmet: a smooth shell over the head cut off at its rim, which is rounded and runs
    // higher over the brow than at the nape.
    const dome: Point = fit === null ? [0, 0.143, -0.004] : [0, crown, (fit.max[2] + brow) / 2];
    const domeRadii: Point =
      fit === null
        ? [0.106, 0.092, 0.128]
        : [0.112, Math.max(fit.max[1] - crown + 0.022, 0.1), (fit.max[2] - brow) / 2 + 0.02];
    if (worn === null) {
      sculpt.part("helmetForm", 0, true).ellipsoid(p(H, ...dome), domeRadii, shell, H);
      const helmet = sculpt
        .part("helmet", 0.01)
        .band(
          "helmetForm",
          0,
          [{ at: p(H, 0, 0.2121, 0.0573), normal: dir(H, 0, 0.9654, 0.2607), half: 0.1183 }],
          shell,
          H,
          0.03,
        );
      for (const across of [-0.034, 0, 0.034]) {
        helmet.box(
          p(H, across, fit === null ? 0.236 : fit.max[1] + 0.028, 0),
          [0.0065, 0.015, 0.05],
          0.004,
          shell,
          H,
          { carve: true },
        );
      }
    }
    // Goggles' strap round the helmet; the goggles and the glasses themselves are rigid gear.
    const goggles = outfit.eyewear === "goggles";
    if (goggles && worn === null) {
      sculpt
        .part("goggles", 0.004)
        .band(
          "helmet",
          0.004,
          [{ at: p(H, 0, eyeY + 0.008, 0), normal: UP, half: 0.013 }],
          { colour: 0x2a2c34, kind: "webbing" },
          H,
        );
    }
    if (real) {
      sculpt
        .part("buff", 0.006)
        .band("neck", 0.011, [{ at: p(B.neck, 0, 0.03, 0), normal: UP, half: 0.065 }], buff, [
          [B.neck, 0.75],
          [B.head, 0.25],
        ]);
    } else {
      sculpt
        .part("buff", 0.006)
        .band(
          "head",
          0.007,
          [{ at: p(H, 0, goggles ? 0.045 : 0.032, 0), normal: UP, half: goggles ? 0.055 : 0.045 }],
          buff,
          H,
        );
    }

    // The rigid gear: crampons, the harness's hardware, the axe on the pack, the headlamp.
    const gear: { geometry: BufferGeometry; head: boolean; small: boolean; axe: boolean }[] = [];
    const rigid = (
      solid: Solid,
      bone: number,
      kind: Kind,
      head = false,
      small = true,
      axe = false,
    ): void => {
      gear.push({
        geometry: ClimberBody.rigid(solid.build(), bone, kind, rig, sculpt),
        head,
        small,
        axe,
      });
    };
    const looks = ClimberBody.gearLooks(outfit);
    /** A piece of real gear, put in its bone's frame by `place`, each part with its look:
     * mirrored side to side if asked, a part's own turn first if it has one (`extra`), and its
     * points shared with a second bone by their height in the frame (`blend`). */
    const wear = (
      parts: readonly GearPart[],
      place: Matrix4,
      bone: number,
      head: boolean,
      small: boolean,
      options: Wearing = {},
    ): void => {
      for (const { role, geometry } of parts) {
        const look = looks[role] ?? looks["steel"] ?? { colour: 0x808080, kind: "plastic" };
        const own = options.extra?.[role];
        const whole = own === undefined ? place : place.clone().multiply(own);
        const placed = ClimberBody.placed(
          geometry,
          whole,
          look.colour,
          options.mirror ?? false,
          options.dyed?.includes(role) ?? false,
        );
        const { blend } = options;
        let other: { readonly bone: number; readonly shares: Float32Array } | null = null;
        if (blend !== undefined) {
          const position = placed.getAttribute("position");
          const shares = new Float32Array(position.count);
          for (let point = 0; point < position.count; point += 1) {
            shares[point] = blend.share(position.getY(point));
          }
          other = { bone: blend.bone, shares };
        }
        gear.push({
          geometry: ClimberBody.rigid(placed, bone, look.kind, rig, sculpt, other),
          head,
          small,
          axe: options.axe ?? false,
        });
      }
    };
    const { STEEL } = ClimberBody;
    for (const foot of worn === null ? [] : [B.footL, B.footR]) {
      // Real boots and crampons, the right ones the left's mirror; a boot's shaft bends with the
      // shin above the ankle.
      const right = foot === B.footR;
      wear(worn?.piece("boot") ?? [], new Matrix4(), foot, false, true, {
        mirror: right,
        blend: {
          bone: right ? B.shinR : B.shinL,
          share: (y) => 0.85 * MathUtils.smoothstep(y, 0, 0.11),
        },
      });
      // The crampons sized to the boot: a little narrower and shorter than the model came.
      wear(
        worn?.piece("crampon") ?? [],
        new Matrix4().makeScale(0.86, 1, 0.96),
        foot,
        false,
        true,
        {
          mirror: right,
        },
      );
    }
    for (const foot of worn === null ? [B.footL, B.footR] : []) {
      const crampon = new Solid()
        .box(STEEL, { at: [-0.046, -0.104, -0.045], size: [0.008, 0.007, 0.27] })
        .box(STEEL, { at: [0.046, -0.104, -0.045], size: [0.008, 0.007, 0.27] })
        .box(STEEL, { at: [0, -0.104, -0.02], size: [0.1, 0.005, 0.012] })
        .box(STEEL, { at: [0, -0.072, -0.196], size: [0.11, 0.006, 0.008], turn: [0.6, 0, 0] })
        .box(STEEL, { at: [0, -0.07, 0.1], size: [0.075, 0.032, 0.006] });
      for (const along of [-0.175, -0.125, -0.05, 0.035, 0.085]) {
        for (const across of [-0.046, 0.046]) {
          crampon.tube(
            STEEL,
            { at: [across, -0.119, along], size: [0.009, 0.03, 0.006], turn: [Math.PI, 0, 0] },
            0.15,
            4,
          );
        }
      }
      for (const across of [-0.02, 0.02]) {
        crampon.tube(
          STEEL,
          {
            at: [across, -0.108, -0.214],
            size: [0.008, 0.045, 0.006],
            turn: [-Math.PI / 2 - 0.35, 0, 0],
          },
          0.15,
          4,
        );
      }
      rigid(crampon, foot, "metal");
      rigid(
        new Solid().ring(0x1d1e24, { at: [0, 0.03, -0.004], size: [0.152, 1, 0.162] }, 0.016),
        foot,
        "webbing",
      );
    }
    const hardware = new Solid().ring(
      0xb3261e,
      { at: [0, -0.058, -0.168], size: [0.064, 0.06, 0.064], turn: [0, 0, Math.PI / 2] },
      0.25,
    );
    rigid(hardware, B.pelvis, "webbing");
    const carabiners = new Solid().ring(
      0xc9a43a,
      { at: [0, -0.1, -0.172], size: [0.034, 0.034, 0.062], turn: [Math.PI / 2, 0, 0] },
      0.3,
    );
    const colours = [0xc9a43a, 0x3a6fc9, 0xb83a3a, 0x8a8f99, 0x3ab06a, 0x8a8f99];
    for (const [index, [across, along]] of (
      [
        [-0.19, -0.075],
        [-0.2, -0.015],
        [-0.192, 0.05],
        [0.19, -0.075],
        [0.2, -0.015],
        [0.192, 0.05],
      ] as const
    ).entries()) {
      carabiners.ring(
        colours[index] ?? STEEL,
        { at: [across, -0.045, along], size: [0.034, 0.034, 0.06], turn: [Math.PI / 2, 0, 0] },
        0.3,
      );
    }
    rigid(carabiners, B.pelvis, "metal");
    if (worn === null) {
      const axe = new Solid()
        .tube(0x2f4f86, { at: [-0.09, 0.03, back], size: [0.022, 0.52, 0.026] })
        .box(0x5d6470, { at: [-0.09, -0.24, back], size: [0.2, 0.024, 0.016] })
        .box(0x5d6470, {
          at: [-0.18, -0.252, back],
          size: [0.03, 0.026, 0.016],
          turn: [0, 0, 0.5],
        })
        .tube(STEEL, { at: [-0.09, 0.31, back], size: [0.018, 0.05, 0.018] }, 0.2, 6);
      rigid(axe, P, "metal", false, false, true);
    } else {
      // The real pack (#334): its back panel on the back, its foot at the small of the back; its
      // bag in the outfit's colour, as bright or dark as the model's own, its buckles and webbing
      // as they are. The real axe over its front, head down.
      wear(
        worn.piece("pack"),
        new Matrix4().compose(
          new Vector3(0, CARRY.foot, CARRY.back - PACK_MODEL.back * packSize),
          new Quaternion().setFromEuler(new Euler(-CARRY.lift, 0, 0)),
          new Vector3(packSize, packSize, packSize),
        ),
        P,
        false,
        true,
        { dyed: ["bag", "trim"] },
      );
      wear(worn.piece("axe"), new Matrix4().makeTranslation(0, 0, back), P, false, false, {
        axe: true,
      });
    }
    if (outfit.load) {
      // The rope coiled on the load: its loops stacked, two turns of it round them.
      const coil = new Solid();
      for (let layer = 0; layer < 6; layer += 1) {
        const across = 0.255 - 0.008 * layer;
        coil.ring(
          0xb8352a,
          {
            at: [0.004 * (layer % 2), 0.447 + 0.017 * layer, 0.31 - 0.003 * layer],
            size: [across, across, across * 0.96],
          },
          0.1,
          32,
        );
      }
      for (const across of [-0.08, 0.08]) {
        coil.ring(
          0x9e2c23,
          { at: [across, 0.49, 0.31], size: [0.08, 0.08, 0.12], turn: [0, 0, Math.PI / 2] },
          0.2,
          20,
        );
      }
      rigid(coil, P, "rope", false, false);
    }
    // Over the eyes: ski goggles, a curved lens in its black foam frame; or glacier glasses,
    // two dark round lenses in their frames with leather shields at the sides and arms to the
    // ears.
    const frames = new Solid();
    const lenses = new Solid();
    // A real helmet's and goggles' size, for the head they're on.
    const width = fit === null ? 0.19 : fit.max[0] - fit.min[0];
    const size = Math.min(Math.max(width / 0.2, 0.9), 1.12);
    if (goggles && worn !== null) {
      // Real goggles, their lens five centimetres in front of the eyes, clear of the brow and
      // the bridge of the nose, their top tucked under the helmet's rim; the band rises from them
      // round the helmet's back, wide enough to go round it.
      const wide = size * 1.05;
      wear(
        worn.piece("goggles"),
        new Matrix4().compose(
          new Vector3(0, eyeY + 0.004, eyeZ - 0.05),
          new Quaternion(),
          new Vector3(wide, wide, wide),
        ),
        H,
        true,
        true,
        {
          extra: {
            band: new Matrix4()
              .makeRotationX(-0.24)
              .multiply(new Matrix4().makeScale(ClimberBody.BAND_WIDER, 1, 1.08)),
          },
        },
      );
    } else if (goggles) {
      frames.ball(
        0x1b1c20,
        { at: [0, eyeY + 0.006, eyeZ - 0.004], size: [0.079, 0.026, 0.026] },
        32,
      );
      lenses.ball(
        0x5a3f22,
        { at: [0, eyeY + 0.006, eyeZ - 0.01], size: [0.073, 0.021, 0.027] },
        32,
      );
    } else {
      const across = Math.abs(eyeX);
      for (const out of [-1, 1]) {
        const at: [number, number, number] = [out * across, eyeY + 0.001, eyeZ - 0.025];
        const yaw = -out * 0.28;
        frames.ball(
          0x17181c,
          { at: [at[0], at[1], at[2] + 0.002], size: [0.0285, 0.0205, 0.006], turn: [0, yaw, 0] },
          24,
        );
        lenses.ball(0x101216, { at, size: [0.026, 0.0185, 0.0065], turn: [0, yaw, 0] }, 24);
        // The arm back to the ear, and the side shield.
        const from: [number, number, number] = [out * (across + 0.026), eyeY + 0.004, eyeZ - 0.016];
        const to: [number, number, number] = [out * (across + 0.044), eyeY - 0.002, eyeZ + 0.085];
        const length = Math.hypot(to[0] - from[0], to[1] - from[1], to[2] - from[2]);
        frames
          .box(0x17181c, {
            at: [(from[0] + to[0]) / 2, (from[1] + to[1]) / 2, (from[2] + to[2]) / 2],
            size: [0.003, 0.0045, length],
            turn: [0, Math.atan2(to[0] - from[0], to[2] - from[2]), 0],
          })
          .box(0x2a2420, {
            at: [out * (across + 0.03), eyeY + 0.001, eyeZ - 0.003],
            size: [0.003, 0.022, 0.024],
            turn: [0, out * 0.35, 0],
          });
      }
      frames.box(0x17181c, { at: [0, eyeY + 0.006, eyeZ - 0.029], size: [0.014, 0.004, 0.004] });
    }
    if (!goggles || worn === null) {
      rigid(frames, H, "plastic", true);
      rigid(lenses, H, "lens", true);
    }
    // The headlamp on the helmet's front, tipped with its slope.
    const rise = 0.045;
    let lampY = dome[1] + rise;
    let lampZ = dome[2] - domeRadii[2] * Math.sqrt(1 - (rise / domeRadii[1]) ** 2) - 0.012;
    let tip = Math.atan2(rise * domeRadii[2], domeRadii[1] * domeRadii[1]);
    if (worn !== null) {
      // The real helmet sits as climbers wear one: its rim's front on the brow, just above the
      // glasses, or on the goggles' top; its sides down to the temples, over the ears' tops; its
      // back over the back of the head. Its model is taller for its width than a head is deep
      // from crown to brow, so it is made lower (`HELMET_LOW`); its cradle then sits a few
      // centimetres over the crown, as a helmet's harness holds it.
      const parts = worn.piece("helmet");
      const shell = parts.find(({ role }) => role === "shell")?.geometry;
      const rim = shell === undefined ? null : ClimberBody.front(shell);
      const middle = fit === null ? 0.004 : (fit.min[2] + fit.max[2]) / 2;
      const top = fit === null ? 0.204 : fit.max[1];
      const snug = size * ClimberBody.HELMET_SNUG;
      const low = snug * ClimberBody.HELMET_LOW;
      const brow = eyeY + (goggles ? 0.03 : 0.022);
      const crown = Math.max(brow - (rim?.rim ?? -0.12) * low, top + 0.004);
      wear(
        parts,
        new Matrix4().compose(
          new Vector3(0, crown, middle),
          new Quaternion(),
          new Vector3(snug, low, snug),
        ),
        H,
        true,
        false,
      );
      lampY = crown + (rim?.lampY ?? -0.07) * low;
      lampZ = middle + (rim?.lampZ ?? -0.14) * snug - 0.012;
      tip = Math.atan(Math.tan(rim?.tip ?? 0.3) * ClimberBody.HELMET_LOW);
    }
    const lamp = new Solid().box(0x24262c, {
      at: [0, lampY, lampZ],
      size: [0.05, 0.032, 0.024],
      turn: [tip, 0, 0],
    });
    rigid(lamp, H, "plastic", true);
    rigid(
      new Solid().tube(
        0x2c3138,
        {
          at: [0, lampY, lampZ - 0.0125],
          size: [0.019, 0.004, 0.019],
          turn: [Math.PI / 2 + tip, 0, 0],
        },
        1,
        16,
      ),
      H,
      "lens",
      true,
    );
    return { sculpt, gear };
  }

  /** The looks of real gear's parts, by their roles, for an outfit. */
  private static gearLooks(outfit: Outfit): Readonly<Record<string, Look>> {
    return {
      shell: { colour: outfit.helmet, kind: "plastic" },
      cradle: { colour: 0x1c1d22, kind: "plastic" },
      strap: { colour: 0x1b1c21, kind: "webbing" },
      buckle: { colour: 0xd2671f, kind: "plastic" },
      lens: { colour: 0x6b3d18, kind: "lens" },
      frame: { colour: 0x17181c, kind: "rubber" },
      band: { colour: 0x2a2c34, kind: "webbing" },
      steel: { colour: ClimberBody.STEEL, kind: "metal" },
      plate: { colour: 0xcf8f1d, kind: "plastic" },
      binding: { colour: 0xd8b21f, kind: "plastic" },
      // The axe's shaft: aluminium, anodised dark.
      shaft: { colour: 0x2b3038, kind: "metal" },
      boot: { colour: 0x4a3c30, kind: "leather" },
      bag: { colour: outfit.pack, kind: "cordura" },
      // The real pack's lower and side panels, a shade of its colour as the model's navy is.
      trim: { colour: ClimberBody.darker(outfit.pack, 0.55), kind: "cordura" },
      fittings: { colour: 0x1b1c21, kind: "webbing" },
    };
  }

  /** A real helmet's front, as it comes: how far below its cradle's top its rim is at the front,
   * and where on its front, and tipped how far, a headlamp sits, five centimetres above that. */
  private static front(shell: BufferGeometry): {
    readonly rim: number;
    readonly lampY: number;
    readonly lampZ: number;
    readonly tip: number;
  } {
    const position = shell.getAttribute("position");
    let foremost = Infinity;
    for (let point = 0; point < position.count; point += 1) {
      foremost = Math.min(foremost, position.getZ(point));
    }
    let rim = Infinity;
    for (let point = 0; point < position.count; point += 1) {
      if (position.getZ(point) < foremost + 0.04) {
        rim = Math.min(rim, position.getY(point));
      }
    }
    // The shell's front down its middle at two heights: where the lamp goes, and how it slopes.
    const frontAt = (height: number): number => {
      let front = Infinity;
      for (let point = 0; point < position.count; point += 1) {
        if (
          Math.abs(position.getX(point)) < 0.02 &&
          Math.abs(position.getY(point) - height) < 0.012
        ) {
          front = Math.min(front, position.getZ(point));
        }
      }
      return Number.isFinite(front) ? front : foremost;
    };
    const lampY = rim + 0.05;
    const lampZ = frontAt(lampY);
    const tip = Math.atan2(frontAt(lampY + 0.02) - frontAt(lampY - 0.02), 0.04);
    return { rim, lampY, lampZ, tip };
  }

  /** A real part put in its bone's frame, coloured all over (a scanned part in its scan's own
   * colours; a `dyed` one in the colour as bright as its own are), and mirrored side to side if
   * asked: its triangles then turned the other way round, so their fronts stay outward. */
  private static placed(
    part: BufferGeometry,
    place: Matrix4,
    colour: number,
    mirror: boolean,
    dyed = false,
  ): BufferGeometry {
    const geometry = part.clone();
    geometry.applyMatrix4(place);
    if (mirror) {
      geometry.applyMatrix4(new Matrix4().makeScale(-1, 1, 1));
      const index = geometry.getIndex();
      if (index !== null) {
        for (let corner = 0; corner < index.count; corner += 3) {
          const second = index.getX(corner + 1);
          index.setX(corner + 1, index.getX(corner + 2));
          index.setX(corner + 2, second);
        }
      }
    }
    const { count } = geometry.getAttribute("position");
    const { r, g, b } = new Color(colour);
    const colours = new Float32Array(count * 3);
    const own = geometry.hasAttribute("color") ? geometry.getAttribute("color") : null;
    const scanned = new Color();
    for (let point = 0; point < count; point += 1) {
      if (own === null) {
        colours.set([r, g, b], 3 * point);
      } else {
        scanned.setRGB(own.getX(point), own.getY(point), own.getZ(point), SRGBColorSpace);
        if (dyed) {
          scanned.multiply(new Color(colour));
        }
        colours.set([scanned.r, scanned.g, scanned.b], 3 * point);
      }
    }
    geometry.deleteAttribute("color");
    geometry.deleteAttribute("uv");
    geometry.setAttribute("aColor", new BufferAttribute(colours, 3));
    return geometry;
  }

  /** A colour a shade darker. */
  private static darker(colour: number, by: number): number {
    const r = Math.round(((colour >> 16) & 255) * by);
    const g = Math.round(((colour >> 8) & 255) * by);
    const b = Math.round((colour & 255) * by);
    return (r << 16) | (g << 8) | b;
  }

  /** A rigid piece of gear on one bone: coloured and made in the bone's frame, put in the rest
   * pose, its points shaded by the sculpt round them; some of each point's share given to a
   * second bone, if there is one (`other`). */
  private static rigid(
    geometry: BufferGeometry,
    bone: number,
    kind: Kind,
    rig: ClimberRig,
    sculpt: Sculpt,
    other: { readonly bone: number; readonly shares: Float32Array } | null = null,
  ): BufferGeometry {
    const place = rig.places[bone] ?? new Vector3();
    const turn = rig.turns[bone] ?? new Quaternion();
    geometry.applyMatrix4(new Matrix4().compose(place, turn, new Vector3(1, 1, 1)));
    const position = geometry.getAttribute("position");
    const normal = geometry.getAttribute("normal");
    const { count } = position;
    const open = new Float32Array(count);
    for (let point = 0; point < count; point += 1) {
      open[point] = sculpt.openness(
        position.getX(point),
        position.getY(point),
        position.getZ(point),
        normal.getX(point),
        normal.getY(point),
        normal.getZ(point),
      );
    }
    const bones = new Uint16Array(count * 4);
    const shares = new Float32Array(count * 4);
    for (let point = 0; point < count; point += 1) {
      const given = other?.shares[point] ?? 0;
      bones[4 * point] = bone;
      shares[4 * point] = 1 - given;
      bones[4 * point + 1] = other?.bone ?? 0;
      shares[4 * point + 1] = given;
    }
    const stuff = Sculpt.KINDS.indexOf(kind);
    geometry.setAttribute("aColor2", geometry.getAttribute("aColor").clone());
    geometry.setAttribute("aKind", new BufferAttribute(new Float32Array(count).fill(stuff), 1));
    geometry.setAttribute("aKind2", new BufferAttribute(new Float32Array(count).fill(stuff), 1));
    geometry.setAttribute(
      "aSide",
      new BufferAttribute(new Float32Array(count).fill(-Sculpt.SIDE), 1),
    );
    geometry.setAttribute("aOcclusion", new BufferAttribute(open, 1));
    geometry.setAttribute("skinIndex", new BufferAttribute(bones, 4));
    geometry.setAttribute("skinWeight", new BufferAttribute(shares, 4));
    return geometry;
  }
}
