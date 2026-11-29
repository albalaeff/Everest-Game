import {
  BufferAttribute,
  BufferGeometry,
  Euler,
  Group,
  Matrix4,
  Mesh,
  Quaternion,
  Vector3,
} from "three";
import type { Material } from "three";

import { Palette } from "../rendering/palette";
import type { FlyMaterial } from "./fly-material";
import { IceAxe } from "./ice-axe";
import { Solid } from "./solid";
import { TentCloth } from "./tent-cloth";
import type { TentForm } from "./tent-form";
import { TentKit } from "./tent-kit";
import type { PitchedTent } from "./tent-pitch";

/** A stone by a tent, in its own frame: where it lies on the ground, how big it is across, and
 * how it's turned about the vertical. */
export interface Stone {
  readonly at: Vector3;
  readonly size: number;
  readonly turn: number;
}

/** What a camp's tent is drawn with: the fly's cloth and the inner tent's, and the climbers' own
 * cloth and metal for what's beside it and in it. */
export interface TentMaterials {
  readonly fly: FlyMaterial;
  readonly inner: FlyMaterial;
  readonly cloth: Material;
  readonly metal: Material;
}

/**
 * One of a camp's own tents in 3D (#314), the 2D picture's tent: the gold fly over its five
 * poles, its sleeves, its grey vestibules, its vent, the valance along its foot weighed down with
 * stones on Base Camp's rubble and snow at Camp 1, ten guy lines out to rocks or stakes, and what
 * lies by it, the 2D picture's: an axe stuck in by the door, a barrel and a duffel at Base Camp,
 * oxygen bottles or a marker wand higher up. Its door, in the front vestibule, is a patch of the fly
 * of its own: unzipped, it swings back and folds against the vestibule's side, and the inner
 * tent's door rolls down. Inside, the inner tent over the room's floor and what's in it (`TentKit`),
 * shown only while the eye is in it or at its door. Placed where the pitch stands it: its frame is
 * the tent's own (`TentForm`).
 */
export class CampTent {
  /** How fine the fly, its door and the inner tent are cut. */
  private static readonly FLY = { along: 72, across: 44 };
  private static readonly DOOR = { along: 20, across: 30 };
  private static readonly INNER = { along: 56, across: 48 };
  private static readonly INNER_DOOR = { along: 18, across: 20 };
  /** How far over the fly's crest the sun on the tent is asked, in metres. */
  private static readonly ABOVE = 0.3;
  /** The bank of snow along each side at Camp 1: from how far in, to how far from the tail's
   * stake, in how many steps along and across. */
  private static readonly BANK = { from: 0.4, to: 0.2, steps: 30, across: 6 };
  /** How far the door swings back as it folds, in radians, and how much it gathers. */
  private static readonly SWING = 2.45;
  private static readonly GATHER = 0.5;
  /** What share of its opening the zip takes, before the door swings. */
  private static readonly UNZIP = 0.35;
  /** Where the lantern hangs, in metres from the door's end, and how far under the roof. */
  private static readonly UP = new Vector3(0, 1, 0);

  readonly group = new Group();
  /** The inner tent and what's in it. */
  readonly inside = new Group();
  /** The world into the tent's own frame, and where its lantern hangs, in its frame and in the
   * world. */
  readonly frame = new Matrix4();
  readonly lanternOwn: Vector3;
  readonly lantern = new Vector3();
  /** How many triangles it has outside, and inside: its inside is drawn only while it's the
   * player's tent and they're at its door or in it. */
  readonly triangles: { readonly outside: number; readonly inside: number };
  /** The stones its guy lines are tied to and that weigh its valance down, on Base Camp's
   * rubble: drawn in code here unless the camps draw them from photographs (`Models`). */
  readonly stones: readonly Stone[];

  private readonly door: Mesh;
  private readonly closed: Float32Array;
  private readonly hinge: { readonly from: Vector3; readonly way: Vector3; readonly sign: number };
  private readonly innerDoor: Mesh;
  private readonly puller: Mesh;
  private readonly zip: readonly Vector3[];
  private readonly flyMesh: Mesh;
  private open = -1;

