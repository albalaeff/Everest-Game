# The core in C# (#399)

The game's rules without any drawing, ported from today's TypeScript game so the Godot game plays
the same expeditions: `src/simulation` is `Simulation/` (the body in `Simulation/Body/`),
`src/physics` is `Physics/`, `src/agents` is `Agents/`, `src/content` is `Content/`, and
`src/saves` is `Saves/`. It's a plain .NET 10 library with no Godot in it, so the compiler keeps the
rules engine-free; the Godot project (`../Everest.csproj`) references it. Its tests are
`../core-tests/`: from `godot/`, `dotnet test core-tests` runs them, and
`dotnet test core-tests --filter "FullyQualifiedName~Weather"` a part. `.gdignore` keeps both
folders out of Godot's editor.

The knowledge base, the route and the texts are read where they are: every `content/**/*.json` is
built into the library from the repository's `content/` (`Everest.Core.csproj`), never copied, and
`Content/ContentFiles.cs` reads them back: `ContentFiles.Json("facts/body.json")`.

Stage 1 moves in pieces, each an issue under #399 with its own thread; this file is what they all
follow. Today's docs say what each part does (`docs/conventions/simulation-core.md`,
`slope-physics.md`, `agents.md`, `body.md`, `knowledge-base.md`): they hold for the C# too.

## Names and files

- One C# file for each TypeScript file, named after its class (`objective-hazards.ts` is
  `ObjectiveHazards.cs`), in its module's folder. The namespaces are `Everest.Simulation` (the body
  too), `Everest.Physics`, `Everest.Agents`, `Everest.Content` and `Everest.Saves`.
- The types one piece hands another, which the groundwork ported ahead so the pieces build at the
  same time, are in `<Class>.Types.cs` beside where the class goes: the piece that ports the class
  adds to them as it needs.
- The same names in PascalCase: `advance` is `Advance`, `secondsAStep` `SecondsAStep`. A TypeScript
  interface a class is handed (`Harness`) is a C# interface (`IHarness`); a readonly shape of data
  (`ClimberView`, `Fall`) is a `sealed record`; a union of strings is an enum, which the JSON writes
  in kebab-case (`PackItem.IceTool` is `"ice-tool"`), and a constant list of them (`PACK_ITEMS`) a
  static array in the same order. A union with a `kind` is an abstract record with one record for
  each kind (`GameAction`).
- A rule's `static readonly NAME` is `public const string RuleName` beside its `Name`, and its
  static `start(...)`, the state a scenario starts it in, is `StartState(...)`. A rule whose
  TypeScript `advance()` takes no moment has `Advance()` and `void IRule.Advance(Moment moment) => Advance();`.
- Where C# refuses the TypeScript name (a member named as its type: `Pace.pace`, `Tool.tool`), the
  C# name differs and `[JsonPropertyName]` keeps the JSON's.
- The comments are today's, as `///` summaries in the same plain words, with their issue numbers.
- `RangeError` is `ArgumentException`, with the same message; any other `Error` is
  `InvalidOperationException`.

## What the pieces meet each other by

The groundwork ported ahead the types one piece hands another, so every piece builds on `main`
without waiting for the others. Each is where the TypeScript keeps it, in the `<Class>.Types.cs`
of the class that comes later; the piece that ports the class adds the rest there.

| Types | File | Given by | Read by |
|---|---|---|---|
| `ISky`, `SkyTurn` | `Simulation/Weather.Types.cs` | `Weather` | the hazards, the jolts |
| `ITurningSky`, with `SnowSoftness` | `Simulation/SnowSoftness.cs` | `Weather` | the slope physics |
| `IOutdoors`, `ILegs`, `Whereabouts` | `Simulation/Body/Body.Types.cs` | `Weather`; `SlopePhysics`, `Lamplight` | `Body` |
| `HazardKind`, `HazardWeather`, `HazardOdds`, `HazardSettings`, `IHazardGround` | `Simulation/ObjectiveHazards.Types.cs` | `SlopePhysics` (the ground) | `HazardChance`, the hazards |
| `IJoltGround` | `Simulation/Jolts.Types.cs` | `SlopePhysics` | `Jolts` |
| `IShoulders`, `IHarness`, `IBottles`, `KitsUsed` | `Simulation/Packs.Types.cs` | `Body`; `SlopePhysics`; `OxygenSystem` | `Packs` |
| `ICampground`, `IFlasks`, `ISleeper` | `Simulation/Tents.Types.cs` | `SlopePhysics`; `Packs`; `Body` | `Tents` |
| `IDeviceGround` | `Simulation/Devices.Types.cs` | `SlopePhysics` | `Devices` |
| `DayWarmth`, `HazardChance`, `WindChill` | `Simulation/` | | the weather, the hazards, the jolts, the body |
| `KnowledgeBase`, `KnowledgeFiles` | `Content/` | | every `…Facts`, `Mountain` |

