import { SlopePhysics, Snowpack } from "../physics";
import type { Terrain } from "../physics";
import type { PartStretch } from "../rendering/glacier";
import { FieldNoise } from "./field-noise";
import type { Spot } from "./trail";
import type { Trail } from "./trail";
import { Valley } from "./valley";

/** A point of the route's line the ground is hung on: how far along the ground it is, where it
 * is in the physics' plane, and whether it's on a wall, of a block or of a crevasse. */
export interface Row {
  readonly along: number;
  readonly x: number;
  readonly y: number;
  readonly steep: boolean;
  /** How much of a wall's face the point is, 1 on it, falling to 0 a couple of metres along the
   * ground past its lip and its foot: the face's lumps carry its lip and its foot with them. */
  readonly wall: number;
  /** How far above the glacier's own surface the line is here, or below it, in metres. */
  readonly relief: number;
  /** The crevasse or the block the line crosses here, or none. */
  readonly feature: number;
}

/** A point of the ground, with how far below the glacier's surface it lies, in metres: the
 * blue of a crevasse deepens by it. */
export interface GroundPoint extends Spot {
  readonly depth: number;
}

/** Ground levelled for a tent to stand on (#314): its middle in the world, the way its length
 * runs about the vertical (a yaw), half its length and half its width, and its height. */
export interface Pad {
  readonly x: number;
  readonly z: number;
  readonly heading: number;
  readonly long: number;
  readonly wide: number;
  readonly y: number;
}

/** A crevasse the trail crosses, or a block it climbs over, as the ground beside the trail
 * knows it: where it is up the valley, and how far it reaches to each side before it closes or
 * gives way to the next block. */
interface Feature {
  readonly kind: "crevasse" | "block";
  readonly centre: number;
  readonly half: number;
  readonly left: number;
  readonly right: number;
  /** How far under the glacier's surface it goes, or over it, in metres. */
  readonly deep: number;
}

/** How broken a part of the route is: how tall its blocks stand over the glacier's surface, how
 * wide each is, and how much of the swell and the hummocks it has; and how the ice has broken
 * across the glacier there, into slabs between crevasses (#366). */
interface Roughness {
  readonly swell: number;
  readonly size: number;
  readonly height: number;
  /** How tall its tallest towers of ice stand, in metres. */
  readonly towers: number;
  /** How long a slab is down the glacier, from one crevasse to the next, in metres. */
  readonly slab: number;
  /** How far a slab's top stands over the glacier's surface or under it, in metres. */
  readonly step: number;
  /** How much of the glacier's slope a slab's top has lost: 1 lies level, a tread of a stair
   * whose riser is the wall of ice at its lower edge. */
  readonly level: number;
  /** Half a crevasse's width where it is widest, and how deep it is there, in metres. */
  readonly gap: number;
  readonly deep: number;
  /** How much of a crevasse's length is open, 0 to 1: the rest is closed, or bridged. */
  readonly open: number;
  /** How far a slab runs across the glacier before a break along it cuts it, in metres. */
  readonly cut: number;
}

/** A break across the glacier, from one side of the ice to the other: a crevasse where it is
 * open, and where it isn't, the step between the slab below it and the one above. */
interface Break {
  /** Where it is, in the flow's own measure (`GlacierShape.flow`). */
  readonly at: number;
  readonly gap: number;
  readonly deep: number;
  readonly open: number;
  /** How far along it the crevasse opens and closes, in metres. */
  readonly long: number;
  /** The crevasse of the route's line it carries on from, to each side: within the line's own
   * reach the line's crevasse is the ground, and this one opens past it. */
  readonly held: { readonly left: number; readonly right: number } | null;
  readonly number: number;
}

/** A slab of ice between two breaks: how broken it is, and how high the glacier's own surface is
 * at its middle. */
interface Slab {
  readonly from: number;
  readonly to: number;
  readonly rough: Roughness;
  readonly base: number;
}

/** The broken ice at a point: how far its top stands over the glacier's surface, how deep a
 * crevasse cuts it there, and how far down and up the flow the slab's edges are, in metres. */
interface Broken {
  readonly top: number;
  readonly cut: number;
  readonly below: number;
  readonly above: number;
}

/**
 * The shape of the glacier in 3D. On the trail the ground is the slope physics' own line, to the
 * centimetre: every wall, every crevasse and every hummock a climber's feet meet. To each side
 * that line is carried out across the glacier, along the bow the ice breaks in, and let go of;
 * and past it the ground is the glacier's own, as the photographs of the Khumbu's show it (#366):
 * ice broken from one wall of the valley to the other (`Valley`), along crevasses that cross it
 * bowed down the valley in the middle, where the ice flows fastest, into slabs that stand as the
 * treads and risers of a stair, cut again along the flow into blocks; a crevasse of the route's
 * line runs on as one of them, opening and closing along its length. Small jumbled blocks in the
 * Popcorn, the tallest steps in the maze and the Upper Icefall, a flat scored by narrow cracks on
 * the Football Field, level snow cut by long crevasses in the Cwm; below Crampon Point, the
 * rubble's hummocks and the fins of bare ice that stand out of it. Past the ice's edges, a moat
 * and the valley's walls. Pure, and a function of the route and the level's seed alone: the
 * meshes are cut from it, and the towers stood on it.
 */
