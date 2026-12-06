import { DayWarmth } from "./day-warmth";
import type { SunShares, WarmthHours } from "./day-warmth";
import type { ClimberId } from "./game-action";
import type { Json } from "./json";
import type { MountainClock } from "./mountain-clock";
import type { Moment, Rule } from "./rule";
import { SimulationClock } from "./simulation-clock";
import type { Sky } from "./weather";

/** What can come down on a climber, or give way under them (spec.md → Simulation systems). */
export type HazardKind = "serac" | "avalanche" | "crevasse" | "cornice";

/** The weather of the hour (#272): clear, cloud, falling snow, a strong wind, or a storm, which
 * is snow in a gale. The hazards and the jolts feel it as `Weather` tells them, and a storm as
 * snow and wind at once. */
export type HazardWeather = "clear" | "cloud" | "snow" | "wind" | "storm";

/** How one kind of hazard goes: its numbers, handed in from the knowledge base. */
export interface HazardOdds {
  /** How many times an hour it goes on a climber under it, in the cold of the night. */
  readonly rate: number;
  /** How many times the rate it is at the warmest hour of a sunny day. */
  readonly warmth: number;
  /** How many times the rate it is while snow falls. */
  readonly snow: number;
  /** How many times the rate it is in a strong wind. */
  readonly wind: number;
  /** How many of the mountain's seconds pass between the first sign of it going, a crack or a
   * roar, and its coming down: whoever gets clear in time is spared. 0 is no warning. */
  readonly warning: number;
  /** How long what comes down takes to fall to the route once it breaks off, in seconds of play:
   * life size, as the falls are, after its sign (#229). A serac's ice from its height; 0 for what
   * doesn't fall from above. */
  readonly fall: number;
  /** The chance it kills outright a climber it catches who isn't clipped to a rope. */
  readonly deadly: number;
  /** The same for one clipped to a rope, which holds them in the fall but not under ice. */
  readonly deadlyClipped: number;
}

/** The hazards' numbers (docs/conventions.md → Data, not literals). */
export interface HazardSettings {
  readonly kinds: Readonly<Record<HazardKind, HazardOdds>>;
  /** The day's warmth, in hours of the day: it starts to warm the ice `from`, is warmest at
   * `peak`, and is over `until`. */
  readonly warmth: WarmthHours;
  /** How much of the sun's warmth reaches the ice under cloud, and while snow falls: a share. */
  readonly sun: SunShares;
  /** The training events (#209): how many of the mountain's seconds a staged collapse cracks and
   * groans before it comes down, long enough to stop or back off. */
  readonly training: { readonly crack: number };
}

/** A stretch of the ground under a hazard, in metres along it, both ends in: a type, not an
 * interface, so that saves keep it as plain data. */
export type HazardZone = {
  readonly id: string;
  readonly kind: HazardKind;
  readonly from: number;
  readonly to: number;
};

/** A collapse staged for training (#209), as a flight simulator stages an engine failure: a
 * stretch of the ground a hazard comes down on once, cracking first when the first of its
 * `trainees`, the players it's staged for (#212), or of anyone if none are named, comes within
 * `lead` metres of it, from either side, or onto it. Not the real odds: the zones' are. */
export type HazardEvent = HazardZone & {
  readonly lead: number;
  readonly trainees?: readonly ClimberId[];
};

/** What a scenario sets: the weather, the zones of its section, and its training events. */
export interface HazardStart {
  readonly weather: HazardWeather;
  readonly zones: readonly HazardZone[];
  readonly events?: readonly HazardEvent[];
}

/** A zone that's going: it began to on the step `began`, and comes down on the step `comes`; what
 * falls from above breaks off on the step `breaks` and falls till then (#229), missing where
 * nothing does, and from the saves of builds before. */
export type Warning = {
  readonly zone: string;
  readonly kind: HazardKind;
  readonly began: number;
  readonly breaks?: number;
  readonly comes: number;
};

/** A zone that came down: when, on the mountain's clock too, who was under it then, if anyone,
 * and who of them it killed; and whether it was a training event's (#209). */
export type Strike = {
  readonly zone: string;
  readonly kind: HazardKind;
  readonly step: number;
  /** The mountain's seconds since midnight. */
  readonly timeOfDay: number;
  readonly climbers: readonly ClimberId[];
  readonly killed: readonly ClimberId[];
  readonly training?: boolean;
};

/**
 * The ground as the hazards see it: who's on it, where along it, whether they're on a rope, and
 * a way to knock them off their feet or kill them. The slope physics is it in the game; the core
 * can't import the physics, so it knows only this (docs/conventions.md → Modules).
 */
