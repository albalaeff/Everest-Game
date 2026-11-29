import {
  BufferAttribute,
  BufferGeometry,
  CatmullRomCurve3,
  Color,
  DataTexture,
  LinearFilter,
  RGBAFormat,
  TubeGeometry,
  Vector3,
} from "three";
import type { Texture } from "three";

import { Palette } from "../rendering/palette";
import { Solid } from "./solid";
import type { OnFly, TentForm } from "./tent-form";

/** A stretch of a tent's surface by its bounds: from `along` to `alongTo` metres in, and from
 * `share` to `shareTo` across. */
export interface Patch {
  readonly along: number;
  readonly alongTo: number;
  readonly share: number;
  readonly shareTo: number;
}

/** How finely a sheet of cloth is cut: so many steps along the tent, and so many across. */
export interface Fineness {
  readonly along: number;
  readonly across: number;
}

/** The poles' shadows on the inner tent, as its inside shows them through the fly: how dark each
 * point of it is, over the room's length from `from` for `length` metres and across from its
 * left foot to its right, in a texture read point by point, so a pole's line stays sharp however
 * near the eye; and how much of the light a pole takes at its middle. */
export interface PoleShade {
  readonly texture: Texture;
  readonly from: number;
  readonly length: number;
  readonly dark: number;
}

/**
 * A tent's cloth as meshes (#314), cut from its shape (`TentForm`): the fly, gold over the room
 * and grey over the vestibules, pulled taut along its poles and sagging a little between them as a
 * dome's panels do; the poles' sleeves; the door in the front vestibule, a patch of its own that
 * opens; the zip round it; the inner tent, cream over a grey bathtub floor, with a door of its own
 * in its front wall; and the floor. Each point carries its colour, for one material a tent.
 */
export class TentCloth {
  /** The front vestibule's door, as a patch of the fly: from near its stake to most of the way
   * to the room, and out to near the ground on both sides. */
  static readonly DOOR: Patch = { along: 0.04, alongTo: 0.84, share: -0.9, shareTo: 0.9 };
  /** The inner tent's door in its front wall: its share of the room's length, and across. */
  static readonly INNER_DOOR = { along: 0.3, share: 0.56 };
  /** How far the cloth sags between its poles at most, in metres, and how far from a pole it
   * takes to; how far out of the fly a sleeve's middle is. */
  private static readonly SAG = { most: 0.075, reach: 0.55 };
  private static readonly SLEEVE = { out: 0.014, radius: 0.017 };
  /** The inner tent's bathtub floor: how high its grey comes up the walls. */
  static readonly TUB = 0.11;
  private static readonly CREAM = 0xf0d68c;
  /** How much of the light a pole's shadow on the inner tent takes, through the fly; out to how
   * far from its line it's whole, and to how far it fades, in metres; and how finely it's baked,
   * texels along the room and across it. */
  private static readonly POLE_SHADOW = { dark: 0.4, core: 0.012, wide: 0.05 };
  private static readonly POLE_TEXELS = { along: 160, across: 320 };
  static readonly TUB_GREY = 0x383c45;
  private static readonly FLOOR = 0x2c3037;

  /** The poles: each from where it stands on the ground to where it stands on the other side,
   * as points of the fly: two crossing the room corner to corner, one across its middle, and a
   * hoop over each vestibule. */
  readonly poles: readonly (readonly Vector3[])[];

  constructor(private readonly form: TentForm) {
    const { vestibule, length, tail } = form;
    const room = form.room;
    const hoop = (along: number): [OnFly, OnFly] => [
      { along, share: -1 },
      { along, share: 1 },
    ];
    const lines: [OnFly, OnFly][] = [
      [
        { along: room.from, share: -1 },
        { along: room.to, share: 1 },
      ],
      [
        { along: room.from, share: 1 },
        { along: room.to, share: -1 },
      ],
      hoop(room.from + length / 2),
      hoop(vestibule * 0.92),
      hoop(room.to + tail * 0.36),
    ];
    this.poles = lines.map(([from, to]) => this.line(from, to, 0));
  }