export class GlacierShape {
  /** How far apart the line's points are taken, at the most, in metres along the ground. */
  static readonly STEP = 0.5;
  /** How far to each side the route's line shapes the ground: past it, the glacier's own. */
  static readonly REACH = 40;
  /** How far the ground goes on past each end of the route, and how wide the glacier is. */
  static readonly BEFORE = 150;
  static readonly AFTER = 150;
  static readonly HALF_WIDTH = 230;
  /** Half the trodden trail's width: inside it the ground is the physics' line and nothing else,
   * and off it a climber is off the trail (#338). */
  private static readonly TRAIL = SlopePhysics.TRAIL;
  /** How far above or below the glacier's surface the line must go to be a block or a crevasse. */
  private static readonly FEATURE = 1;
  private static readonly ROUGHNESS: Readonly<Record<string, Roughness>> = {
    moraine: {
      ...{ swell: 0.3, size: 4, height: 0.4, towers: 0 },
      ...{ slab: 30, step: 0, level: 0, gap: 0, deep: 0, open: 0, cut: 40 },
    },
    popcorn: {
      ...{ swell: 0.7, size: 3.2, height: 1.9, towers: 5 },
      ...{ slab: 7, step: 1.5, level: 0.5, gap: 0.9, deep: 5, open: 0.45, cut: 9 },
    },
    maze: {
      ...{ swell: 1, size: 8, height: 2.4, towers: 17 },
      ...{ slab: 11, step: 3.2, level: 0.85, gap: 1.7, deep: 13, open: 0.6, cut: 16 },
    },
    "football-field": {
      ...{ swell: 0.25, size: 7, height: 0.3, towers: 4 },
      ...{ slab: 8, step: 0.2, level: 0, gap: 0.4, deep: 5, open: 0.6, cut: 80 },
    },
    "upper-icefall": {
      ...{ swell: 1.1, size: 10, height: 2.8, towers: 22 },
      ...{ slab: 10, step: 4.4, level: 0.9, gap: 2.2, deep: 17, open: 0.7, cut: 18 },
    },
    "western-cwm": {
      ...{ swell: 0.35, size: 14, height: 0.3, towers: 0 },
      ...{ slab: 26, step: 0.5, level: 0, gap: 3.2, deep: 22, open: 0.8, cut: 300 },
    },
  };
  private static readonly PLAIN: Roughness = {
    ...{ swell: 0.3, size: 8, height: 0.4, towers: 0 },
    ...{ slab: 40, step: 0, level: 0, gap: 0, deep: 0, open: 0, cut: 60 },
  };
  /** How far down the valley the middle of a break lies from its ends, at the ice's edges, where
   * the ice flows slowest, and how far a break wanders from its bow, in metres. */
  private static readonly BOW = { deep: 16, wander: 7 };
  /** How far past the ice's edge inwards the glacier is broken as its part is: nearer the edge
   * it sinks to the moat. */
  private static readonly MARGIN = 12;
  /** The fins of bare ice that stand out of the moraine's rubble: how tall the tallest, in
   * metres, and how far past Crampon Point the last of them. */
  private static readonly FINS = { tall: 9, past: 22 };
  /** How far a crevasse the route's line doesn't cross must go under the glacier's surface for
   * nothing to stand over it, in metres. */
  private static readonly OPEN = 1.2;
  /** How far up the valley from Crampon Point the slabs take to stand as tall as their part's,
   * in metres. */
  private static readonly FRONT = 16;
  /** The grid the glacier's own surface is kept on, in metres up the valley. */
  private static readonly GRID = 0.5;
  /** How far past a pad's edge the ground comes back to its own, in metres. */
  static readonly PAD_EDGE = 0.35;

  readonly rows: readonly Row[];
  /** The valley the glacier lies in: where its ice is, and its walls. */
  readonly valley: Valley;
  /** The ground levelled for the camps' tents (#314): none until `level` says. */
  private pads: readonly Pad[] = [];
  private readonly noise: FieldNoise;
  private readonly surface: Float64Array;
  private readonly features: readonly Feature[];
  private readonly breaks: readonly Break[];
  private readonly slabs: readonly Slab[];
  /** How far up the valley the route's line goes, and where its moraine ends. */
  private readonly span: number;
  private readonly crampons: number;
  private readonly parts: readonly {
    readonly from: number;
    readonly to: number;
    readonly id: string;
  }[];