export interface HazardGround {
  /** Every living climber on the ground, in the scenario's order. */
  readonly climbers: readonly ClimberId[];
  /** How far along the ground a climber is, in metres: their feet, or their body in a fall. */
  along(climber: ClimberId): number;
  /** Whether a climber is clipped to a rope. */
  clipped(climber: ClimberId): boolean;
  /** Knocks a climber off their feet on this step: a fall, which their rope holds if clipped. */
  knock(climber: ClimberId, step: number): void;
  /** Kills a climber on this step: they fall, and never get up. */
  kill(climber: ClimberId, step: number): void;
}

/** The hazards' whole state, as saves keep it: the training events are missing from the saves
 * of builds before them (#209). */
type HazardSave = {
  readonly weather: HazardWeather;
  readonly zones: readonly HazardZone[];
  readonly events?: readonly HazardEvent[];
  readonly warnings: readonly Warning[];
  readonly strikes: readonly Strike[];
};

/**
 * How often each kind of hazard goes on a climber under it, by the hour and the weather: its rate
 * in the cold of the night, raised by the sun's warmth as the day goes (`DayWarmth`), and by snow
 * and wind.
 */
export class HazardChance {
  private static readonly HOUR = 3600;
  private static readonly WEATHERS: ReadonlySet<string> = new Set([
    "clear",
    "cloud",
    "snow",
    "wind",
    "storm",
  ]);

  private readonly warmth: DayWarmth;

  constructor(private readonly settings: HazardSettings) {
    this.warmth = new DayWarmth(settings.warmth, settings.sun);
  }

  /** Whether the hazards know a weather. */
  static knows(weather: string): boolean {
    return HazardChance.WEATHERS.has(weather);
  }

  /** Whether snow falls in a weather: in snow, and in a storm (#272). */
  static snows(weather: HazardWeather): boolean {
    return weather === "snow" || weather === "storm";
  }

  /** Whether a strong wind blows in a weather: in a wind, and in a storm (#272). */
  static blows(weather: HazardWeather): boolean {
    return weather === "wind" || weather === "storm";
  }

  /** How many times an hour `kind` goes on a climber under it, at `timeOfDay` seconds after
   * midnight, in `weather`. */
  perHour(kind: HazardKind, timeOfDay: number, weather: HazardWeather): number {
    const odds = this.settings.kinds[kind];
    const warmed = 1 + (odds.warmth - 1) * this.warmth.at(timeOfDay, weather);
    const snow = HazardChance.snows(weather) ? odds.snow : 1;
    const wind = HazardChance.blows(weather) ? odds.wind : 1;
    return odds.rate * warmed * snow * wind;
  }

  /** How warm the sun has made the ice at `timeOfDay` seconds after midnight, in `weather`: 0
   * in the cold of the night to 1 at the warmest hour of a clear day (`DayWarmth`). */
  warmthAt(timeOfDay: number, weather: HazardWeather): number {
    return this.warmth.at(timeOfDay, weather);
  }

  /** The chance `kind` goes on a climber under it within `seconds` of the mountain's time, at
   * that hour and in that weather. */
  within(seconds: number, kind: HazardKind, timeOfDay: number, weather: HazardWeather): number {
    return (this.perHour(kind, timeOfDay, weather) * seconds) / HazardChance.HOUR;
  }

  /** The chance `kind` kills a climber it catches, clipped to a rope or not. */
  deadly(kind: HazardKind, clipped: boolean): number {
    const odds = this.settings.kinds[kind];
    return clipped ? odds.deadlyClipped : odds.deadly;
  }

  /** How many steps of `seconds` each `kind` warns for before it comes down: 0 for none. */
  warningSteps(kind: HazardKind, seconds: number): number {
    return Math.ceil(this.settings.kinds[kind].warning / seconds);
  }

  /** How many steps of `seconds` a training event cracks for before it comes down. */
  crackSteps(seconds: number): number {
    return Math.ceil(this.settings.training.crack / seconds);
  }

  /** How many steps what `kind` brings down takes to fall once it breaks off (#229): its fall's
   * seconds of play, life size. */
  fallSteps(kind: HazardKind): number {
    return Math.ceil(this.settings.kinds[kind].fall * SimulationClock.STEPS_PER_SECOND - 1e-9);
  }
}

/**
 * The objective hazards, as a rule of the core (spec.md → Simulation systems): seracs, avalanches,
 * crevasses and cornices, which can't be beaten, only avoided by spending less time under them.
 * Each step someone is in a zone, it may go, at the `HazardChance` of the mountain's hour and the
 * weather. A serac or an avalanche warns first, a crack or a roar, for its kind's `warning`; then
 * it comes down and knocks everyone still in it off their feet, so whoever gets clear is spared,
 * and kills some outright, at its kind's odds for those on a rope and those off it. A snow
 * bridge or a cornice gives way at once. A zone nobody is in draws nothing, so a quick
 * crossing is a safer one, and a section with no zones draws as before. A training event (#209)
 * draws nothing to go: it cracks as the first climber comes near, for the training's crack, and
 * comes down on its stretch as a zone does, once.
 */