  /** The fly, its door's patch left out when `door` says: gold over the room, or a team's own
   * colour, grey over the vestibules, the colours easing into each other at the room's ends. */
  fly(fineness: Fineness, door: boolean, room: number = Palette.TENT): BufferGeometry {
    const skip = door ? this.doorPatch() : null;
    const whole = { along: 0, alongTo: this.form.span, share: -1, shareTo: 1 };
    return this.sheet(fineness, whole, skip, room);
  }

  /** The door's patch of the fly alone, as it hangs closed. */
  door(fineness: Fineness): BufferGeometry {
    return this.sheet(fineness, this.doorPatch(), null, Palette.TENT);
  }

  /** The door's patch in the tent's metres. */
  doorPatch(): Patch {
    const { DOOR } = TentCloth;
    const { vestibule } = this.form;
    return { ...DOOR, along: DOOR.along * vestibule, alongTo: DOOR.alongTo * vestibule };
  }

  /** The zip round the door, on the fly: up its right side from near the stake, over its top,
   * and down its left, the side it folds back on. */
  zip(): readonly Vector3[] {
    const { along, alongTo, share, shareTo } = this.doorPatch();
    return [
      ...this.line({ along, share: shareTo }, { along: alongTo, share: shareTo }, 0.004, 14),
      ...this.line({ along: alongTo, share: shareTo }, { along: alongTo, share }, 0.004, 22).slice(
        1,
      ),
      ...this.line({ along: alongTo, share }, { along, share }, 0.004, 14).slice(1),
    ];
  }

  /** The poles' sleeves, tubes along the poles, gold over the room and grey on the vestibules'
   * hoops, with the poles' tips in their grommets at the ground. */
  sleeves(): BufferGeometry {
    const solid = new Solid();
    for (const [index, pole] of this.poles.entries()) {
      const colour = index < 3 ? Palette.TENT_SHADE : Palette.TENT_PORCH_SHADE;
      solid.piece(TentCloth.tube(pole, TentCloth.SLEEVE.radius, 48), colour);
      for (const end of [pole[0], pole.at(-1)]) {
        if (end !== undefined) {
          solid.box(Palette.TENT_VALANCE, { at: [end.x, 0.03, end.z], size: [0.04, 0.06, 0.04] });
        }
      }
    }
    return solid.build();
  }

  /** The inner tent over the room, its door's patch left out when `door` says: cream walls on a
   * grey bathtub floor that comes a hand's breadth up them. */
  inner(fineness: Fineness, door: boolean): BufferGeometry {
    const { from, to } = this.form.room;
    return this.innerSheet(
      fineness,
      { along: from, alongTo: to, share: -1, shareTo: 1 },
      door ? this.innerDoorPatch() : null,
    );
  }

  /** The inner tent's door's patch alone. */
  innerDoor(fineness: Fineness): BufferGeometry {
    return this.innerSheet(fineness, this.innerDoorPatch(), null);
  }

  /** The inner door in the tent's metres. */
  innerDoorPatch(): Patch {
    const { from } = this.form.room;
    const { along, share } = TentCloth.INNER_DOOR;
    return {
      along: from,
      alongTo: from + along * this.form.length,
      share: -share,
      shareTo: share,
    };
  }

  /** The room's floor, a little over the ground, its corners cut as the inner tent's are. */
  floor(): BufferGeometry {
    const { from, to } = this.form.room;
    const grey = new Color(TentCloth.FLOOR);
    return this.grid(
      { along: 24, across: 12 },
      { along: from, alongTo: to, share: -1, shareTo: 1 },
      null,
      (at) => ({
        x: at.share * (this.form.half(at.along) - 0.005),
        y: 0.006,
        z: -at.along,
        colour: grey,
      }),
    );
  }