  constructor(
    private readonly terrain: Terrain,
    private readonly trail: Trail,
    parts: readonly PartStretch[],
    /** The stretches of the ground, by how far along it, where the trail walks bare ice. */
    private readonly ice: readonly { readonly from: number; readonly to: number }[],
    seed: number,
  ) {
    this.noise = new FieldNoise(seed);
    this.parts = parts.map(({ id, from, to }) => ({
      id,
      from: terrain.point(from).x,
      to: terrain.point(to).x,
    }));
    this.span = terrain.points.at(-1)?.[0] ?? 0;
    this.crampons = this.parts.find(({ id }) => id === "moraine")?.to ?? 0;
    const cwm = this.parts.find(({ id }) => id === "western-cwm")?.from ?? this.span;
    this.valley = new Valley(this.crampons, cwm, this.span, seed);
    this.surface = this.smoothed();
    const bare = this.lineRows();
    this.features = this.found(bare);
    this.breaks = this.broken();
    this.slabs = this.breaks.slice(0, -1).map(({ at }, index) => {
      const to = this.breaks[index + 1]?.at ?? at;
      const middle = (at + to) / 2;
      return { from: at, to, rough: this.roughness(middle), base: this.surfaceAt(middle) };
    });
    const steepAt = bare.filter(({ steep }) => steep).map(({ along }) => along);
    this.rows = bare.map((row) => ({
      ...row,
      feature: this.featureAt(row),
      wall: GlacierShape.wallShare(row, steepAt),
    }));
  }

  /** The point of the ground `side` metres to the right of the trail on a row of the line. */
  across(row: Row, side: number): GroundPoint {
    const reach = Math.abs(side);
    const feature = this.features[row.feature];
    const off = FieldNoise.smooth(GlacierShape.TRAIL, 5, reach);
    let upValley = row.x + this.bend(row.x, side);
    let held = 1 - off;
    if (feature !== undefined) {
      const length = side < 0 ? feature.left : feature.right;
      if (feature.kind === "crevasse") {
        const closing = FieldNoise.smooth(0.35 * length, length, reach);
        const fromCentre = Math.min(Math.max(row.x - feature.centre, -feature.half), feature.half);
        upValley -= 0.8 * closing * fromCentre;
        held = 1 - FieldNoise.smooth(0.5 * length, length, reach);
      } else {
        held = 1 - FieldNoise.smooth(0.45 * length, length, reach);
      }
    }
    const x = this.trail.aside(row.x) + side;
    if (row.wall > 0) {
      // A face of ice is broken into facets, each leaning its own way.
      const facet = this.noise.cell(x, row.y * 1.3, 2.4, 40);
      const lean = (facet.id - 0.5) * 0.9 + facet.towardX * 0.5 + facet.towardZ * 0.3;
      const lumps = this.noise.fractal(x / 5, row.y / 4, 2, 41) - 0.5;
      upValley += (lean + 1.6 * lumps) * off * row.wall * Math.min(held * 4, 1);
    }
    const { point: floor, share } = this.floored(x, -upValley);
    // A pad levelled for a tent is flat right to its edge: the line's relief gives way there too.
    const relief = row.relief * held * (1 - share);
    return {
      x,
      y: floor.y + relief,
      z: -upValley,
      depth: floor.depth + Math.max(-relief, 0),
    };
  }

  /** Levels the ground under the camps' tents, before its meshes are cut: each pad flat at its
   * own height, the ground round it easing back to its own past its edge. */
  level(pads: readonly Pad[]): void {
    this.pads = pads;
  }

  /** How high the ground is at a point of the world, as its meshes have it near enough: the
   * glacier's own, levelled under the tents, and near the trail the route's line on it. */
  heightAt(x: number, z: number): number {
    const upValley = -z;
    const { rows } = this;
    let low = 0;
    let high = rows.length - 1;
    while (high - low > 1) {
      const middle = (low + high) >> 1;
      if ((rows[middle]?.x ?? 0) < upValley) {
        low = middle;
      } else {
        high = middle;
      }
    }
    const below = rows[low];
    const above = rows[high];
    const floor = this.floor(x, z).y;
    if (below === undefined || above === undefined) {
      return floor;
    }
    const near = Math.abs(below.x - upValley) <= Math.abs(above.x - upValley) ? below : above;
    const side = x - this.trail.aside(near.x);
    const off = FieldNoise.smooth(GlacierShape.TRAIL, 5, Math.abs(side));
    return floor + near.relief * (1 - off) * (1 - this.floored(x, z).share);
  }

  /** How tall the towers of ice stand at their tallest, `upValley` metres up it, in metres: none
   * on the moraine and the Cwm's open snow, the tallest in the maze and the Upper Icefall. */
  towers(upValley: number): number {
    return this.roughness(upValley).towers;
  }

  /** Whether a crevasse runs under a point of the world, or within `margin` metres of it: one
   * the trail crosses, or one of the glacier's own. Nothing is pitched there. */
  crevassed(x: number, z: number, margin: number): boolean {
    return this.crossed(x, z, margin) || this.open(x, z, margin);
  }