  constructor(
    readonly pitched: PitchedTent,
    private readonly form: TentForm,
    private readonly cloth: TentCloth,
    materials: TentMaterials,
    /** How high the ground is at a point of the world. */
    ground: (x: number, z: number) => number,
    kit: Group,
    /** Whether its stones are drawn in code, as they are where no rocks' models loaded. */
    drawStones: boolean,
  ) {
    const { at, heading } = pitched;
    this.group.position.set(at.x, at.y, at.z);
    this.group.rotation.set(0, heading, 0);
    this.group.updateMatrixWorld(true);
    this.frame.copy(this.group.matrixWorld).invert();
    this.lanternOwn = new Vector3(
      0,
      form.innerCrest(TentKit.LANTERN.along) - TentKit.LANTERN.under,
      -TentKit.LANTERN.along,
    );
    this.lantern.copy(this.lanternOwn).applyMatrix4(this.group.matrixWorld);
    materials.fly.lantern(0, this.lanternOwn);
    // Over the fly's crest, where the sun on the tent is asked for its inside.
    const above = new Vector3(0, form.tall + CampTent.ABOVE, -form.span / 2).applyMatrix4(
      this.group.matrixWorld,
    );
    materials.fly.above(above);
    materials.inner.above(above);

    this.flyMesh = new Mesh(cloth.fly(CampTent.FLY, true), materials.fly);
    this.door = new Mesh(cloth.door(CampTent.DOOR), materials.fly);
    this.closed = Float32Array.from(this.door.geometry.getAttribute("position").array);
    const patch = cloth.doorPatch();
    const from = CampTent.vector(form.fly({ along: patch.along, share: patch.share }));
    const to = CampTent.vector(form.fly({ along: patch.alongTo, share: patch.share }));
    const way = to.clone().sub(from).normalize();
    this.hinge = { from, way, sign: this.swingSign(from, way) };
    this.zip = cloth.zip();
    this.stones = pitched.rubble ? this.placeStones(ground) : [];
    const outside = this.outside(ground, drawStones);
    this.puller = new Mesh(
      new Solid()
        .box(Palette.TENT_ZIP, { size: [0.018, 0.03, 0.008] })
        .box(Palette.TENT_VALANCE, { at: [0, -0.03, 0], size: [0.012, 0.03, 0.004] })
        .build(),
      materials.cloth,
    );
    const zipLine = new Mesh(
      new Solid().piece(TentCloth.tube(this.zip, 0.0045, 60), Palette.TENT_VALANCE).build(),
      materials.cloth,
    );
    const outsideMesh = new Mesh(outside, materials.cloth);
    const sleeves = new Mesh(cloth.sleeves(), materials.cloth);
    this.group.add(this.flyMesh, this.door, this.puller, zipLine, outsideMesh, sleeves);
    if (!pitched.rubble) {
      this.group.add(new Mesh(this.stakes(ground), materials.metal));
    }

    const innerMesh = new Mesh(cloth.inner(CampTent.INNER, true), materials.inner);
    this.innerDoor = new Mesh(cloth.innerDoor(CampTent.INNER_DOOR), materials.inner);
    const floor = new Mesh(cloth.floor(), materials.cloth);
    this.inside.add(innerMesh, this.innerDoor, floor, kit);
    this.inside.visible = false;
    this.group.add(this.inside);
    this.group.updateMatrixWorld(true);
    const count = (group: Group): number => {
      let triangles = 0;
      group.traverse((object) => {
        if (object instanceof Mesh) {
          const geometry = object.geometry as BufferGeometry;
          triangles += (geometry.index?.count ?? geometry.getAttribute("position").count) / 3;
        }
      });
      return triangles;
    };
    const inside = count(this.inside);
    this.triangles = { outside: count(this.group) - inside, inside };
    this.update(0, 0, false, 0);
  }

  /** Each frame: the door open so far, 0 shut to 1, the zip run down first and then the door
   * swung back; the lantern's light through the fly, 0 to 1; whether the inside shows; and the
   * gust on the fly, 0 to 1. */
  update(open: number, lit: number, insideShown: boolean, gust: number): void {
    this.inside.visible = insideShown;
    const fly = this.flyMesh.material as FlyMaterial;
    fly.lantern(lit, this.lanternOwn);
    fly.shiver(gust);
    const shut = Math.min(Math.max(open, 0), 1);
    if (Math.abs(shut - this.open) < 1e-4) {
      return;
    }
    this.open = shut;
    const unzipped = CampTent.smooth(0, CampTent.UNZIP, shut);
    const swung = CampTent.smooth(CampTent.UNZIP * 0.7, 1, shut);
    this.pull(unzipped);
    this.swing(swung);
    this.rollInner(CampTent.smooth(0.25, 0.9, shut));
  }