  /** A line across the fly from one point of it to another, `out` metres out of it, in `steps`
   * pieces: a pole's sleeve, a seam, a zip. */
  line(from: OnFly, to: OnFly, out = TentCloth.SLEEVE.out, steps = 40): Vector3[] {
    return Array.from({ length: steps + 1 }, (_, step) => {
      const share = step / steps;
      const at = {
        along: from.along + (to.along - from.along) * share,
        share: from.share + (to.share - from.share) * share,
      };
      const point = this.form.fly(at);
      const normal = this.form.flyNormal(at);
      return new Vector3(
        point.x + normal.x * out,
        point.y + normal.y * out,
        point.z + normal.z * out,
      );
    });
  }

  /** A tube along points, as a solid's piece: a sleeve, a guy line, a zip. */
  static tube(points: readonly Vector3[], radius: number, steps: number): BufferGeometry {
    const curve = new CatmullRomCurve3([...points], false, "centripetal");
    return new TubeGeometry(curve, steps, radius, 5, false);
  }

  /** The fly's sheet over a patch, less the cells of `skip`: each point on the fly, pulled in a
   * little between the poles, in its colour. */
  private sheet(fineness: Fineness, patch: Patch, skip: Patch | null, own: number): BufferGeometry {
    const { form } = this;
    const room = form.room;
    const gold = new Color(own);
    const grey = new Color(Palette.TENT_PORCH);
    const valance = new Color(Palette.TENT_VALANCE);
    const colour = new Color();
    return this.grid(fineness, patch, skip, (at) => {
      const point = form.fly(at);
      const normal = form.flyNormal(at);
      const sag = this.sag(point, at);
      const slack = this.slack(point, at);
      const inRoom = Math.min(
        TentCloth.smooth(room.from - 0.04, room.from + 0.04, at.along),
        1 - TentCloth.smooth(room.to - 0.04, room.to + 0.04, at.along),
      );
      colour.copy(grey).lerp(gold, inRoom);
      // The valance's dark band along the foot.
      colour.lerp(valance, 1 - TentCloth.smooth(0.05, 0.08, point.y));
      return {
        x: point.x - normal.x * sag,
        y: point.y - normal.y * sag,
        z: point.z - normal.z * sag,
        colour,
        slack,
      };
    });
  }

  /** The poles' shadows on the inner tent, baked once for every tent of this shape: each texel
   * as dark as its point is near a pole over it, level with it. */
  poleShade(): PoleShade {
    const { along: rows, across: columns } = TentCloth.POLE_TEXELS;
    const { dark, core, wide } = TentCloth.POLE_SHADOW;
    const { from, to } = this.form.room;
    // Each pole's pieces level with the ground, and the box round each that a point must be in
    // to be in its shadow.
    const pieces: number[][] = [];
    for (const pole of this.poles) {
      for (let index = 1; index < pole.length; index += 1) {
        const a = pole[index - 1];
        const b = pole[index];
        if (a !== undefined && b !== undefined) {
          pieces.push([
            a.x,
            a.z,
            b.x,
            b.z,
            Math.min(a.x, b.x) - wide,
            Math.max(a.x, b.x) + wide,
            Math.min(a.z, b.z) - wide,
            Math.max(a.z, b.z) + wide,
          ]);
        }
      }
    }
    const data = new Uint8Array(rows * columns * 4);
    for (let row = 0; row < rows; row += 1) {
      const along = from + ((to - from) * (row + 0.5)) / rows;
      for (let column = 0; column < columns; column += 1) {
        const point = this.form.inner({ along, share: -1 + (2 * (column + 0.5)) / columns });
        let nearest = wide;
        for (const [
          ax = 0,
          az = 0,
          bx = 0,
          bz = 0,
          left = 0,
          right = 0,
          near = 0,
          far = 0,
        ] of pieces) {
          if (point.x < left || point.x > right || point.z < near || point.z > far) {
            continue;
          }
          nearest = Math.min(nearest, TentCloth.toPiece(point.x, point.z, ax, az, bx, bz));
        }
        data[4 * (row * columns + column)] = Math.round(
          255 * (1 - TentCloth.smooth(core, wide, nearest)),
        );
      }
    }
    const texture = new DataTexture(data, columns, rows, RGBAFormat);
    texture.magFilter = LinearFilter;
    texture.minFilter = LinearFilter;
    texture.needsUpdate = true;
    return { texture, from, length: to - from, dark };
  }