  /** Whether one of the crevasses the trail crosses runs under a point of the world, or within
   * `margin` metres of it, where the route's line is still the ground: nothing stands there. */
  crossed(x: number, z: number, margin: number): boolean {
    const upValley = -z;
    return this.features.some(({ kind, centre, half, left, right }) => {
      const side = x - this.trail.aside(centre);
      const length = side < 0 ? left : right;
      return (
        kind === "crevasse" &&
        Math.abs(side) < length + margin &&
        Math.abs(upValley - centre - this.bend(centre, side)) < half + margin
      );
    });
  }

  /** Whether one of the glacier's own crevasses is open under a point of the world, or within
   * `margin` metres of it. */
  open(x: number, z: number, margin: number): boolean {
    const under = (dx: number, dz: number): boolean =>
      this.valley.outside(x + dx, dz - z) < 0 &&
      this.brokenAt(x + dx, dz - z).cut > GlacierShape.OPEN;
    return (
      under(0, 0) ||
      (margin > 0 &&
        (under(margin, 0) || under(-margin, 0) || under(0, margin) || under(0, -margin)))
    );
  }

  /** How far down the flow and up it the edges of the slab of ice a point stands on are, in
   * metres: its lower edge is the lip it breaks off at. */
  slabAt(x: number, z: number): { readonly below: number; readonly above: number } {
    const { below, above } = this.brokenAt(x, -z);
    return { below, above };
  }

  /** The glacier's own surface and the valley's sides on it at a point of the world, with none
   * of the ice's breaks: what the far walls' mesh is cut from, so it meets the ground's. */
  beyond(x: number, z: number): number {
    return this.baseAt(-z) + this.valley.sides(x, -z);
  }

  /** How far to the right of the valley's axis the trail's centre is, `upValley` metres up it. */
  asideOf(upValley: number): number {
    return this.trail.aside(upValley);
  }

  /** What the ice is at a row's point `side` metres off the trail: 0 for the glacier's snow, up
   * to 1 where the trail walks bare ice or a fin of ice stands out of the rubble (`bare`);
   * and down to −1 on snow the climbers' boots have trodden, along the trail's middle, as the
   * physics has it trodden (#357). */
  kind(row: Row, side: number): number {
    const bare = this.ice.some(({ from, to }) => row.along >= from - 0.5 && row.along <= to + 0.5);
    const onIce = bare ? 1 - FieldNoise.smooth(2.5, 7, Math.abs(side)) : 0;
    const hard = Math.max(onIce, this.bare(row.x, this.trail.aside(row.x) + side));
    const onRoute = row.along >= 0 && row.along <= this.terrain.length && !row.steep;
    const trodden = onRoute ? Snowpack.trodden(side) : 0;
    return hard > 0.02 ? hard : -trodden;
  }

  /** How much of the ground is stone at a point of the world: up to 1 where the moraine's
   * rubble lies on the ice, all of it below Crampon Point, where the ice begins, and a strip
   * along each edge of the ice, none on a fin of bare ice standing out of it; and up to 2 on
   * the rock of the valley's walls. */
  rubble(upValley: number, x: number): number {
    const out = this.valley.outside(x, upValley);
    // Stones lie along the ice's edges too, shed by the walls, and the walls are rock.
    const lateral = Math.abs(out - 3) < 20 ? 0.9 * Math.exp(-(((out - 3) / 8) ** 2)) : 0;
    const wall = FieldNoise.smooth(7, 15, out);
    const onIce = out < 12 ? this.moraine(upValley, x) : 0;
    const stone = Math.max(onIce, lateral, wall);
    return stone * (1 - this.bare(upValley, x)) + wall;
  }

  /** How much of the ground at a point of the world is a fin of bare ice, standing out of the
   * moraine's rubble, 0 to 1. */
  bare(upValley: number, x: number): number {
    return FieldNoise.smooth(0.3, 1.1, this.fin(x, upValley));
  }

  /** How much of the glacier's ice is under the moraine's rubble at a point, 0 to 1: all of it
   * below Crampon Point, with a ragged edge. */
  private moraine(upValley: number, x: number): number {
    const end = this.crampons;
    const ragged = (this.noise.fractal(x / 9, upValley / 9, 2, 50) - 0.5) * 10;
    return 1 - FieldNoise.smooth(end - 4, end + 5, upValley + ragged);
  }

  /** How tall a fin of bare ice stands out of the rubble at a point, in metres: the sails of
   * ice the sun leaves standing on the glacier below the Icefall, in rows down the flow, among
   * Base Camp's tents' neighbours but never on the camp's own ground, and none much past
   * Crampon Point. */
  private fin(x: number, upValley: number): number {
    const { FINS, BEFORE } = GlacierShape;
    const zone =
      (1 - FieldNoise.smooth(this.crampons + 4, this.crampons + FINS.past, upValley)) *
      FieldNoise.smooth(-BEFORE + 10, -BEFORE + 40, upValley);
    if (zone <= 0 || this.valley.outside(x, upValley) > -GlacierShape.MARGIN) {
      return 0;
    }
    const side = Math.abs(x - this.trail.aside(upValley));
    const camp =
      FieldNoise.smooth(-84, -70, upValley) *
      (1 - FieldNoise.smooth(9, 16, upValley)) *
      (1 - FieldNoise.smooth(50, 60, side));
    const clear = FieldNoise.smooth(GlacierShape.TRAIL + 3, 12, side) * (1 - camp);
    const patch = FieldNoise.smooth(0.4, 0.58, this.noise.fractal(x / 55, upValley / 55, 2, 83));
    const ridge = this.noise.ridged(x / 21, upValley / 34, 2, 82);
    const tall = Math.max(ridge - 0.55, 0) / 0.45;
    // Far from the trail the ground's points are too far apart to carry a fin.
    const drawn = 1 - FieldNoise.smooth(80, 120, side);
    return FINS.tall * Math.pow(tall, 1.4) * patch * zone * clear * drawn;
  }