  /** Where in the world a point of the tent's own frame is. */
  world(own: Vector3, into: Vector3): Vector3 {
    return into.copy(own).applyMatrix4(this.group.matrixWorld);
  }

  /** The puller, run so far along the zip: from near the stake up the right side and over. */
  private pull(share: number): void {
    const { zip } = this;
    const at = share * (zip.length - 1);
    const index = Math.min(Math.floor(at), zip.length - 2);
    const from = zip[index];
    const to = zip[index + 1];
    if (from === undefined || to === undefined) {
      return;
    }
    this.puller.position.lerpVectors(from, to, at - index);
    this.puller.quaternion.setFromUnitVectors(CampTent.UP, to.clone().sub(from).normalize());
    this.puller.visible = share < 0.999;
  }

  /** The door swung `share` of the way back about its left side, gathering as it goes. */
  private swing(share: number): void {
    const { door, closed, hinge } = this;
    const positions = door.geometry.getAttribute("position") as BufferAttribute;
    const angle = hinge.sign * CampTent.SWING * share;
    const gather = 1 - CampTent.GATHER * share;
    const cos = Math.cos(angle);
    const sin = Math.sin(angle);
    const { way } = hinge;
    const point = new Vector3();
    const turned = new Vector3();
    const across = new Vector3();
    for (let index = 0; index < positions.count; index += 1) {
      point.fromArray(closed, 3 * index).sub(hinge.from);
      const axial = point.dot(way);
      // Rodrigues: about the hinge's line by the angle.
      across.crossVectors(way, point);
      turned
        .copy(point)
        .multiplyScalar(cos)
        .addScaledVector(across, sin)
        .addScaledVector(way, axial * (1 - cos));
      const radial = turned.addScaledVector(way, -axial).multiplyScalar(gather);
      radial.addScaledVector(way, axial).add(hinge.from);
      // Cloth folded back sags a little toward the ground.
      radial.y -= 0.04 * share * Math.min(radial.y, 0.5);
      positions.setXYZ(index, radial.x, Math.max(radial.y, 0.01), radial.z);
    }
    positions.needsUpdate = true;
    door.geometry.computeVertexNormals();
  }

  /** The inner tent's door rolled `share` of the way down to its foot. */
  private rollInner(share: number): void {
    const { geometry } = this.innerDoor;
    const positions = geometry.getAttribute("position") as BufferAttribute;
    // Where each point is on the tent, as the sheet was cut.
    const on = geometry.getAttribute("aOn") as BufferAttribute;
    const patch = this.cloth.innerDoorPatch();
    for (let index = 0; index < positions.count; index += 1) {
      const rolled = patch.along + (on.getX(index) - patch.along) * (1 - 0.94 * share);
      const point = this.form.inner({ along: rolled, share: on.getY(index) });
      positions.setXYZ(index, point.x, point.y + 0.01 * share, point.z);
    }
    positions.needsUpdate = true;
    geometry.computeVertexNormals();
    this.innerDoor.visible = share < 0.99;
  }

  /** Which way the door swings about its hinge: so its middle goes out of the tent. */
  private swingSign(from: Vector3, way: Vector3): number {
    const patch = this.cloth.doorPatch();
    const centre = { along: (patch.along + patch.alongTo) / 2, share: 0 };
    const middle = CampTent.vector(this.form.fly(centre));
    const out = CampTent.vector(this.form.flyNormal(centre));
    const turned = (sign: number): number => {
      const point = middle.clone().sub(from);
      return point
        .applyAxisAngle(way, sign * 0.3)
        .add(from)
        .sub(middle)
        .dot(out);
    };
    return turned(1) > turned(-1) ? 1 : -1;
  }

