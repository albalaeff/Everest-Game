import icefall from "../../../content/route/icefall.json";
import { SlopePhysics } from "../../physics";
import { Expedition, MountainClock } from "../../simulation";
import type {
  ClimberId,
  GameAction,
  LoggedStep,
  RandomState,
  Rule,
  RuleStates,
  Scenario,
} from "../../simulation";
import type { KnowledgeBase } from "../knowledge-base";
import { Mountain } from "../mountain";
import type { ExpeditionRules } from "../mountain";
import { Section } from "../section";
import { Crossing } from "./crossing";
import { ReplayDigest } from "./replay-digest";

/** Each rule's own digest is kept every this many steps. */
export const RULES_EVERY = 50;

/** The state a step leaves, as a replay's digests take it: the generator's and each rule's. */
export interface ReplayState {
  readonly random: RandomState;
  readonly rules: RuleStates;
}

/**
 * An expedition today's game played and wrote down for the Godot game to play the same (#399):
 * its scenario, the rules it ran, in order, what the players did on each step, and the digest
 * of the state after every step (`ReplayDigest`), with each rule's own every `RULES_EVERY` steps
 * to tell which went its own way first, and the whole state at one step, to resume from.
 */
export interface Replay {
  readonly name: string;
  readonly about: string;
  readonly ruleNames: readonly string[];
  readonly scenario: Scenario;
  /** How many steps it played. */
  readonly steps: number;
  readonly actions: readonly LoggedStep[];
  /** Eight hex digits for each step: the n-th are the state's digest once n steps were played. */
  readonly digests: string;
  /** Each rule's state's digest, eight hex digits for every `RULES_EVERY` steps played. */
  readonly ruleDigests: Readonly<Record<string, string>>;
  readonly checkpoint: ReplayState & { readonly step: number };
}

/** An expedition set up to be played: fresh rules on the mountain, the scenario, and the player,
 * which plays one step of the expedition each time it's called and says that it did, or says the
 * expedition is over. */
export interface Setting {
  readonly rules: readonly Rule[];
  readonly scenario: Scenario;
  readonly player: (expedition: Expedition) => () => boolean;
}

/** How a replay is recorded: its name, what it is, the most steps it plays, the step its
 * checkpoint is kept at, and its setting. */
export interface Recording {
  readonly name: string;
  readonly about: string;
  readonly most: number;
  readonly checkpoint: number;
  set(mountain: Mountain): Setting;
}

/** The state `expedition` is in. */
function stateOf(expedition: Expedition): ReplayState {
  const { random, rules } = expedition.save();
  return { random, rules };
}

/** Plays `recording` on the knowledge base's rules, and writes it down. */
export function record(recording: Recording, knowledge: KnowledgeBase): Replay {
  const { rules, scenario, player } = recording.set(new Mountain(knowledge));
  const expedition = Expedition.start(scenario, rules);
  const step = player(expedition);
  const digests: string[] = [];
  const ruleDigests = new Map(rules.map((rule) => [rule.name, [] as string[]] as const));
  let checkpoint: Replay["checkpoint"] | null = null;
  while (expedition.step < recording.most && step()) {
    const state = stateOf(expedition);
    digests.push(ReplayDigest.of(state));
    if (expedition.step % RULES_EVERY === 0) {
      for (const rule of rules) {
        ruleDigests.get(rule.name)?.push(ReplayDigest.of(state.rules[rule.name]));
      }
    }
    if (expedition.step === recording.checkpoint) {
      // As a file holds it: what a rule saves may be its own state, which goes on changing.
      checkpoint = JSON.parse(
        JSON.stringify({ step: expedition.step, ...state }),
      ) as Replay["checkpoint"];
    }
  }
  if (checkpoint === null) {
    throw new RangeError(`${recording.name} ended before its checkpoint, at ${expedition.step}`);
  }
  return {
    name: recording.name,
    about: recording.about,
    ruleNames: rules.map((rule) => rule.name),
    scenario,
    steps: expedition.step,
    actions: expedition.save().actions,
    digests: digests.join(""),
    ruleDigests: Object.fromEntries([...ruleDigests].map(([name, all]) => [name, all.join("")])),
    checkpoint,
  };
}

/** Plays `replay` again on the knowledge base's rules, from its scenario and what its players
 * did, checking its digest every `every` steps and at its last: what isn't as recorded, or null
 * where everything is. */