  /** The glacier's own ground at a point of the world, away from the route's line: its surface,
   * and on it the swell, the hummocks and the blocks of the part of the route it's level with. */
  floor(x: number, z: number): GroundPoint {
    return this.floored(x, z).point;
  }

  /** The glacier's own ground at a point, and how much of it a tent's pad has levelled. */
  private floored(x: number, z: number): { readonly point: GroundPoint; readonly share: number } {
    const upValley = -z;
    const { BEFORE, AFTER, MARGIN } = GlacierShape;
    const reach = Math.abs(x - this.trail.aside(upValley));
    const out = this.valley.outside(x, upValley);
    // The ice is broken as its part is from the trail's edge to the ice's own; the ground is
    // smooth at its far ends, where the far walls' mesh takes it on.
    const ends =
      FieldNoise.smooth(-BEFORE, -BEFORE + 30, upValley) *
      (1 - FieldNoise.smooth(this.span + AFTER - 30, this.span + AFTER, upValley));
    const rough =
      FieldNoise.smooth(GlacierShape.TRAIL, 9, reach) *
      (1 - FieldNoise.smooth(-MARGIN, 0, out)) *
      ends;
    let relief = 0;
    let depth = 0;
    if (rough > 0) {
      const { swell, size, height } = this.roughness(upValley);
      const lumps = (this.noise.fractal(x / 26, z / 26, 3, 1) - 0.5) * 5;
      const hummocks = (this.noise.ridged(x / 7, z / 7, 3, 2) - 0.4) * 0.7;
      const cell = this.noise.cell(x, z, size, 3);
      const turn = cell.id * 2 * Math.PI * 7;
      const tilt = (cell.towardX * Math.cos(turn) + cell.towardZ * Math.sin(turn)) * 0.6;
      const crack = FieldNoise.smooth(0.1, 0.02, cell.next - cell.nearest);
      const block = (Math.pow(cell.id, 1.3) + tilt - 0.4) * height;
      const broken = this.brokenAt(x, upValley);
      // The moraine: cones of rubble on the ice, a few metres high, and the fins of bare ice.
      const moraine = this.moraine(upValley, x);
      const cones =
        moraine *
        ((this.noise.ridged(x / 14, z / 14, 3, 80) - 0.35) * 2.6 +
          (this.noise.fractal(x / 48, z / 48, 2, 81) - 0.5) * 6 * FieldNoise.smooth(9, 30, reach));
      depth = rough * Math.max(broken.cut, crack * height * 0.8);
      relief =
        rough *
          (swell * (lumps + hummocks) + block - crack * height * 0.8 + broken.top - broken.cut) +
        rough * cones +
        this.fin(x, upValley);
    }
    const own = this.baseAt(upValley) + this.valley.sides(x, upValley) + relief;
    const { y, share } = this.levelled(x, z, own);
    return { point: { x, y, z, depth: depth * (1 - share) }, share };
  }