export class ObjectiveHazards implements Rule {
  /** Its key in scenarios and saves: never change it once saves exist. */
  static readonly NAME = "objective-hazards";
  private static readonly KINDS: ReadonlySet<string> = new Set([
    "serac",
    "avalanche",
    "crevasse",
    "cornice",
  ]);

  readonly name = ObjectiveHazards.NAME;

  private readonly chance: HazardChance;
  private state: HazardSave | null = null;

  /** `clock` is the expedition's, which runs before this in its rules, and `sky` the weather of
   * the hour, which runs before it too (#272): without one, the weather is the scenario's. */
  constructor(
    settings: HazardSettings,
    private readonly clock: MountainClock,
    private readonly ground: HazardGround,
    private readonly sky: Sky | null = null,
  ) {
    this.chance = new HazardChance(settings);
  }

  /** A scenario's start state: its weather and zones, with nothing struck yet. */
  static start(start: HazardStart): Json {
    if (!HazardChance.knows(start.weather)) {
      throw new RangeError(`The hazards don't know the weather ${start.weather}`);
    }
    for (const { id, kind, from, to } of start.zones) {
      if (!ObjectiveHazards.KINDS.has(kind)) {
        throw new RangeError(`The zone ${id} is of a hazard the game doesn't know, ${kind}`);
      }
      if (!(from >= 0 && from < to)) {
        throw new RangeError(
          `The zone ${id} has to run forward along the ground, not ${from}–${to} m`,
        );
      }
    }
    for (const event of start.events ?? []) {
      ObjectiveHazards.check(event);
    }
    const save: HazardSave = {
      weather: start.weather,
      zones: start.zones,
      ...(start.events === undefined ? {} : { events: start.events }),
      warnings: [],
      strikes: [],
    };
    return save;
  }

  get weather(): HazardWeather {
    return this.loaded.weather;
  }

  /** How warm the sun has made the ice now, in the hazards' weather: 0 in the cold of the night
   * to 1 at the warmest hour of a clear day. What brings the seracs down softens the snow
   * underfoot, as the picture shows it (#352). */
  get warmth(): number {
    return this.chance.warmthAt(this.clock.timeOfDay, this.weather);
  }

  /** Stages a training event (#209) between steps, as a scenario stages one, beside those staged
   * already: the god mode's (#245), never a rule's. One with the same id goes from its place. */
  stageEvent(event: HazardEvent): void {
    ObjectiveHazards.check(event);
    const { events = [] } = this.loaded;
    const others = events.filter(({ id }) => id !== event.id);
    const kept = others.length === events.length ? [...events, event] : events;
    this.state = {
      ...this.loaded,
      events: kept.map((each) => (each.id === event.id ? event : each)),
    };
  }

  /** Changes the weather the hazards feel: `Weather`'s, as the hour's changes (#272), and a
   * scenario's. */
  changeWeather(weather: HazardWeather): void {
    if (!HazardChance.knows(weather)) {
      throw new RangeError(`The hazards don't know the weather ${weather}`);
    }
    this.state = { ...this.loaded, weather };
  }

  get zones(): readonly HazardZone[] {
    return this.loaded.zones;
  }

  /** The training events staged on the section (#209), gone or not. */
  get events(): readonly HazardEvent[] {
    return this.loaded.events ?? [];
  }

  /** The zones going now, which haven't come down yet. */
  get warnings(): readonly Warning[] {
    return this.loaded.warnings;
  }

  /** Every zone that came down, in order: for the debrief (#46). */
  get strikes(): readonly Strike[] {
    return this.loaded.strikes;
  }

  /** The kind of hazard going over a point `along` the ground, for the page to warn whoever is
   * there, or none. */
  warningAt(along: number): HazardKind | null {
    const { zones, warnings } = this.loaded;
    const goes = (id: string): boolean => warnings.some((w) => w.zone === id);
    const going = zones.find((zone) => ObjectiveHazards.holds(zone, along) && goes(zone.id));
    const staged = this.events.find(
      (event) => ObjectiveHazards.nears(event, along) && goes(event.id),
    );
    return going?.kind ?? staged?.kind ?? null;
  }

  load(state: Json): void {
    this.state = state as unknown as HazardSave;
  }

  save(): Json {
    return this.loaded;
  }

