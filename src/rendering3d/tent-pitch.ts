import type { Terrain } from "../physics";
import type { CampStretch } from "../rendering/camp-signs";
import { Palette } from "../rendering/palette";
import { SeededRandom } from "../simulation";
import type { Pad } from "./glacier-shape";
import type { TentForm } from "./tent-form";
import type { Spot, Trail } from "./trail";

/** A tent standing in the world: where it stands on its pad, a tent by the stake at its
 * vestibule's point and a dome by its middle, and the way in from its door, about the vertical,
 * as a camera's yaw is: 0 looks up the valley. */
export interface Stood {
  readonly at: Spot;
  readonly heading: number;
}

/** One of a camp's own tents, as the route pitches it: which, where along the ground its door is,
 * so a climber there goes in, where on the trail they stand at it, and whether it stands on
 * Base Camp's rubble or on snow. */
export interface PitchedTent extends Stood {
  readonly camp: string;
  readonly index: number;
  readonly door: number;
  readonly trail: Spot;
  readonly rubble: boolean;
}

/** Another expedition's tent: its colour, whether it's lit from inside at night, and whether
 * it's a big dome, a team's mess tent, rather than a climbers' tent. */
export interface FarTent extends Stood {
  readonly colour: number;
  readonly lit: boolean;
  readonly big: boolean;
}

/** What the pitch asks of the ground: how high it is at a point of the world, whether a crevasse
 * runs under it, and how much of it is the moraine's rubble. */
export interface PitchGround {
  heightAt(x: number, z: number): number;
  crevassed(x: number, z: number, margin: number): boolean;
  rubble(upValley: number, x: number): number;
}

/**
 * Where the camps' tents stand in 3D (#314). The physics knows a tent by where its door is along
 * the ground, and a climber within reach of it goes in; the 2D picture draws the tent lying
 * along the ground from there. In 3D a tent stands beside the trail, on its left, off the side
 * the ropes run on, its vestibule's point a step past the trodden trail's edge and its door
 * facing it, so a climber at the door turns to it, kneels and crawls in. Base Camp has its big
 * dome beside its own tents, down the valley from them, and both camps have other expeditions'
 * tents round them, in clusters of a team's colour, some with a mess dome, clear of the trail, the
 * crevasses and each other: seeded by the level, so the same camp stands on every device. Each
 * tent's ground is levelled for it (`Pad`). Pure.
 */
export class TentPitch {
  /** Half the trodden trail's width, and how far past its edge a tent's vestibule's stake
   * stands, in metres. */
  static readonly TRAIL = 1.2;
  static readonly OFF = 0.45;
  /** How much wider and longer than the fly a tent's pad is, in metres, each side. */
  private static readonly PAD = 0.12;
  /** Base Camp's big dome: how far apart it stands from the first tent, past their guy lines. */
  private static readonly DOME_APART = 1.1;
  /** The other expeditions: at Base Camp and higher, how many teams, how far up and down the
   * valley from the camp they stand, and how far to either side; how near the trail and each other
   * a tent may stand; and the share lit at night, the 2D picture's. */
  private static readonly FAR = {
    base: { teams: 8, from: -62, to: 14, side: [7, 46] as const },
    higher: { teams: 3, from: -20, to: 26, side: [7, 26] as const },
    trail: 6.5,
    apart: 3.2,
    lit: 0.55,
    width: 140,
  };

  readonly tents: readonly PitchedTent[];
  readonly dome: Stood | null;
  readonly far: readonly FarTent[];
  readonly pads: readonly Pad[];

  constructor(
    terrain: Terrain,
    private readonly trail: Trail,
    camps: readonly CampStretch[],
    private readonly form: TentForm,
    private readonly ground: PitchGround,
    seed: number,
    /** How wide Base Camp's big dome is across. */
    private readonly domeWidth: number,
  ) {
    this.tents = camps.flatMap((camp) =>
      (camp.tents ?? []).map((pitched, index) => this.own(terrain, camp, pitched.door, index)),
    );
    const base = camps.find(({ id }) => id === "base-camp") ?? null;
    this.dome = base === null ? null : this.bigDome(terrain, base);
    const taken: Spot[] = [
      ...this.tents.map((tent) => this.middle(tent, form.span)),
      ...(this.dome === null ? [] : [this.dome.at]),
    ];
    this.far = camps.flatMap((camp) => this.others(terrain, camp, seed, taken));
    this.pads = [
      ...this.tents.map((tent) => this.pad(tent, form.span / 2, form.width / 2, tent.at.y)),
      ...(this.dome === null ? [] : [this.round(this.dome, this.domeWidth / 2)]),
      ...this.far.map((tent) =>
        tent.big ? this.round(tent, this.domeWidth / 2) : this.farPad(tent),
      ),
    ];
  }

  /** A camp's tent, by which it is of its camp's. */
  tent(camp: string, index: number): PitchedTent | null {
    return this.tents.find((tent) => tent.camp === camp && tent.index === index) ?? null;
  }

  /** The way into a tent, as a unit step on the ground: where a heading looks. */
  static inward(heading: number): { readonly x: number; readonly z: number } {
    return { x: -Math.sin(heading), z: -Math.cos(heading) };
  }