export function divergence(
  replay: Replay,
  recording: Recording,
  knowledge: KnowledgeBase,
  every: number,
): string | null {
  const { rules } = recording.set(new Mountain(knowledge));
  const names = rules.map((rule) => rule.name);
  if (names.join() !== replay.ruleNames.join()) {
    return `The rules are ${names.join(", ")}, not ${replay.ruleNames.join(", ")}`;
  }
  const expedition = Expedition.start(replay.scenario, rules);
  const logged = new Map(replay.actions.map(({ step, actions }) => [step, actions] as const));
  while (expedition.step < replay.steps) {
    expedition.advance(logged.get(expedition.step) ?? []);
    const { step } = expedition;
    if (step % every === 0 || step === replay.steps) {
      const recorded = replay.digests.slice((step - 1) * 8, step * 8);
      if (ReplayDigest.of(stateOf(expedition)) !== recorded) {
        return `The state after ${step} steps isn't the one recorded`;
      }
    }
  }
  return null;
}

/** A careful player crossing the Icefall `way` from `scenario` (`Crossing`), until they're as far
 * along as `until` says. */
const crossing =
  (
    way: "up" | "down",
    scenario: (mountain: Mountain) => Scenario,
    until: (mountain: Mountain) => number,
  ) =>
  (mountain: Mountain): Setting => {
    const rules = mountain.rules();
    return {
      rules: rules.all,
      scenario: scenario(mountain),
      player: (expedition) => {
        const walker = new Crossing(expedition, rules.physics, Section.PLAYER, way);
        const end = until(mountain);
        return () => {
          const along = rules.physics.along(Section.PLAYER);
          if (way === "up" ? along >= end : along <= end) {
            return false;
          }
          walker.step();
          return true;
        };
      },
    };
  };

/** `scenario` with the mountain's clock set going at `time` on the route's day. */
const startingAt = (scenario: Scenario, time: string): Scenario => ({
  ...scenario,
  start: {
    ...scenario.start,
    [MountainClock.NAME]: MountainClock.start({ date: icefall.date, time }),
  },
});

/** Where the way up arrives, at Camp 1. */
const campOne = (mountain: Mountain): number => mountain.route.destination.from;

/** Where the player sets off up the Icefall. */
const setOff = (mountain: Mountain): number =>
  mountain.route.layout.climbers.find(({ id }) => id === Section.PLAYER)?.along ?? 0;

/** The player and Pemba at Camp 1, where the way up arrives, to go down. */
const atCampOne = (mountain: Mountain, scenario: Scenario): Scenario => {
  const { layout } = mountain.route;
  const climbers = layout.climbers
    .filter(({ id }) => scenario.climbers.includes(id))
    .map((climber, index) => ({ ...climber, along: campOne(mountain) + index }));
  return {
    ...scenario,
    start: { ...scenario.start, [SlopePhysics.NAME]: SlopePhysics.start({ ...layout, climbers }) },
  };
};

/** A climber's action of each kind the script below takes. */
const actions = (id: ClimberId) => ({
  device: (device: "radio" | "tracker" | "none"): GameAction => ({
    kind: "device",
    climber: id,
    device,
  }),
  tracker: (what: "track" | "check-in" | "weather"): GameAction => ({
    kind: "tracker",
    climber: id,
    do: what,
  }),
  walk: (direction: "left" | "right" | "stop"): GameAction => ({
    kind: "walk",
    climber: id,
    direction,
  }),
  across: (share: number, to: number): GameAction => ({ kind: "across", climber: id, share, to }),
  pack: (item: "oxygen" | "first-aid", change: "take" | "leave"): GameAction => ({
    kind: "pack",
    climber: id,
    item,
    change,
  }),
  oxygen: (change: "up" | "down"): GameAction => ({ kind: "oxygen", climber: id, change }),
  tent: (go: "in" | "out"): GameAction => ({ kind: "tent", climber: id, go }),
  chore: (chore: "melt" | "cook" | "guitar" | "sleep" | "stop"): GameAction => ({
    kind: "chore",
    climber: id,
    chore,
  }),
});

/** Nothing done for `steps` steps. */
function* waiting(steps: number): Generator<readonly GameAction[], void, undefined> {
  for (let step = 0; step < steps; step += 1) {
    yield [];
  }
}

/**
 * A day at Base Camp, as a player might spend it: the radio out and a call, the tracker tracking,
 * a check-in and a forecast asked for (#260, #271, #272); a drink, a bar, a look at themselves and
 * the rest step; a bottle of oxygen from the store, the flow up and down again, the first-aid kit
 * left behind; a turn toward the viewer and a walk across the glacier and back (#338); then in
 * at the nearest tent's door, snow melted, a meal cooked, the guitar played, the night slept
 * through to the alarm (#258), and out again and off up the route.
 */