  /** The broken ice at a point: the slab it's on, its top's height by the slab's own level and
   * tilt, and the crevasse at the nearer of the slab's two edges or the break along the flow
   * that cuts the slab, where either is open. */
  private brokenAt(x: number, upValley: number): Broken {
    const { breaks, slabs, noise } = this;
    const flow = this.flow(x, upValley);
    let low = 0;
    let high = breaks.length - 1;
    while (high - low > 1) {
      const middle = (low + high) >> 1;
      if ((breaks[middle]?.at ?? 0) <= flow) {
        low = middle;
      } else {
        high = middle;
      }
    }
    const slab = slabs[low];
    if (slab === undefined) {
      return { top: 0, cut: 0, below: 0, above: 0 };
    }
    const { rough } = slab;
    const length = slab.to - slab.from;
    const below = Math.max(flow - slab.from, 0);
    const above = Math.max(slab.to - flow, 0);
    const across = x - this.valley.axis(upValley);
    // Cut again along the flow, each slab at its own places, as bricks are laid.
    const ragged = (noise.fractal(x / 23, upValley / 23, 2, 62) - 0.5) * 10;
    const at = (across + ragged) / rough.cut + noise.corner(low, 0, 63) * 7;
    const piece = Math.floor(at);
    const along = at - piece;
    const held = Math.min(rough.cut, 30);
    // Each piece of a slab has lost its own share of the slope, so a riser is no straight wall
    // from one side of the glacier to the other.
    const level = rough.level * Math.min(0.35 + 1.1 * noise.corner(low, piece, 70), 1);
    // The Icefall's foot is no wall: its first slabs stand up out of the moraine little by little.
    const front = FieldNoise.smooth(
      this.crampons - 2,
      this.crampons + GlacierShape.FRONT,
      upValley,
    );
    const top =
      (2 * noise.corner(low, piece, 64) - 1) * rough.step * front -
      level * front * (this.surfaceAt(upValley) - slab.base) +
      (below / length - 0.5) * length * (noise.corner(low, piece, 65) - 0.5) * 0.16 * rough.level +
      (along - 0.5) * held * (noise.corner(low, piece, 66) - 0.5) * 0.12 * rough.level;
    const nearer = below < above ? low : low + 1;
    const edge = breaks[nearer];
    let cut = 0;
    if (edge !== undefined && edge.gap > 0) {
      const side = x - this.trail.aside(upValley);
      const own = edge.held === null ? 0 : side < 0 ? edge.held.left : edge.held.right;
      const past =
        edge.held === null ? 1 : FieldNoise.smooth(0.55 * own, 1.05 * own, Math.abs(side));
      const lens = noise.at(across / edge.long + nearer * 7.31, nearer * 1.93, 67);
      const opened = FieldNoise.smooth(
        0.85 - edge.open,
        1.15 - edge.open,
        lens + 0.25 * (1 - past) + (edge.held === null ? 0 : 0.2),
      );
      const inside = 1 - FieldNoise.smooth(0.8, 1, Math.abs(this.valley.across(x, upValley)));
      const wide = edge.gap * opened * past * inside;
      const from = Math.min(below, above);
      if (from < wide) {
        cut = edge.deep * Math.pow(wide / edge.gap, 0.7) * Math.pow(1 - from / wide, 0.6);
      }
    }
    const joint = along < 0.5 ? piece : piece + 1;
    const narrow = rough.gap * 0.45 * noise.corner(low, joint, 68);
    const off = Math.min(along, 1 - along) * rough.cut;
    if (off < narrow && noise.corner(low, joint, 69) < 0.6) {
      cut = Math.max(cut, 0.45 * rough.deep * Math.pow(1 - off / narrow, 0.6));
    }
    return { top, cut, below, above };
  }

  /** Where a point is down the glacier in the flow's own measure, in metres: the ice flows
   * fastest down the glacier's middle, so a break across it is bowed down the valley there, and
   * wanders a little; along the route's line it is nearly the metres up the valley. */
  private flow(x: number, upValley: number): number {
    const { BOW } = GlacierShape;
    const share = Math.min(Math.abs(this.valley.across(x, upValley)), 1.3);
    const wander = (this.noise.fractal(x / 31, upValley / 31, 3, 60) - 0.5) * 2 * BOW.wander;
    return upValley - BOW.deep * share * share + wander;
  }

  /** The breaks across the glacier, in order up it: one for each crevasse the route's line
   * crosses, where it crosses it, and between them as many as that part of the route has. */
  private broken(): readonly Break[] {
    const { BEFORE, AFTER } = GlacierShape;
    const { noise } = this;
    const long = (rough: Roughness): number => Math.min(Math.max(rough.cut * 1.2, 22), 90);
    const breaks: Break[] = this.features
      .filter(({ kind }) => kind === "crevasse")
      .map(({ centre, half, deep, left, right }) => {
        const rough = this.roughness(centre);
        return {
          at: this.flow(this.trail.aside(centre), centre),
          gap: Math.max(half, 0.8),
          deep,
          open: Math.max(rough.open, 0.6),
          long: long(rough),
          held: { left, right },
          number: 0,
        };
      });
    const held = breaks.map(({ at }) => at);
    let at = -BEFORE - 60;
    for (let number = 1; at < this.span + AFTER + 60; number += 1) {
      const rough = this.roughness(at);
      at += rough.slab * (0.65 + 0.7 * noise.corner(number, 0, 61));
      if (held.some((other) => Math.abs(other - at) < 0.55 * rough.slab)) {
        continue;
      }
      breaks.push({
        at,
        gap: rough.gap * (0.45 + 0.75 * noise.corner(number, 1, 61)),
        deep: rough.deep * (0.5 + 0.5 * noise.corner(number, 2, 61)),
        open: rough.open,
        long: long(rough),
        held: null,
        number,
      });
    }
    return breaks
      .sort((one, other) => one.at - other.at)
      .map((each, number) => ({ ...each, number }));
  }