  /** The guy lines' anchors on the fly and their pegs on the ground, in the tent's frame: two
   * from the front hoop out to the vestibule's sides, four from the room's sides, two from its
   * middle hoop and two from the tail's hoop. */
  private guys(): readonly { readonly from: Vector3; readonly peg: Vector3 }[] {
    const { form, cloth } = this;
    const { from, to } = form.room;
    // A point `share` of the way along a pole from where it stands on the ground: the
    // diagonals from the room's front corners, left then right, the hoops from the left.
    const on = (pole: number, share: number): Vector3 => {
      const line = cloth.poles[pole] ?? [];
      const index = Math.round(share * (line.length - 1));
      return (line[index] ?? new Vector3()).clone();
    };
    const peg = (x: number, along: number): Vector3 => new Vector3(x, 0, -along);
    const half = form.width / 2;
    return [
      { from: on(3, 0.2), peg: peg(-1.0, -0.12) },
      { from: on(3, 0.8), peg: peg(1.0, -0.12) },
      { from: on(0, 0.14), peg: peg(-half - 0.95, from + 0.2) },
      { from: on(1, 0.86), peg: peg(-half - 0.95, to - 0.2) },
      { from: on(1, 0.14), peg: peg(half + 0.95, from + 0.2) },
      { from: on(0, 0.86), peg: peg(half + 0.95, to - 0.2) },
      { from: on(2, 0.14), peg: peg(-half - 1.15, (from + to) / 2) },
      { from: on(2, 0.86), peg: peg(half + 1.15, (from + to) / 2) },
      { from: on(4, 0.2), peg: peg(-0.85, form.span + 0.55) },
      { from: on(4, 0.8), peg: peg(0.85, form.span + 0.55) },
    ];
  }

  /** How high the ground is at a point of the tent's frame, over the tent's own ground. */
  private groundAt(ground: (x: number, z: number) => number, x: number, z: number): number {
    const world = new Vector3(x, 0, z).applyMatrix4(this.group.matrixWorld);
    return ground(world.x, world.z) - this.pitched.at.y;
  }

