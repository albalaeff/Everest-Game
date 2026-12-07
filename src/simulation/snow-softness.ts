import type { DayWarmth } from "./day-warmth";
import type { MountainClock } from "./mountain-clock";
import { HazardChance } from "./objective-hazards";
import type { HazardWeather } from "./objective-hazards";
import type { SkyTurn } from "./weather";

/** The sky as the snow feels it: how it's turning from one weather to the next (`Weather`'s). */
export interface TurningSky {
  readonly turn: SkyTurn;
}

/**
 * How soft the snow underfoot is (#357), from 0, frozen hard in the cold of the night, to 1 at its
 * softest: softened as the sun warms the ice through the day (`DayWarmth`), the warmth that brings
 * the seracs down, and soft at once under new snow falling; as the sky turns from one weather to
 * the next, between the two. The slope physics sinks a boot into it, and slows a walker off the
 * trail by it. It keeps no state: the hour is the clock's and the weather the sky's, which the
 * saves keep, and it needs nothing but the four operations.
 */
export class SnowSoftness {
  constructor(
    private readonly warmth: DayWarmth,
    private readonly clock: MountainClock,
    private readonly sky: TurningSky,
  ) {}

  /** How soft the snow is now. */
  get now(): number {
    const { from, to, share } = this.sky.turn;
    return this.in(from) * (1 - share) + this.in(to) * share;
  }

  /** How soft the snow is in `weather`, at this hour: as soft as it gets while snow falls, and
   * as the sun has warmed it otherwise. */
  private in(weather: HazardWeather): number {
    return HazardChance.snows(weather) ? 1 : this.warmth.at(this.clock.timeOfDay, weather);
  }
}
