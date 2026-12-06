import type { AlongStretch, Terrain } from "../physics";
import { GlacierShape } from "./glacier-shape";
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

/**
 * What a climber's boots come down on, as the picture shows it (#352): the glacier's snow, the
 * route's bare ice where the physics has it (#190), or the moraine's stones below the ice; and,
 * in the snow, how far a boot sinks into it. Packed down the trail's middle by hundreds of boots,
 * the snow holds a boot within a centimetre in the cold of the night, when the Icefall is
 * climbed, and gives a few as the sun softens it; snow nobody has trodden takes a boot in deeper,
 * to the ankle by the warmest hour or in new snow. How soft the snow is comes from the warmth that
 * brings the seracs down (`ObjectiveHazards.warmth`), and from snow falling. The picture's own:
 * the physics walks at its own pace whatever the snow.
 */
export class Underfoot {
  /** How far a boot sinks into the snow, in metres: on the trail's packed middle and in snow
   * nobody has trodden, frozen hard and at its softest. */
  private static readonly SINK = {
    trodden: { hard: 0.01, soft: 0.05 },
    untrodden: { hard: 0.03, soft: 0.2 },
  };

  /** How soft the snow is now, from 0 frozen hard to 1 at its softest. */
  private soft = 0;

  constructor(
    private readonly terrain: Terrain,
    /** The stretches of the ground, by how far along it, that are bare ice. */
    private readonly ice: readonly AlongStretch[],
    private readonly shape: GlacierShape,
    private readonly trail: Trail,
  ) {}

  /** How soft the snow is now, from 0 frozen hard to 1 at its softest. */
  get softness(): number {
    return this.soft;
  }

  /** Softens the snow as the sun has warmed the ice, 0 to 1 (`ObjectiveHazards.warmth`), or as
   * much of the sky is snowing, 0 to 1: whichever makes it softer. */
  soften(warmth: number, snowing: number): void {
    this.soft = Math.min(Math.max(warmth, snowing, 0), 1);
  }

  /** What a boot comes down on `along` the ground, `side` metres to the right of the trail's
   * middle: the bare ice where the physics has it, the moraine's stones where they've covered the
   * ice, and the snow everywhere else. */
  footing(along: number, side: number): "snow" | "ice" | "rock" {
    if (this.ice.some(({ from, to }) => along >= from && along <= to)) {
      return "ice";
    }
    const { x } = this.terrain.point(along);
    return this.shape.rubble(x, this.trail.aside(x) + side) > 1 ? "rock" : "snow";
  }

  /** How far a boot sinks into the snow `along` the ground, `side` metres to the right of the
   * trail's middle, in metres: none on ice or stone. */
  sink(along: number, side: number): number {
    if (this.footing(along, side) !== "snow") {
      return 0;
    }
    const { trodden, untrodden } = Underfoot.SINK;
    const packed = trodden.hard + (trodden.soft - trodden.hard) * this.soft;
    const loose = untrodden.hard + (untrodden.soft - untrodden.hard) * this.soft;
    return loose + (packed - loose) * GlacierShape.trodden(side);
  }
}