  /** What's outside in cloth and rock: the vent, the valance weighed down, the guy lines tied
   * to rocks or to their stakes' loops, and what lies by the tent. */
  private outside(ground: (x: number, z: number) => number, drawStones: boolean): BufferGeometry {
    const { form, pitched } = this;
    const solid = new Solid();
    const rubble = pitched.rubble;
    // The vent on the crest, a hood over a dark slot, facing the door.
    const ventAlong = form.vestibule + 0.47 * form.length;
    const top = form.crest(ventAlong);
    solid
      .ball(Palette.TENT_SHADE, { at: [0, top + 0.01, -ventAlong], size: [0.17, 0.05, 0.09] })
      .box(Palette.TENT_INSIDE, {
        at: [0, top + 0.012, -ventAlong + 0.07],
        size: [0.2, 0.03, 0.01],
      });
    // The guy lines, each from its anchor down to its peg, and what holds it there.
    for (const { from, peg } of this.guys()) {
      peg.y = this.groundAt(ground, peg.x, peg.z);
      const tied = peg.clone();
      tied.y += rubble ? 0.12 : 0.06;
      solid.piece(
        TentCloth.tube([from, from.clone().lerp(tied, 0.5), tied], 0.0028, 6),
        Palette.GUY_LINE,
      );
    }
    if (drawStones) {
      for (const { at, size, turn } of this.stones) {
        solid.ball(
          Palette.ROCK,
          {
            at: [at.x, at.y + size * 0.25, at.z],
            size: [size, size * 0.6, size * 0.8],
            turn: [0, turn, 0.15],
          },
          7,
        );
      }
    }
    // The valance along the foot weighed down with snow at Camp 1, a bank of it shovelled along
    // each side: Base Camp's has stones.
    if (!rubble) {
      for (const side of [-1, 1] as const) {
        solid.piece(this.snowBank(ground, side), Palette.SNOW);
      }
    }
    // What lies by it, the 2D picture's: the axe stuck in by the door, then at Base Camp a
    // barrel and a duffel behind it, higher up oxygen bottles or a marker wand.
    const axeAt = new Vector3(form.width / 2 + 0.45, 0, -(form.vestibule + 0.3));
    axeAt.y = this.groundAt(ground, axeAt.x, axeAt.z);
    // Its spike pushed into the ground, leant a little.
    const stuck = new Matrix4().compose(
      new Vector3(axeAt.x, axeAt.y - 0.07, axeAt.z),
      new Quaternion().setFromEuler(new Euler(0, 0.6, 0.12)),
      new Vector3(1, 1, 1),
    );
    const axe = new IceAxe(IceAxe.LONG.axe, Palette.AXE_SHAFT);
    solid.merged(axe.metal(), stuck).merged(axe.grip(), stuck);
    const behind = (x: number, beyond: number): Vector3 => {
      const at = new Vector3(x, 0, -(form.span + beyond));
      at.y = this.groundAt(ground, at.x, at.z);
      return at;
    };
    if (rubble) {
      const barrel = behind(0.55, 0.5);
      solid
        .tube(
          Palette.BARREL,
          { at: [barrel.x, barrel.y + 0.3, barrel.z], size: [0.4, 0.6, 0.4] },
          1,
          16,
        )
        .tube(
          Palette.BARREL_BAND,
          { at: [barrel.x, barrel.y + 0.2, barrel.z], size: [0.41, 0.04, 0.41] },
          1,
          16,
        )
        .tube(
          Palette.BARREL_BAND,
          { at: [barrel.x, barrel.y + 0.42, barrel.z], size: [0.41, 0.04, 0.41] },
          1,
          16,
        )
        .tube(
          0x1a2c55,
          { at: [barrel.x, barrel.y + 0.61, barrel.z], size: [0.42, 0.03, 0.42] },
          1,
          16,
        );
      if (pitched.index % 2 === 1) {
        const duffel = behind(-0.45, 1.2);
        solid
          .tube(
            Palette.DUFFEL,
            {
              at: [duffel.x, duffel.y + 0.19, duffel.z],
              size: [0.38, 0.8, 0.38],
              turn: [0, 0.4, Math.PI / 2],
            },
            1,
            14,
          )
          .box(Palette.STRAP, {
            at: [duffel.x, duffel.y + 0.2, duffel.z],
            size: [0.05, 0.4, 0.4],
            turn: [0, 0.4, 0],
          });
      }
    } else if (pitched.index % 2 === 0) {
      for (const [index, x] of [0.35, 0.5, 0.65].entries()) {
        const bottle = behind(x, 0.45 + index * 0.04);
        solid
          .tube(
            Palette.BOTTLE,
            {
              at: [bottle.x, bottle.y + 0.06, bottle.z],
              size: [0.11, 0.55, 0.11],
              turn: [Math.PI / 2, 0.15 * index, 0],
            },
            1,
            12,
          )
          .tube(Palette.VALVE, {
            at: [bottle.x, bottle.y + 0.06, bottle.z - 0.31],
            size: [0.04, 0.07, 0.04],
            turn: [Math.PI / 2, 0, 0],
          });
      }
    } else {
      const wand = behind(0.2, 0.5);
      solid
        .tube(Palette.WAND, {
          at: [wand.x, wand.y + 0.55, wand.z],
          size: [0.014, 1.15, 0.014],
          turn: [0.04, 0, 0.05],
        })
        .box(Palette.WAND_FLAG, {
          at: [wand.x + 0.12, wand.y + 1.02, wand.z],
          size: [0.24, 0.16, 0.004],
          turn: [0, 0.5, 0],
        });
    }
    return solid.build();
  }

  /** The stones on Base Camp's rubble, in the tent's frame: one each guy line is tied to, and
   * smaller ones along the valance at its foot, each its own size and turned its own way. */
  private placeStones(ground: (x: number, z: number) => number): readonly Stone[] {
    const { form } = this;
    const stones: Stone[] = [];
    const vary = (x: number, z: number): number =>
      Math.abs(Math.sin(x * 12.9898 + z * 78.233) * 43758.5453) % 1;
    for (const { peg } of this.guys()) {
      const y = this.groundAt(ground, peg.x, peg.z);
      stones.push({
        at: new Vector3(peg.x, y, peg.z),
        size: 0.34 + 0.16 * vary(peg.x, peg.z),
        turn: 6.3 * vary(peg.z, peg.x),
      });
    }
    for (let along = 0.25; along < form.span - 0.2; along += 0.3) {
      for (const side of [-1, 1]) {
        const x = side * (form.reach(along) + 0.1);
        const y = this.groundAt(ground, x, -along);
        stones.push({
          at: new Vector3(x, y, -along),
          size: 0.14 + 0.09 * vary(x, along),
          turn: 6.3 * vary(along, x),
        });
      }
    }
    return stones;
  }