  /** The ground's height `y` at a point, levelled by the pad it's on or near: and how much of
   * it is the pad's. */
  private levelled(x: number, z: number, y: number): { y: number; share: number } {
    let levelled = y;
    let most = 0;
    const edge = GlacierShape.PAD_EDGE;
    for (const pad of this.pads) {
      const dx = x - pad.x;
      const dz = z - pad.z;
      const far = pad.long + pad.wide + edge;
      if (dx * dx + dz * dz > far * far) {
        continue;
      }
      // Along the pad, the way its heading looks, and across it.
      const along = Math.abs(-dx * Math.sin(pad.heading) - dz * Math.cos(pad.heading));
      const across = Math.abs(dx * Math.cos(pad.heading) - dz * Math.sin(pad.heading));
      const out = Math.max(along - pad.long, across - pad.wide, 0);
      const share = 1 - FieldNoise.smooth(0, edge, out);
      if (share > 0) {
        levelled += (pad.y - levelled) * share;
        most = Math.max(most, share);
      }
    }
    return { y: levelled, share: most };
  }

  /** The glacier's own surface `x` metres up the valley: the route's line with its crevasses
   * filled and its blocks taken off, and smoothed. */
  surfaceAt(x: number): number {
    const { surface } = this;
    const at = (x + GlacierShape.BEFORE) / GlacierShape.GRID;
    const index = Math.min(Math.max(Math.floor(at), 0), surface.length - 2);
    const share = Math.min(Math.max(at - index, 0), 1);
    const low = surface[index] ?? 0;
    return low + ((surface[index + 1] ?? low) - low) * share;
  }

  /** The glacier's own surface anywhere up or down the valley: past the ground's ends it falls
   * away down the valley and climbs on up the Cwm. */
  private baseAt(upValley: number): number {
    const { BEFORE, AFTER } = GlacierShape;
    const from = -BEFORE;
    const to = this.span + AFTER;
    const held = Math.min(Math.max(upValley, from), to);
    return (
      this.surfaceAt(held) + Math.min(upValley - from, 0) * 0.05 + Math.max(upValley - to, 0) * 0.07
    );
  }

  /** How far a row's point is carried up or down the valley `side` metres from the trail: the
   * crevasses and the walls cross the glacier as its breaks do, along the flow's bow, so one of
   * the route's crevasses runs on into the break that carries it across the ice. */
  private bend(x: number, side: number): number {
    const far = FieldNoise.smooth(GlacierShape.TRAIL, GlacierShape.TRAIL + 4, Math.abs(side));
    if (far === 0) {
      return 0;
    }
    const on = this.trail.aside(x);
    const flow = this.flow(on, x);
    let carried = 0;
    for (let pass = 0; pass < 3; pass += 1) {
      carried += flow - this.flow(on + side, x + carried);
    }
    return carried * far;
  }

  /** How broken the ground is `x` metres up the valley, eased from one part into the next. */
  private roughness(x: number): Roughness {
    const blend = 8;
    const sum: Record<string, number> = {};
    let total = 0;
    for (const { id, from, to } of this.parts) {
      const inside = Math.min(x - from, to - x);
      if (inside <= -blend) {
        continue;
      }
      const weight = FieldNoise.smooth(-blend, blend, inside);
      const part = GlacierShape.ROUGHNESS[id] ?? GlacierShape.PLAIN;
      for (const [name, value] of Object.entries(part)) {
        sum[name] = (sum[name] ?? 0) + value * weight;
      }
      total += weight;
    }
    if (total <= 0) {
      return GlacierShape.PLAIN;
    }
    const of = (name: keyof Roughness): number => (sum[name] ?? 0) / total;
    return {
      swell: of("swell"),
      size: of("size"),
      height: of("height"),
      towers: of("towers"),
      slab: of("slab"),
      step: of("step"),
      level: of("level"),
      gap: of("gap"),
      deep: of("deep"),
      open: of("open"),
      cut: of("cut"),
    };
  }

  /** How much of a wall a row is: all of one on a face, and less by how far along the ground
   * the nearest face is, to none 2 m off. `faces` are the faces' points, in order. */
  private static wallShare(row: Row, faces: readonly number[]): number {
    if (row.steep) {
      return 1;
    }
    let low = 0;
    let high = faces.length - 1;
    while (low < high) {
      const middle = (low + high) >> 1;
      if ((faces[middle] ?? 0) < row.along) {
        low = middle + 1;
      } else {
        high = middle;
      }
    }
    const nearest = Math.min(
      Math.abs((faces[low] ?? Infinity) - row.along),
      Math.abs((faces[low - 1] ?? Infinity) - row.along),
    );
    return 1 - FieldNoise.smooth(0, 2, nearest);
  }

  /** The crevasse or the block a row is in, or −1. */
  private featureAt(row: Row): number {
    if (Math.abs(row.relief) < GlacierShape.FEATURE && !row.steep) {
      return -1;
    }
    return this.features.findIndex(
      ({ centre, half, kind }) =>
        Math.abs(row.x - centre) <= half + 1e-6 && (kind === "crevasse") === row.relief < 0,
    );
  }