- TypeScript hands a class what it needs by its shape, and anything with those members fits; C#
  wants the class to say so: `Body : IRule, IShoulders, ISleeper`, as the table has it. Where
  TypeScript's `climber(id)` hands back a slice of a richer view (`{ falling, dead }` of the
  physics' `ClimberView`), the slice is a record of its own (`HarnessClimber`), which the class
  gives explicitly:
  `HarnessClimber IHarness.Climber(string id) { var view = Climber(id); return new(view.Falling, view.Dead); }`.
- A method a TypeScript interface leaves optional (`perish?`) has a default that does nothing; a
  field it leaves optional (`sheltered?`) defaults to false.
- The unions of words an action already names are the action's enums, in `GameAction.cs`:
  `Pace["pace"]` is `Gait`, `Walk["direction"]` is `Direction`, a radio call's channel is
  `RadioChannel`, `Tool["tool"]` is `ToolKind`, `PackItem` is `PackItem`, a tent's `Chore` is
  `Chore` but for its `Stop` (the action's own), and the devices' `DeviceKind` is `HandDevice` but
  for its `None`.
- A `Record<Kind, X>` handed in as numbers (`HazardSettings.Kinds`, `WindChillNumbers.Risks`) is an
  `IReadOnlyDictionary<Kind, X>` with every kind in it.

## The same numbers

A seed plays out to the last digit as it does today (docs/conventions/simulation-core.md → The same
result everywhere): C# rounds + − × ÷ and √ of `double`s exactly as JavaScript does, and these keep
the rest the same.

- `double` for every TypeScript `number`, but a count or an index that's only ever whole (`int`).
  Never let C# divide two `int`s where TypeScript divides numbers: `steps / 20` is `steps / 20.0`.
- `Math.round` is `JsMath.Round` (a half goes up; C#'s goes to the even), `Math.sign` is
  `JsMath.Sign`, `x | 0` and `x >>> 0` are `JsMath.ToInt32` and `ToUint32`, and `Math.imul` is
  `unchecked(a * b)` on `int`s. `Math.floor`, `ceil`, `trunc`, `abs`, `sqrt`, `min` and `max` are
  `Math.Floor`, `Ceiling`, `Truncate`, `Abs`, `Sqrt`, `Min` and `Max`. `Math.min(...xs)` of nothing
  is +∞ in JavaScript, where LINQ's `Min` throws: check for none. No `Math.Pow`, `Exp`, `Log` or
  trigonometry, as today: the purity tests refuse them (`ModuleCode`).
- JavaScript's sort is stable, so the C# sorts with `OrderBy` and `ThenBy`, never `List.Sort` or
  `Array.Sort`: `(a, b) => a.x - b.x` is `OrderBy(a => a.X)`.
- A JavaScript `Map` or `Set` goes through its keys in the order they came, and a key deleted and
  set again goes last: where the TypeScript goes through one, the C# uses
  `OrderedDictionary<TKey, TValue>`, and `Dictionary` or `HashSet` only to look things up. Where
  TypeScript goes through an object's keys (`Record<PackItem, number>`), the C# goes through the
  TypeScript's own list of them.
- Chance comes from `moment.Random` alone, drawn in the same order as the TypeScript draws.
- Text compares with `StringComparer.Ordinal`, and a number becomes text with
  `CultureInfo.InvariantCulture`.

## Saves

- A rule's `Save()` gives a `JsonElement` of the same shape as today's save of that rule, and its
  `Load` reads today's, both through `JsonState`: names in camelCase, enums in kebab-case, a `null`
  left out as TypeScript leaves out what's `undefined`. A field TypeScript writes as `null` has
  `[JsonIgnore(Condition = JsonIgnoreCondition.Never)]`; an optional one (`impact?: number`) is
  nullable. Private `…Save` records hold the shapes. So a save from either game loads in the other.
- The fields today's saves write as `null`, as the replays' climbs met them, every one a
  `[JsonIgnore(Condition = JsonIgnoreCondition.Never)]` here: `weather` `held`; `tents`
  `camps[].gas`, `camps[].meals`, `inside[].slept`, `inside[].task`; `slope-physics`
  `climbers[].falling` (and its `from.ladder`), `first`, `second`, `onLadder`; `logbook`
  `pages[].arrived`, `pages[].died`; `devices` `hands.<climber>.device`, `.was`,
  `trackers[].incoming`, `last`, `lastAt`; `sherpa` `client`, `ladder`, `rescue`, `rest` (and its
  `until`), `stillSince`, `footwork.beforeSlip`, `face`, `feetBefore`, `freedAt`, `pickedAt`, `way`.
  No save holds an infinity or a NaN, which JSON can't.
- `Expedition.Save()` and `ExpeditionSave` are today's; `Saves/FileStore` keeps the solo climb in a
  file, where the browser has IndexedDB.

## Tests

- One test class for each TypeScript test file, more where it nests `describe`s, in
  `core-tests/<Module>/` (`expedition.test.ts` is `ExpeditionTests.cs`), in the namespace
  `Everest.<Module>.Tests`; each `it` a `[Fact]` (an `it.each` a `[Theory]`) named after its
  sentence in PascalCase. The same seeds, numbers and checks: `toBeCloseTo` is `Expect.Close`,
  `toEqual` of plain data is `Expect.SameJson` (or `Assert.Equal` of records), `toThrow(text)` is
  `Expect.Throws<ArgumentException>(…, text)`.
- The stand-ins of a TypeScript `testing/` folder go to `core-tests/<Module>/Testing/`, in
  `Everest.<Module>.Testing`: they're no game code.
- Each module has its purity test, as today: `new ModuleCode("Physics")`, its code checked for what
  the step may not use, and for using a module above it.

## The mountain

The join (#399) puts the pieces together as today's `section.ts` and `mountain.ts` do:
`Content/Section.cs` reads the route's file (`content/route/icefall.json`) and builds a
scenario's start, and `Content/Mountain.cs` adds the knowledge base's numbers and makes the rules,
in today's order (`ExpeditionRules.All`).

- Today's `HazardWeather | "drawn"`, the weather a scenario starts in, is `ClimbWeather`.
- The route file's hazards and jolts stay words as read (`ZoneData`), and become the rules' kinds
  when `Section.Hazards` and `Section.Jolts` are read: a kind the rules don't know throws at
  `Scenario()`, with today's message, as it does today.
- `Simulation` may not implement a `Physics` interface (the purity tests), so `Mountain` hands the
  snow's softness to the physics in a `Physics.ISoftness` of its own.
- `core-tests/Content/Testing/Crossing.cs` is today's `crossing.ts`: a careful player walked over
  the section in tests.

## Replays

Today's game records whole expeditions for this one to play the same (`godot-replays.test.ts`,
`src/content/testing/replays.ts`): a careful player up the Icefall from Base Camp to Camp 1, up in
a storm at night, down from Camp 1, a day and a night at Base Camp, and the clock alone. Each file
of `core-tests/Replays/` holds the scenario, the rules it ran in order, what the players did on
each step, the digest of the state (the generator's and every rule's save) after every step, each
rule's own digest every 50 steps, and the whole state at one step, to resume from.

- `Replay.Read(name).Divergence(rules)` plays one on the C# rules, fresh, and says the first step
  whose state isn't the recorded one, and which rules differ at the next 50, or null where
  everything is the same; `fromCheckpoint: true` starts from the saved state instead, read from
  today's JSON. `new Mountain(knowledge).Rules().All` plays every climb, fresh and from its
  checkpoint (`ExpeditionReplayTests`); the clock's plays alone (`ClockReplayTests`).
- `RuleDivergence(rules)` plays some rules alone and holds each to its own digests every 50 steps:
  for one that draws on no chance but its own and reads nothing but the clock, as the weather,
  which plays alone as it did in the whole climb:
  `Replay.Read("icefall-up").RuleDivergence([clock, weather])`.
- The digest (`ReplayDigest`, the same in both games) is taken of the saves, so a save of another
  shape fails as much as a step that works out otherwise: a field TypeScript writes as `null` is
  `null` here too, one it leaves out is left out here.
- `godot-replays.test.ts` plays them again in today's game on every run of its tests: when its
  rules change on purpose, `UPDATE_REPLAYS=1 npx vitest run src/content/godot-replays.test.ts`
  records them afresh, and the C# follows until it plays them the same again.