  private own(terrain: Terrain, camp: CampStretch, door: number, index: number): PitchedTent {
    const point = terrain.point(door);
    const onTrail = this.trail.place(point);
    const up = this.trail.heading(point.x);
    // To the left of the way up the route, a quarter turn from it.
    const heading = up + Math.PI / 2;
    const left = TentPitch.inward(heading);
    const out = TentPitch.TRAIL + TentPitch.OFF;
    const at = { x: onTrail.x + left.x * out, y: point.y, z: onTrail.z + left.z * out };
    return {
      camp: camp.id,
      index,
      door,
      trail: onTrail,
      at,
      heading,
      rubble: this.ground.rubble(-at.z, at.x) > 0.5,
    };
  }

  /** Base Camp's big dome: on its own tents' side, down the valley from the first of them, its
   * door to the trail as theirs are. */
  private bigDome(terrain: Terrain, camp: CampStretch): Stood | null {
    const first = this.tents.find((tent) => tent.camp === camp.id);
    if (first === undefined) {
      return null;
    }
    const radius = this.domeWidth / 2;
    const along = first.door - (this.form.width / 2 + TentPitch.DOME_APART + radius);
    const point = terrain.point(Math.max(along, 0));
    const x = along < 0 ? along : point.x;
    const onTrail = this.trail.place({ x, y: point.y });
    const heading = this.trail.heading(x) + Math.PI / 2;
    const left = TentPitch.inward(heading);
    const out = TentPitch.TRAIL + TentPitch.OFF + radius;
    return {
      at: { x: onTrail.x + left.x * out, y: point.y, z: onTrail.z + left.z * out },
      heading,
    };
  }

  /** The other expeditions' tents round a camp: teams of a colour each, a row of tents facing
   * the same way, and with some a mess dome. */
  private others(
    terrain: Terrain,
    camp: CampStretch,
    seed: number,
    taken: Spot[],
  ): readonly FarTent[] {
    const base = camp.id === "base-camp";
    const { trail: clear, apart, lit, width } = TentPitch.FAR;
    const spread = base ? TentPitch.FAR.base : TentPitch.FAR.higher;
    const chance = SeededRandom.fromSeed(seed * 31 + camp.id.length * 7919 + Math.round(camp.from));
    const random = (low: number, high: number): number => low + chance.fraction() * (high - low);
    const middle = terrain.point((camp.from + camp.to) / 2).x;
    const tents: FarTent[] = [];
    for (let team = 0; team < spread.teams; team += 1) {
      const upValley = middle + random(spread.from, spread.to);
      const side = (chance.fraction() < 0.5 ? -1 : 1) * random(spread.side[0], spread.side[1]);
      const centre = this.trail.aside(upValley) + side;
      const colour = Palette.FAR_TENTS[Math.floor(chance.fraction() * Palette.FAR_TENTS.length)];
      // A team's tents in a row along the valley, their doors to the trail's side.
      const facing = side < 0 ? -Math.PI / 2 : Math.PI / 2;
      const count = base
        ? 3 + Math.floor(chance.fraction() * 3)
        : 2 + Math.floor(chance.fraction() * 2);
      const mess = base && chance.fraction() < 0.6;
      for (let place = 0; place < count + (mess ? 1 : 0); place += 1) {
        const big = mess && place === count;
        const along = upValley + (place - count / 2) * (this.form.width + 1.4) + (big ? 2 : 0);
        const x = centre + random(-0.6, 0.6) + (big ? Math.sign(side) * 3 : 0);
        const z = -along;
        const heading = facing + this.trail.heading(along) + random(-0.35, 0.35);
        const fits =
          Math.abs(x - this.trail.aside(along)) > clear &&
          Math.abs(x) < width &&
          !this.ground.crevassed(x, z, 3) &&
          taken.every((other) => Math.hypot(other.x - x, other.z - z) > apart + (big ? 2 : 0));
        if (!fits) {
          continue;
        }
        // The stake at its vestibule's point, half its length back from its middle.
        const into = TentPitch.inward(heading);
        const half = big ? 0 : this.form.span / 2;
        const at = { x: x - into.x * half, y: this.ground.heightAt(x, z), z: z - into.z * half };
        taken.push({ x, y: at.y, z });
        tents.push({
          at,
          heading,
          colour: colour ?? Palette.TENT,
          lit: chance.fraction() < lit,
          big,
        });
      }
    }
    return tents;
  }

  /** The middle of a tent's floor in the world, `span` long from its stake. */
  private middle(tent: Stood, span: number): Spot {
    const into = TentPitch.inward(tent.heading);
    return { x: tent.at.x + (into.x * span) / 2, y: tent.at.y, z: tent.at.z + (into.z * span) / 2 };
  }

  /** The level ground a tent stands on: its fly's ground and a little more round it. */
  private pad(tent: Stood, long: number, wide: number, y: number): Pad {
    const { x, z } = this.middle(tent, 2 * long);
    return {
      x,
      z,
      heading: tent.heading,
      long: long + TentPitch.PAD,
      wide: wide + TentPitch.PAD,
      y,
    };
  }

  private farPad(tent: FarTent): Pad {
    return this.pad(tent, this.form.span / 2, this.form.width / 2, tent.at.y);
  }

  /** A round dome's ground, its middle where it stands. */
  private round(tent: Stood, radius: number): Pad {
    return {
      x: tent.at.x,
      z: tent.at.z,
      heading: tent.heading,
      long: radius + TentPitch.PAD,
      wide: radius + TentPitch.PAD,
      y: tent.at.y,
    };
  }
}
