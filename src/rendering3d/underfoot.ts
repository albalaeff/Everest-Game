import type { AlongStretch, Snowpack, Terrain } from "../physics";
import type { GlacierShape } from "./glacier-shape";
import type { Spot, Trail } from "./trail";

/** What a boot comes down on: the glacier's snow, the route's bare ice, the moraine's stones, a
 * ladder's rung, or a face of ice it's kicked into on its front points. */
export type Footing = "snow" | "ice" | "rock" | "rung" | "face";

/** A boot put down (#352): for its print in the snow, the snow it kicks up and its crunch. */
export interface Footfall {
  /** Whether it's the player's own boot. */
  readonly own: boolean;
  /** Which boot: 0 the left, 1 the right. */
  readonly foot: 0 | 1;
  /** Where it came down, in the world: over the middle of its sole, on the snow's surface. */
  readonly at: Spot;
  /** The way it points, about the vertical, as a climber's heading: 0 up the valley. */
  readonly heading: number;
  /** How steeply the ground under it rises the way it points, in metres a metre. */
  readonly slope: number;
  readonly footing: Footing;
  /** How far it sank in, in metres. */
  readonly sink: number;
  /** How much of a walk it was, from 0 a shuffle to 1 in full stride. */
  readonly pace: number;
}

/** The ground as the physics has it (`SlopePhysics`): its line, its bare ice, and the snow on
 * it. */
export interface SnowyGround {
  readonly terrain: Terrain;
  readonly ice: readonly AlongStretch[];
  readonly snowpack: Snowpack;
}

/**
 * What a climber's boots come down on, as the picture shows it (#352): the glacier's snow, the
 * route's bare ice where the physics has it (#190), or the moraine's stones below the ice; and,
 * in the snow, how far a boot sinks into it, as the physics has it (#357), which walks a climber
 * slower the deeper it sinks than on the trail. Packed down the trail's middle by hundreds of
 * boots, the snow holds a boot within a centimetre in the cold of the night, when the Icefall is
 * climbed, and gives a few as the sun softens it; snow nobody has trodden takes a boot in deeper,
 * a fifth of a metre at the warmest hour or in new snow.
 */
export class Underfoot {
  constructor(
    private readonly ground: SnowyGround,
    private readonly shape: GlacierShape,
    private readonly trail: Trail,
  ) {}

  /** How soft the snow is now, from 0 frozen hard to 1 at its softest: the physics'. */
  get softness(): number {
    return this.ground.snowpack.softness;
  }

  /** What a boot comes down on `along` the ground, `side` metres to the right of the trail's
   * middle: the bare ice where the physics has it, the moraine's stones where they've covered the
   * ice, and the snow everywhere else. */
  footing(along: number, side: number): "snow" | "ice" | "rock" {
    if (this.ground.ice.some(({ from, to }) => along >= from && along <= to)) {
      return "ice";
    }
    const { x } = this.ground.terrain.point(along);
    return this.shape.rubble(x, this.trail.aside(x) + side) > 0.5 ? "rock" : "snow";
  }

  /** How far a boot sinks into the snow `along` the ground, `side` metres to the right of the
   * trail's middle, in metres: the physics' sink, none on ice or stone. */
  sink(along: number, side: number): number {
    return this.footing(along, side) === "snow" ? this.ground.snowpack.sink(along, side) : 0;
  }
}