  advance(moment: Moment): void {
    const weather = this.sky?.now ?? this.loaded.weather;
    if (weather !== this.loaded.weather) {
      this.state = { ...this.loaded, weather };
    }
    const { zones } = this.loaded;
    const { timeOfDay, secondsAStep } = this.clock;
    const { step } = moment;
    for (const zone of zones) {
      const warning = this.loaded.warnings.find((going) => going.zone === zone.id);
      if (warning !== undefined) {
        if (step >= warning.comes) {
          this.comeDown(zone, moment, timeOfDay);
        }
        continue;
      }
      if (this.under(zone).length === 0) {
        continue;
      }
      if (moment.random.chance(this.chance.within(secondsAStep, zone.kind, timeOfDay, weather))) {
        const sign = this.chance.warningSteps(zone.kind, secondsAStep);
        const fall = this.chance.fallSteps(zone.kind);
        if (sign + fall === 0) {
          this.comeDown(zone, moment, timeOfDay);
        } else {
          const going: Warning = {
            zone: zone.id,
            kind: zone.kind,
            began: step,
            ...(fall > 0 ? { breaks: step + sign } : {}),
            comes: step + sign + fall,
          };
          this.state = { ...this.loaded, warnings: [...this.loaded.warnings, going] };
        }
      }
    }
    this.stage(moment, timeOfDay);
  }

  /** The training events: each cracks once one of its trainees comes near it, and comes down when
   * its crack runs out, once. They draw nothing to go, so the zones draw as they would without
   * them. */
  private stage(moment: Moment, timeOfDay: number): void {
    const { step } = moment;
    for (const event of this.events) {
      const { warnings, strikes } = this.loaded;
      const warning = warnings.find((going) => going.zone === event.id);
      if (warning !== undefined) {
        if (step >= warning.comes) {
          this.comeDown(event, moment, timeOfDay, true);
        }
        continue;
      }
      const { trainees } = event;
      const near = this.ground.climbers.some(
        (climber) =>
          (trainees === undefined || trainees.includes(climber)) &&
          ObjectiveHazards.nears(event, this.ground.along(climber)),
      );
      if (near && !strikes.some((strike) => strike.zone === event.id)) {
        const crack = this.chance.crackSteps(this.clock.secondsAStep);
        const fall = this.chance.fallSteps(event.kind);
        const cracking: Warning = {
          zone: event.id,
          kind: event.kind,
          began: step,
          ...(fall > 0 ? { breaks: step + crack } : {}),
          comes: step + crack + fall,
        };
        this.state = { ...this.loaded, warnings: [...warnings, cracking] };
      }
    }
  }

  /** A training event that's a stretch a known hazard comes down on, or none at all. */
  private static check({ id, kind, from, to, lead }: HazardEvent): void {
    if (!ObjectiveHazards.KINDS.has(kind) || !(from >= 0 && from < to && lead >= 0)) {
      throw new RangeError(`The training event ${id} is no stretch a hazard comes down on`);
    }
  }

  /** Whether `along` is within a training event's lead of its stretch, or on it. */
  private static nears(event: HazardEvent, along: number): boolean {
    return along >= event.from - event.lead && along <= event.to + event.lead;
  }

  private static holds(zone: HazardZone, along: number): boolean {
    return along >= zone.from && along <= zone.to;
  }

  /** Who's in a zone now, in the scenario's order. */
  private under(zone: HazardZone): readonly ClimberId[] {
    return this.ground.climbers.filter((climber) =>
      ObjectiveHazards.holds(zone, this.ground.along(climber)),
    );
  }

  /** The zone comes down on whoever is in it now, and stops warning. Each it catches is killed
   * at its odds, drawn only where they aren't nought, or knocked off their feet. A training event's
   * strike says so. */
  private comeDown(zone: HazardZone, moment: Moment, timeOfDay: number, training = false): void {
    const { step, random } = moment;
    const under = this.under(zone);
    const killed: ClimberId[] = [];
    for (const climber of under) {
      const deadly = this.chance.deadly(zone.kind, this.ground.clipped(climber));
      if (deadly > 0 && random.chance(deadly)) {
        killed.push(climber);
        this.ground.kill(climber, step);
      } else {
        this.ground.knock(climber, step);
      }
    }
    const strike: Strike = {
      zone: zone.id,
      kind: zone.kind,
      step,
      timeOfDay,
      climbers: under,
      killed,
      ...(training ? { training } : {}),
    };
    const { warnings, strikes } = this.loaded;
    this.state = {
      ...this.loaded,
      warnings: warnings.filter((going) => going.zone !== zone.id),
      strikes: [...strikes, strike],
    };
  }

  private get loaded(): HazardSave {
    if (this.state === null) {
      throw new RangeError("The hazards have no zones: load a state first");
    }
    return this.state;
  }
}