  /** The metal of the stakes at Camp 1: a V-stake in the snow at each guy line's peg. */
  private stakes(ground: (x: number, z: number) => number): BufferGeometry {
    const solid = new Solid();
    for (const { peg } of this.guys()) {
      const y = this.groundAt(ground, peg.x, peg.z);
      solid.box(Palette.PICKET, {
        at: [peg.x, y + 0.04, peg.z],
        size: [0.025, 0.12, 0.012],
        turn: [0.35, Math.atan2(peg.x, peg.z), 0],
      });
    }
    return solid.build();
  }

  /** The bank of snow shovelled onto the valance along one side, `side` −1 the left or 1 the
   * right: a low mound from past the door to the tail, its inner edge under the fly's foot, a hand
   * high and a forearm wide, uneven as a shovel leaves it, coming down to the snow at its ends. */
  private snowBank(ground: (x: number, z: number) => number, side: -1 | 1): BufferGeometry {
    const { form } = this;
    const { from, to, steps, across } = CampTent.BANK;
    const end = form.span - to;
    const rows: Vector3[][] = [];
    for (let step = 0; step <= steps; step += 1) {
      const along = from + ((end - from) * step) / steps;
      // Out from the fly's foot, level, square to the foot's line here.
      const ahead = form.reach(Math.min(along + 0.02, end));
      const behind = form.reach(Math.max(along - 0.02, from));
      const outX = side;
      const outZ = (ahead - behind) / 0.04;
      const outward = Math.hypot(outX, outZ);
      const [ox, oz] = [outX / outward, outZ / outward];
      const foot = form.reach(along) + 0.03;
      const wide = 0.27 + 0.05 * Math.sin(along * 3.3 + side * 2);
      const tapered =
        CampTent.smooth(from, from + 0.3, along) * CampTent.smooth(end, end - 0.3, along);
      const high =
        (0.075 + 0.02 * Math.sin(along * 5.1 + side) + 0.012 * Math.sin(along * 13.7 + side * 3)) *
        tapered;
      const row: Vector3[] = [];
      for (let point = 0; point <= across; point += 1) {
        const share = -1 + (2 * point) / across;
        const x = side * foot + ox * share * (wide / 2);
        const z = -along + oz * share * (wide / 2);
        const y =
          this.groundAt(ground, x, z) +
          high * Math.pow(Math.max(1 - share * share, 0), 0.8) -
          0.015;
        row.push(new Vector3(x, y, z));
      }
      rows.push(row);
    }
    const positions = new Float32Array(rows.length * (across + 1) * 3);
    for (const [i, row] of rows.entries()) {
      for (const [j, point] of row.entries()) {
        positions.set([point.x, point.y, point.z], 3 * (i * (across + 1) + j));
      }
    }
    const indices: number[] = [];
    for (let i = 0; i < rows.length - 1; i += 1) {
      for (let j = 0; j < across; j += 1) {
        const a = i * (across + 1) + j;
        const b = a + across + 1;
        // Wound so its front faces up, whichever side it lies on.
        if (side > 0) {
          indices.push(a, a + 1, b, b, a + 1, b + 1);
        } else {
          indices.push(a, b, a + 1, b, b + 1, a + 1);
        }
      }
    }
    const geometry = new BufferGeometry();
    geometry.setAttribute("position", new BufferAttribute(positions, 3));
    geometry.setIndex(indices);
    geometry.computeVertexNormals();
    return geometry;
  }

  private static vector({ x, y, z }: { x: number; y: number; z: number }): Vector3 {
    return new Vector3(x, y, z);
  }

  private static smooth(from: number, to: number, value: number): number {
    const share = Math.min(Math.max((value - from) / (to - from), 0), 1);
    return share * share * (3 - 2 * share);
  }
}