  /** The inner tent's sheet over a patch, less the cells of `skip`: cream, its grey bathtub
   * floor its material's to draw (`TentCloth.TUB`). */
  private innerSheet(fineness: Fineness, patch: Patch, skip: Patch | null): BufferGeometry {
    const colour = new Color(TentCloth.CREAM);
    return this.grid(
      fineness,
      patch,
      skip,
      (at) => ({ ...this.form.inner(at), colour }),
      this.form.room,
    );
  }

  /** How far a point is from a piece of a line, (`ax`, `az`) to (`bx`, `bz`). */
  private static toPiece(
    x: number,
    z: number,
    ax: number,
    az: number,
    bx: number,
    bz: number,
  ): number {
    const dx = bx - ax;
    const dz = bz - az;
    const long = dx * dx + dz * dz;
    const share =
      long < 1e-12 ? 0 : Math.min(Math.max(((x - ax) * dx + (z - az) * dz) / long, 0), 1);
    return Math.hypot(x - (ax + dx * share), z - (az + dz * share));
  }

  /** How far the fly sags in at a point: nothing on a pole or at the ground where it's staked,
   * the most well between the poles. */
  private sag(point: { x: number; y: number; z: number }, at: OnFly): number {
    const sag = TentCloth.SAG.most * this.slack(point, at);
    // Never in through the inner tent: as far in as stays 2 cm clear of it, found by halves.
    const normal = this.form.flyNormal(at);
    const clear = (depth: number): boolean => {
      const x = point.x - normal.x * depth;
      const y = point.y - normal.y * depth;
      const z = point.z - normal.z * depth;
      return y - this.form.innerOver(x, z) >= 0.02 || this.form.innerOver(x, z) <= 0;
    };
    if (clear(sag)) {
      return sag;
    }
    let low = 0;
    let high = sag;
    for (let step = 0; step < 8; step += 1) {
      const middle = (low + high) / 2;
      if (clear(middle)) {
        low = middle;
      } else {
        high = middle;
      }
    }
    return low;
  }

  /** How free a point of the fly is, 0 to 1: held on a pole or staked at the foot, or well
   * between the poles, where it sags and shivers on the gust. */
  private slack(point: { x: number; y: number; z: number }, at: OnFly): number {
    const { reach } = TentCloth.SAG;
    let nearest = Number.POSITIVE_INFINITY;
    for (const pole of this.poles) {
      for (const on of pole) {
        nearest = Math.min(nearest, Math.hypot(on.x - point.x, on.y - point.y, on.z - point.z));
      }
    }
    const crest = this.form.crest(at.along);
    const staked = TentCloth.smooth(0, 0.35, point.y) * TentCloth.smooth(0.05, 0.3, crest);
    return TentCloth.smooth(0.03, reach, nearest) * staked;
  }