function* aDayAtBaseCamp(
  rules: ExpeditionRules,
): Generator<readonly GameAction[], void, undefined> {
  const me = actions(Section.PLAYER);
  yield [];
  yield [me.device("radio")];
  yield* waiting(20);
  yield [{ kind: "radio", climber: Section.PLAYER, channel: "base-camp", phrase: "radio-check" }];
  yield* waiting(20);
  yield [me.device("tracker")];
  yield* waiting(20);
  yield [me.tracker("track")];
  yield* waiting(10);
  yield [me.tracker("check-in")];
  yield* waiting(10);
  yield [me.tracker("weather")];
  yield* waiting(100);
  yield [me.device("none")];
  yield* waiting(20);
  yield [{ kind: "use", climber: Section.PLAYER, item: "water" }];
  yield [{ kind: "use", climber: Section.PLAYER, item: "food" }];
  yield [{ kind: "check-self", climber: Section.PLAYER }];
  yield [{ kind: "pace", climber: Section.PLAYER, pace: "rest-step" }];
  yield [me.pack("oxygen", "take")];
  yield [me.oxygen("up")];
  yield* waiting(100);
  yield [me.oxygen("down")];
  yield [me.pack("first-aid", "leave")];
  yield [{ kind: "turn", climber: Section.PLAYER, toward: "viewer" }];
  yield* waiting(5);
  yield [me.across(0.5, 3)];
  yield* waiting(60);
  yield [me.across(-0.5, 0)];
  yield* waiting(60);
  yield [me.across(0, 0)];
  yield* waiting(10);
  yield [me.walk("left")];
  for (let step = 0; rules.tents.door(Section.PLAYER) === null && step < 400; step += 1) {
    yield [];
  }
  yield [me.walk("stop"), me.tent("in")];
  yield [me.chore("melt")];
  yield* waiting(250);
  yield [me.chore("cook")];
  yield* waiting(300);
  yield [me.chore("guitar")];
  yield* waiting(50);
  yield [me.chore("stop")];
  yield [me.chore("sleep")];
  yield* waiting(20);
  yield [me.tent("out")];
  yield* waiting(20);
  yield [{ kind: "pace", climber: Section.PLAYER, pace: "steady" }, me.walk("right")];
  yield* waiting(300);
  yield [me.walk("stop")];
  yield* waiting(20);
}

/** The replays the Godot game plays the same (#399): files of `godot/core-tests/Replays/`. */
export const RECORDINGS: readonly Recording[] = [
  {
    name: "clock",
    about:
      "The mountain's clock alone for 240 steps, at the knowledge base's compression: the replays' own check.",
    most: 240,
    checkpoint: 120,
    set: (mountain) => {
      const { clock } = mountain.rules();
      return {
        rules: [clock],
        scenario: {
          seed: 1,
          climbers: [Section.PLAYER],
          start: {
            [MountainClock.NAME]: MountainClock.start({ date: icefall.date, time: "04:00" }),
          },
        },
        player: (expedition) => () => {
          expedition.advance();
          return true;
        },
      };
    },
  },
  {
    name: "icefall-up",
    about:
      "The player and Pemba up the Icefall from Base Camp to Camp 1, a careful player's crossing (Crossing), on seed 7, its weather drawn and its training staged.",
    most: 8000,
    checkpoint: 2000,
    set: crossing(
      "up",
      (mountain) => mountain.scenario(7, undefined, undefined, true, undefined, true, "drawn"),
      campOne,
    ),
  },
  {
    name: "icefall-up-storm-night",
    about:
      "The player and Pemba setting off up the Icefall at nine at night in a storm, on seed 3, by headlamp, for 3,000 steps or to Camp 1.",
    most: 3000,
    checkpoint: 1500,
    set: crossing(
      "up",
      (mountain) =>
        startingAt(
          mountain.scenario(3, undefined, undefined, false, undefined, true, "storm"),
          "21:00",
        ),
      campOne,
    ),
  },
  {
    name: "icefall-down",
    about:
      "The player and Pemba down the Icefall from Camp 1 to where the way up sets off, a careful player's crossing, on seed 5, its weather drawn.",
    most: 8000,
    checkpoint: 2500,
    set: crossing(
      "down",
      (mountain) =>
        atCampOne(
          mountain,
          mountain.scenario(5, undefined, undefined, false, undefined, true, "drawn"),
        ),
      setOff,
    ),
  },
  {
    name: "base-camp-day",
    about:
      "A day at Base Camp on seed 11: the radio, the tracker, a drink, a bar, oxygen from the store, a walk across the glacier, then the tent, snow melted, a meal, the guitar, the night slept through, and off up the route.",
    most: 4000,
    checkpoint: 400,
    set: (mountain) => {
      const rules = mountain.rules();
      return {
        rules: rules.all,
        scenario: mountain.scenario(11, undefined, undefined, true, undefined, true, "drawn"),
        player: (expedition) => {
          const script = aDayAtBaseCamp(rules);
          return () => {
            const next = script.next();
            if (next.done === true) {
              return false;
            }
            expedition.advance(next.value);
            return true;
          };
        },
      };
    },
  },
];