  /** The crevasses and the blocks along the line: each stretch of it that stays under the
   * glacier's surface, or over it, with how far it reaches to each side, by the level's seed. */
  private found(rows: readonly Row[]): readonly Feature[] {
    const features: Feature[] = [];
    let from: Row | null = null;
    let last: Row | null = null;
    let deepest = 0;
    const close = (): void => {
      if (from !== null && last !== null && Math.abs(deepest) >= 2 * GlacierShape.FEATURE) {
        const crevasse = deepest < 0;
        const number = features.length;
        const [near, far] = crevasse ? [24, 14] : [6, 9];
        features.push({
          kind: crevasse ? "crevasse" : "block",
          centre: (from.x + last.x) / 2,
          half: (last.x - from.x) / 2,
          deep: Math.abs(deepest),
          left: near + far * this.noise.corner(number, 0, 30),
          right: near + far * this.noise.corner(number, 1, 30),
        });
      }
      from = null;
      deepest = 0;
    };
    for (const row of rows) {
      const side = Math.abs(row.relief) < GlacierShape.FEATURE ? 0 : Math.sign(row.relief);
      if (from !== null && side !== Math.sign(deepest)) {
        close();
      }
      if (side !== 0) {
        from ??= row;
        last = row;
        deepest = side * Math.max(Math.abs(deepest), Math.abs(row.relief));
      }
    }
    close();
    return features;
  }

  /** The line's points, every corner of it and points between them a step apart, and flat
   * ground on past each end. */
  private lineRows(): Row[] {
    const { terrain } = this;
    const { STEP, BEFORE, AFTER } = GlacierShape;
    const rows: Row[] = [];
    const push = (along: number, x: number, y: number, steep: boolean): void => {
      rows.push({ along, x, y, steep, wall: 0, relief: y - this.surfaceAt(x), feature: -1 });
    };
    const [first] = terrain.points;
    const last = terrain.points.at(-1);
    if (first === undefined || last === undefined) {
      return rows;
    }
    for (let back = BEFORE; back > 0; back -= 2 * STEP) {
      push(-back, first[0] - back, first[1], false);
    }
    for (const [index, [x, y]] of terrain.points.entries()) {
      const along = terrain.alongs[index] ?? 0;
      const next = terrain.points[index + 1];
      const before = terrain.points[index - 1];
      const steepTo = (other: readonly [number, number] | undefined): boolean =>
        other !== undefined && Math.abs(other[1] - y) > 2 * Math.abs(other[0] - x);
      push(along, x, y, steepTo(next) || steepTo(before));
      if (next === undefined) {
        continue;
      }
      const length = (terrain.alongs[index + 1] ?? along) - along;
      const pieces = Math.ceil(length / STEP);
      for (let piece = 1; piece < pieces; piece += 1) {
        const share = piece / pieces;
        push(
          along + length * share,
          x + (next[0] - x) * share,
          y + (next[1] - y) * share,
          steepTo(next),
        );
      }
    }
    for (let on = 2 * STEP; on <= AFTER; on += 2 * STEP) {
      push(terrain.length + on, last[0] + on, last[1], false);
    }
    return rows;
  }

  /** The glacier's own surface on its grid: the line's height, its crevasses closed over and
   * its blocks cut off, then smoothed; past the route's ends it lies level a while, then falls
   * away down the valley and climbs on up it. */
  private smoothed(): Float64Array {
    const { terrain } = this;
    const { GRID, BEFORE, AFTER } = GlacierShape;
    const [first] = terrain.points;
    const last = terrain.points.at(-1);
    const span = last?.[0] ?? 0;
    const count = Math.ceil((BEFORE + span + AFTER) / GRID) + 1;
    const level = 30;
    const line = Float64Array.from({ length: count }, (_, index) => {
      const x = index * GRID - BEFORE;
      if (x < 0) {
        return (first?.[1] ?? 0) + Math.min(x + level, 0) * 0.04;
      }
      if (x > span) {
        return (last?.[1] ?? 0) + Math.max(x - span - level, 0) * 0.05;
      }
      return terrain.height(x);
    });
    const spread = (values: Float64Array, metres: number, pick: (a: number, b: number) => number) =>
      Float64Array.from(values, (_, index) => {
        const reach = Math.round(metres / GRID);
        let picked = values[index] ?? 0;
        for (let off = -reach; off <= reach; off += 1) {
          picked = pick(picked, values[Math.min(Math.max(index + off, 0), count - 1)] ?? picked);
        }
        return picked;
      });
    const closed = spread(spread(line, 5, Math.max), 5, Math.min);
    const opened = spread(spread(closed, 7, Math.min), 7, Math.max);
    const sigma = 5 / GRID;
    const reach = Math.round(3 * sigma);
    return Float64Array.from(opened, (_, index) => {
      let sum = 0;
      let weight = 0;
      for (let off = -reach; off <= reach; off += 1) {
        const bell = Math.exp(-(off * off) / (2 * sigma * sigma));
        sum += bell * (opened[Math.min(Math.max(index + off, 0), count - 1)] ?? 0);
        weight += bell;
      }
      return sum / weight;
    });
  }
}