  /** A grid of points over a patch, `place` putting each where it goes with its colour, faced
   * out of the tent; the cells inside `skip` left out. */
  private grid(
    fineness: Fineness,
    patch: Patch,
    skip: Patch | null,
    place: (at: OnFly) => { x: number; y: number; z: number; colour: Color; slack?: number },
    /** A stretch toward whose ends the steps along crowd, where a sheet stands up steeply. */
    ends: { readonly from: number; readonly to: number } | null = null,
  ): BufferGeometry {
    const alongs = TentCloth.steps(
      patch.along,
      patch.alongTo,
      fineness.along,
      skip?.along,
      skip?.alongTo,
      ends,
    );
    const shares = TentCloth.steps(
      patch.share,
      patch.shareTo,
      fineness.across,
      skip?.share,
      skip?.shareTo,
    );
    const positions = new Float32Array(alongs.length * shares.length * 3);
    const colours = new Float32Array(alongs.length * shares.length * 3);
    const on = new Float32Array(alongs.length * shares.length * 2);
    const slacks = new Float32Array(alongs.length * shares.length);
    for (const [i, along] of alongs.entries()) {
      for (const [j, share] of shares.entries()) {
        const { x, y, z, colour, slack = 0 } = place({ along, share });
        const index = 3 * (i * shares.length + j);
        positions.set([x, y, z], index);
        colours.set([colour.r, colour.g, colour.b], index);
        on.set([along, share], 2 * (i * shares.length + j));
        slacks[i * shares.length + j] = slack;
      }
    }
    const inside = (low: number, high: number, from?: number, to?: number): boolean =>
      from !== undefined && to !== undefined && low >= from - 1e-9 && high <= to + 1e-9;
    const indices: number[] = [];
    for (let i = 0; i < alongs.length - 1; i += 1) {
      for (let j = 0; j < shares.length - 1; j += 1) {
        const [a0 = 0, a1 = 0] = [alongs[i], alongs[i + 1]];
        const [s0 = 0, s1 = 0] = [shares[j], shares[j + 1]];
        if (
          skip !== null &&
          inside(a0, a1, skip.along, skip.alongTo) &&
          inside(s0, s1, skip.share, skip.shareTo)
        ) {
          continue;
        }
        const a = i * shares.length + j;
        const b = a + shares.length;
        // Wound so its front faces out of the tent.
        indices.push(a, a + 1, b, b, a + 1, b + 1);
      }
    }
    const geometry = new BufferGeometry();
    geometry.setAttribute("position", new BufferAttribute(positions, 3));
    geometry.setAttribute("aColor", new BufferAttribute(colours, 3));
    geometry.setAttribute("aOn", new BufferAttribute(on, 2));
    geometry.setAttribute("aSlack", new BufferAttribute(slacks, 1));
    geometry.setIndex(indices);
    geometry.computeVertexNormals();
    return geometry;
  }

  /** Points from `from` to `to` about `count` apart, with the bounds of a patch among them, so
   * its cells' edges fall on them. */
  private static steps(
    from: number,
    to: number,
    count: number,
    keepFrom?: number,
    keepTo?: number,
    ends: { readonly from: number; readonly to: number } | null = null,
  ): number[] {
    // Even steps, or even in a measure that crowds them toward the ends of `ends`: a cosine's,
    // whose first step is a few millimetres and whose middle ones are a little over the even.
    const toMeasure = (along: number): number =>
      ends === null
        ? along
        : Math.acos(1 - (2 * (along - ends.from)) / (ends.to - ends.from)) / Math.PI;
    const fromMeasure = (measure: number): number =>
      ends === null
        ? measure
        : ends.from + ((ends.to - ends.from) * (1 - Math.cos(Math.PI * measure))) / 2;
    const [low, high] = [toMeasure(from), toMeasure(to)];
    const points = Array.from({ length: count + 1 }, (_, step) =>
      step === 0 ? from : step === count ? to : fromMeasure(low + ((high - low) * step) / count),
    );
    for (const keep of [keepFrom, keepTo]) {
      if (keep !== undefined && keep > from && keep < to) {
        let nearest = 0;
        for (const [index, point] of points.entries()) {
          if (Math.abs(point - keep) < Math.abs((points[nearest] ?? 0) - keep)) {
            nearest = index;
          }
        }
        if (nearest > 0 && nearest < points.length - 1) {
          points[nearest] = keep;
        }
      }
    }
    return points;
  }

  private static smooth(from: number, to: number, value: number): number {
    const share = Math.min(Math.max((value - from) / (to - from), 0), 1);
    return share * share * (3 - 2 * share);
  }
}
