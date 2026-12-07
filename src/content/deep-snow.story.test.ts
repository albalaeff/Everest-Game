import { describe, expect, it } from "vitest";

import { Expedition, MountainClock, SimulationClock } from "../simulation";
import type { GameAction, HazardWeather } from "../simulation";
import { KnowledgeBase } from "./knowledge-base";
import { KNOWLEDGE_FILES } from "./knowledge-files";
import { Mountain } from "./mountain";
import { Section } from "./section";

const knowledge = new KnowledgeBase(KNOWLEDGE_FILES);
const PLAYER = Section.PLAYER;
/** On the snow of the approach to the first ladder, past the moraine's stones. */
const APPROACH = 22;

/** The player alone with Pemba on the Icefall, set off at `time` in a weather held all day,
 * standing on the approach's snow, `side` metres to the right of the trail's middle. */
function standing(time: string, weather: HazardWeather, side = 0) {
  const mountain = new Mountain(knowledge);
  const rules = mountain.rules();
  const scenario = mountain.scenario(1, undefined, undefined, false, undefined, true, weather);
  const { date } = scenario.start[MountainClock.NAME] as unknown as { readonly date: string };
  const start = { ...scenario.start, [MountainClock.NAME]: MountainClock.start({ date, time }) };
  const expedition = Expedition.start({ ...scenario, start }, rules.all);
  rules.physics.stand(PLAYER, APPROACH, false);
  if (side !== 0) {
    const across: GameAction = { kind: "across", climber: PLAYER, share: 1, to: side };
    expedition.advance([across]);
    for (let step = 1; step < 4 * side * SimulationClock.STEPS_PER_SECOND; step += 1) {
      expedition.advance();
    }
  }
  return { rules, expedition };
}

/** How far up the ground the player walks in a second of play, `side` metres off the trail's
 * middle, at `time` in `weather`. */
function walked(time: string, weather: HazardWeather, side: number): number {
  const { rules, expedition } = standing(time, weather, side);
  const from = rules.physics.along(PLAYER);
  expedition.advance([{ kind: "walk", climber: PLAYER, direction: "right" }]);
  for (let step = 1; step < SimulationClock.STEPS_PER_SECOND; step += 1) {
    expedition.advance();
  }
  return rules.physics.along(PLAYER) - from;
}

/**
 * Deep snow on the Icefall (#357): the Icefall is climbed in the night, when the snow is frozen
 * hard, and by the afternoon the sun has softened it, as it has the seracs; new snow falling is
 * soft at once. Down the trail's packed middle the walk keeps its pace, the route's hours are
 * fitted to it; off the trail a boot sinks deeper, and the softer the snow the slower the walk.
 */
describe("Deep snow on the Icefall (#357)", () => {
  it("is frozen hard at the hour the climbs set off, soft by the afternoon and in falling snow", () => {
    const softness = (time: string, weather: HazardWeather) =>
      standing(time, weather).rules.physics.snowpack.softness;

    expect(softness("03:00", "clear")).toBe(0);
    expect(softness("14:00", "clear")).toBe(1);
    expect(softness("14:00", "cloud")).toBeGreaterThan(0);
    expect(softness("14:00", "cloud")).toBeLessThan(1);
    expect(softness("03:00", "snow")).toBe(1);
  });

  it("takes a boot in deeper off the trail than on it, and deeper in the afternoon", () => {
    const sink = (time: string, side: number) =>
      standing(time, "clear").rules.physics.snowpack.sink(APPROACH, side);

    expect(sink("03:00", 0)).toBeCloseTo(0.01, 6);
    expect(sink("03:00", 3)).toBeCloseTo(0.03, 6);
    expect(sink("14:00", 0)).toBeCloseTo(0.05, 6);
    expect(sink("14:00", 3)).toBeCloseTo(0.2, 6);
    expect(standing("14:00", "clear").rules.physics.snowpack.sink(10, 3)).toBe(0);
  });

  it("walks a quarter slower off the trail in the afternoon's soft snow, and hardly slower at night", () => {
    const trail = walked("03:00", "clear", 0);
    const afternoon = walked("14:00", "clear", 3) / trail;
    const night = walked("03:00", "clear", 3) / trail;

    // The trail's own pace is the same at either hour.
    expect(walked("14:00", "clear", 0)).toBe(trail);
    expect(afternoon).toBeGreaterThan(0.72);
    expect(afternoon).toBeLessThan(0.8);
    expect(night).toBeGreaterThan(0.92);
    expect(night).toBeLessThan(0.97);
  });
});
