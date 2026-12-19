# The Godot game's screens

Albalaeff asked for a new interface for the Godot game, not a port of today's (#406, 13 Dec 2026): "I don't like current interface. You can completely rework it" and "You can use Godot to rework interface". This page is the look every Godot screen follows. It is built in `godot/src/Interface/`; the 2D game keeps its own look (`src/style.css`) while both games live.

## The idea

- **The mountain is the backdrop.** The main menu stands over the live 3D Icefall, the pause over the climb's last picture, held still and softened. No screen covers the mountain with a flat panel.
- **A column of words at the left**, over a shade of the night that fades out before the middle of the screen, so the mountain shows whole beside the words.
- **Few marks.** Words are the snow's white. The rope's orange marks only what's chosen. Ice blue is for the small capitals over a title, and red is for danger alone.
- **Two faces.** Jost, light and in wide-spaced capitals, for what's named: the title, a screen's name, a menu's lines. Inter, a face made for screens, for what's read: a line under another, the hints. Both have Cyrillic, so Russian looks the same as English.
- **Nothing jumps.** A line lights up over 0.16 s, a screen slides in from the left, and the night closes between the menu and the climb and opens again.

## Colours

From `godot/src/Core/Palette.cs`. `PaletteTests` checks each against the worst that can be behind it, sunlit snow: 4.5:1 for words and 3:1 for marks (WCAG 2.2).

| Name   | Value                  | For                                                                     |
| ------ | ---------------------- | ----------------------------------------------------------------------- |
| Snow   | `#f3f6fa`              | words, the chosen line's                                                |
| Mist   | Snow at 76 %           | a line not chosen, the motto                                            |
| Faint  | Snow at 70 %           | the words under a line's name, the hints                                |
| Rope   | `#ff8a3d`              | the mark beside the chosen line, the underline of the choice in force   |
| Ice    | `#a9dcff`              | the small capitals over a title                                         |
| Danger | `#ff5a4f`              | danger alone                                                            |
| Night  | `#04070e`              | the shade (86 % at the left edge, 72 % over the words) and the curtain  |
| Glass  | `rgb(7 11 20)` at 74 % | behind words in a panel; Godot's own buttons and panels                 |
| Plate  | `rgb(9 14 25)` at 86 % | behind each part of the climb's screen; in red, `rgb(96 20 16)` at 90 % |
| Sun    | `#ffd36b`              | the sun's glyph over the instruments                                    |

## Type and layout

From `godot/src/Interface/GameTheme.cs`, in pixels for a screen 1,080 pixels high. Any other screen draws them in proportion (`InterfaceScale`: to the height, or to the width on a screen narrower than 4:3), at the size they're seen, so they stay crisp.

| Look                                       | Face and weight    | Size | Letter spacing |
| ------------------------------------------ | ------------------ | ---- | -------------- |
| The game's title                           | Jost 200, capitals | 132  | 17             |
| A screen's name ("Paused")                 | Jost 300, capitals | 64   | 8              |
| A menu's line, a setting's name            | Jost 500, capitals | 30   | 4              |
| A setting's choices                        | Jost 500, capitals | 22   | 3.5            |
| The small capitals over the title (in Ice) | Jost 500, capitals | 20   | 5.5            |
| The motto                                  | Inter 400          | 24   |                |
| The words under a line's name              | Inter 400          | 18   |                |
| A hint                                     | Inter 500          | 17   |                |
| A key's name on its cap                    | Inter 600          | 14   |                |

The column's words start 140 px from the left and 236 px down, 760 px wide. A line's orange mark hangs in the 26 px margin left of the words, so the heading's words and the lines' start together. The hints stand 60 px above the bottom. The shade holds its dark over the first 820 px and is gone by 1,320 px.

## The screens

- **The main menu**, when the game starts, over the Icefall from above Base Camp at 06:24, as the climbers set off: the ice still in the blue shade, the first sun gold on the ridges and the peaks, the camera drifting slowly from one spot to another and back over 50 s (`MenuView`). It says the route, the title and the motto (`content/menu.json`, as today's menu), then Climb ("You and Pemba, your Sherpa"), Settings and Quit the game. Once a climb is under way, the first line is Go on climbing.
- **The pause**, when Esc or the gamepad's Start is pressed during the climb, or the game loses the screen to another window: Go on climbing, Settings, Go to the main menu, Quit the game. The climb's last picture is held behind it, softened, darker and cooler (`FrozenFrame`); the mountain isn't drawn while it's up, so the laptop rests.
- **The settings**, from either: the language, each named in itself (English, Русский), the screen: full screen or a window, and Graphics. A choice takes hold at once and is kept for the next game (`Settings`, in `user://settings.cfg`). Until the player picks a language, the game speaks the computer's.
- **Graphics**, from the settings (`GraphicsScreen`): the quality, High, Medium or Low, which sets every row under it at once, then each row on its own, its choices from the best down: the resolution the 3D is drawn at (100 %, 85 %, 75 %, 50 % of the screen's own pixels, the size drawn said under the heading), shadows (High, Medium, Low, Off), anti-aliasing (8×, 4×, 2×, SMAA, Off), texture filtering (16× to 2×) and detail (High, Medium, Low). Once a row is set its own way, no quality is underlined. The game starts at High: the screen's own pixels and nothing simplified, the game as it's meant to look (Albalaeff, 14 Dec 2026: "Graphics are really important", never lowered to fit a slower computer). Low is what the test laptop was tuned to (#398). A change shows at once on the mountain behind the menu (`GraphicsChoices`, `Picture`).

The game is paused while any screen is up. Nothing of the screens is drawn in the benchmark.

## Keys

- Up and down (the gamepad's D-pad or stick) move from line to line, round from the last to the first. The mouse chooses the line it's over, so the keys and the mouse never show two choices.
- Enter, Space, the gamepad's A or a click does the chosen line. Left and right change a setting.
- Esc or the gamepad's B goes back. On the pause it goes on climbing, and so does Start.
- The hints along the bottom show the keys on their caps, and the gamepad's buttons once the player uses one.

## The climb's screen

Albalaeff then asked for the same rework of everything else (13 Dec 2026): "I meant not only main menu. Also inventory, User Interface Ingame, everything". The climb's own screen is `ClimbHud`, drawn by the walk's `WalkHud`.

Albalaeff's word on the first version (13 Dec 2026): "The inteface need more contrast with the game, because game is white. Also it should be more visual, with less text. When possible use visual icon representation for something and less text. More beautiful tools icons". So every part of it stands on a dark plate, and a glyph says what a word said wherever a glyph can.

- **The mountain fills the screen.** What a climber would glance at sits at its edges, each part on its own plate (`Plate`): the night's blue at 86 %, round cornered, a hairline edge. Plain panels rather than blurred glass, since they're up the whole climb and a blur copies the screen every frame.
- **Top left, the instruments**, on one plate, each by its glyph in Ice (`icons/ui/`: a clock, a mountain, O₂) rather than a name: the mountain's clock and the altitude in Jost's light face, 40 px, each digit as wide as the next; the oxygen's flow and the bottle's meter beside them once the mask is on. Under it a small plate for the sun on the Icefall's ice: the sun's glyph in gold and when it comes ("in 2 h 10 min"); once it's there, the plate turns red with how long, and the glyph for faster beside it: keep moving.
- **Bottom left, the keys**, on a plate. The one to press now on a cap of the rope's orange, with what it does in words; the climb's keys each beside the glyph of its job (walk, faster, look, the self-check, the pack, the oxygen, the clock, the weather, the sound, the menu), with no words, up for the first 14 s and on F1, then only F1 and a keyboard's glyph.
- **Bottom middle, what Pemba says**, as a film's subtitles, on a plate as wide as his words: his name in small orange capitals, his words in Inter 26 px. The words are today's (`content/sherpa.json`) at today's moments: `SherpaVoice` (`src/Core/Voice/`) ports `sherpa-voice.ts` line for line, with the same picks by the expedition's seed, so the same climb hears the same lines (a test replays today's for eight seeds). While a sheet is open he speaks under the middle of what it leaves of the mountain, and a change of language says his line again in the new one.
- **Top right, a coach's card**, on a plate: the glyph of what it's about and its name in small capitals, what to do, its steps ticked off in Ice as they're done, the next one's key in orange. Keys in the coach's words (`{R}` in `content/coach.json`) are drawn on their caps (`CapsText`). A warning's card (hanging on the rope, a serac cracking, a gust, an injury, a partner to rescue) stands on the warning's red, its glyph and name in white.
- **A thing in the world is marked** with a thin orange ring on a dark halo and its name on a dark pill beside it, after the cap of the key to press there (an anchor, the place on the rope a carabiner goes, the edge to stand at to pull a partner out). A thing off the screen, such as the rope at the feet while the eyes look ahead, is marked at the screen's edge by an orange arrowhead pointing to it.

The coach is today's (`src/Core/Coach/`, `Coach` from `coach.ts` line for line, read from the C# core by `CoachedClimb`; `src/Coaching/ClimbCoach.cs` draws it): the tip that matters most where the player is, the tutorial's taught once and kept as learnt in the saves' folder (`coach.json`), the warnings whenever they matter. Its words are today's for a keyboard, but where the first-person game's keys differ (the walk on W, the crampon refitted by a click at the boots), which `content/hud.json` holds with what each tip is about (`coach.*`). While the body climbs for the player it says nothing of what the body does (the clips, the jumar, the changeovers, the ladders, careful steps), and learns none of it; the faces of ice are the ice tools' coach's (#456), whose card covers this one's while it's up. F stays the player's while the body climbs: the haul, first aid, a rescue line, carrying and setting a ladder back.

- No bar of health, no map: the body is told in words on the self-check, and the place by the devices, as today's game has it (spec.md → Simulation systems).

While the climb runs, the instruments read the C# core (`WalkHud`): the altitude is the climber's own on the core's altimeter, the oxygen shows once the flow is on (the bottle's pressure over a full one's, `BodyFacts`), and the sun is the hazards' warm hours on the ice (`HazardSettings().Warmth`, `Readouts.Sun`: before them, how long until they start, tomorrow's once they're over). With no climb, the altitude is read off the route by `SectionScale` over `content/route/icefall.json`'s ground.

## Sheets

A sheet opens over the right of the climb, 700 px wide, and the climb goes on beside and behind it (`Sheet`). It's dark frosted glass: the mountain behind it blurred by the screen's own mipmaps and darkened nearly to the night (90 %), a hairline of light down its edge and a soft shadow on the mountain beside it, so it stands clear of a white scene (`shaders/sheet.gdshader`). Its heading is its glyph and its name in Jost 300, 50 px; its things are chosen as a menu's lines are (a line's orange mark, a square's orange edge), and its keys stand along its foot, on a second row where one won't hold them. Esc closes it before it would pause the climb, but for the tent's, which lasts while the climber is in the tent (`Sheet.Lasting`).

- **The pack** (`PackSheet`, I), drawn, not listed: the pack's weight beside its name, the climber's in all by a climber's glyph, on a meter that turns Ice at 11 kg and orange at 15 kg of 20 (today's pack meter); each item's picture on a square (`Tile`), how many in its corner ("×2", "1.5 L"), faint if there's none; what's worn and carried besides on smaller squares under a hairline. Only the chosen thing is named, with what it's for (`content/pack.json`), under the squares. Enter (or a click) on the water or the bars drinks or eats; at a camp the camp's words stand under the title, each square's note says what its store holds, and `-` and `+` leave one there or take one, as far as the pack's most and the store allow (`Readouts.LeaveTake`, today's inventory card). On the route `-` and `+` stay the oxygen's.
- **The self-check** (`BodySheet`, Tab, the climb's check-self action), three dials (`Dial`): how much the climber has left, a bolt on a ring filled by how they feel, the word for it under (today's game says it in words, never as a number); the pulse oximeter's reading on a ring from 60 to 100 %; their fingers, a hand in their colour, the word for it under, as today's game reads it from the oximeter. Under them the pace, by how many of three marks are lit, and what they notice, each by its glyph with its name under it, the cold's injuries in red (`content/tent.json`'s symptoms).
- **The tent** (`TentSheet`, opened by `TentScreen` once the climber is sat on their mat inside, #487): the camp over the tent's name, how they feel under it, each feeling by its glyph (red for the cold's injuries), and the sleep they slept. Then three rows of squares, each with its number under it. The stores: water and the camp's gas on meters (orange under a fifth; no meter for Base Camp's endless gas, "∞"), meals, bars and oxygen, each by the gear's picture. The chores, each by its glyph with how long it takes (the night's sleep by the hour it wakes): melt snow, cook a meal, a nap, the night's sleep, the guitar (Base Camp only); one that can't begin is faint, what it lacks on a red disc in its corner; the one in hand is orange, ringed in orange round its edge as it goes, with the time it has left. And what can be done now: drink, eat a bar, the pack (the pack's sheet, the tent's coming back when it closes), the devices (taken out into the hand, #486; the sheet shut while one's out) and the way out (or T). The chosen square alone is named, with what it takes and gives as glyphs with numbers (the clock, the gas's flame, the water's drop, the kcal's bolt, what's lacking crossed out in red); under that, on a plate, the stove's warning in red while it burns, or that the night waits for the others. The clock and the height stay on the climb's own plates. `TentReadout` (in the core, tested) turns the core's tent, body and pack into all this; the sheet reads it four times a second and turns its squares into the core's actions (`TentChore`, `UseItem`, `TentDoorway`).

The gear is drawn in colour, lit from the top left, as a climber knows it (`godot/icons/*.svg`, 64 px, imported at four times their size with mipmaps): jumar, ice tool, water, energy bars, oxygen, first-aid kit, rescue kit, ice axe, crampons, harness, helmet, headlamp, the stove's gas canister and a meal's pouch. The glyphs are plain white lines, 3 px on 48, tinted where they're drawn (`godot/icons/ui/*.svg`).

Tab and I open their sheet over the climb, switch from the other, and close their own; Tab is taken before the sheet's own keys, where it would move between squares. An open sheet is read again from the core four times a second (`ClimbViews` builds its view from `Rules.Packs`, `Rules.Body` and the route's load) and drawn again only when what it says has changed, keeping the chosen square. The mouse is let go while a sheet is open, to choose with, and given back to the look when it closes. `WalkHud.OpenPack()` and `OpenBody()` open them from elsewhere (the tent's sheet). The pictures (`EVEREST_SCREENS` open=hud, hud-rope, pack, body, tent, tent-cooking, tent-lacking or tent-asleep; open=in-tent takes the climb itself into Base Camp's first tent at the check's hour) keep `InterfaceSamples`' made-up readings, to show every part (`WalkHud.Staged`).

## God mode

A tester's powers over the climb (#485, today's god mode, #245) on a sheet of its own, `GodSheet`, opened and closed with F2 (its key on the keys' plate by a spark's glyph); the mouse is let go to use it, and the climb goes on behind it. Every power is a glyph on a square (`Tile`), six to a row; the one in force is underlined in the rope's orange (`Tile.InForce`), and only the chosen thing is named, once, under them all, with a word on it: where a place is (metres along the ground, the altitude there), or why there's nothing of it to stage here, in red.

- **Immortal**, at the right of the sheet's name: an endless loop.
- **Go to**: the kinds of place as glyphs (a tent for the camps, a flag for the parts of the route, a ladder, steps of ice, a warning for the hazards, a target for the training), and under them the route's profile from Base Camp to Camp 1 (`RouteProfile`): the ground's line at its real altitude, the crevasses its dips, a tent at either end, the player a white dot under their glyph and Pemba a blue one, the places of the kind chosen as dots on the line, the chosen one in an orange ring. Left and right step from place to place, Enter goes; the mouse chooses the place nearest it, or the spot between places it's over, and a click goes there. Under it, the player's metres along the ground and altitude, and Pemba's metres.
- **Clock**: the day as a band of its sky (`DayBand`), midnight's blue, the dawn's gold, the day's pale blue, the dusk, with a white needle at the time now; left and right move an orange needle half an hour at a time, its time over it, and Enter sets the clock on to it. Beside it the **speed**, ×1, ×5 and ×20, as one, two and three chevrons.
- **Weather**: clear, cloud, snow, wind, storm, and the seed's own by a die. The sky turns to it too.
- **Stage** on the spot: a serac falling, the ladder ahead breaking, a gust, a twist, a slip, a broken leg.

The words are today's panel's (`content/god.json`), the places' names the climb's (`content/hud.json`, `place.*`). `IGodPowers` is what the sheet reads and does: `GodPowers` is the C# core's `GodMode` on the climb, `SampleGodPowers` the real route with a climb made up for pictures (`EVEREST_SCREENS` open=god). `GodRoute` (`src/Core/God`) draws the route's profile from the ground's corners and names the places.

## The debrief

The climb's end (#488), built in `godot/src/Interface/`: `Debriefing` watches the climb the C# core plays and puts the debrief up over its last picture, held still as the pause holds it, once the player comes into Camp 1 (after its banner has been read, 2.6 s), once they die and their body has come to rest (3 s at the most), and once Pemba has carried them down to Base Camp (`ClimbEnd`, today's `CampNotice`). A climb resumed dead or carried down has it again; one resumed in the camp doesn't. With it the climb is mortal: the god mode's immortality stays only when `--hour` or `--along` put the climber somewhere.

- **At the left, the column.** Where and when, each by its glyph in the small capitals over the title: the place, if the climb ended short of the camp, the altitude and the hour. The title: Camp 1, You died, Evacuated to Base Camp. The route as a strip (`RouteStrip`): its parts end to end, as long as they are on the ground, the ice's blue behind the climber, a faint line ahead, a dot of the rope's orange where they got to. The verdict as a badge (`VerdictBadge`): a round medal in the colour of how it went, ice blue for well, the sun's gold for a warning, red for danger, the glyph of what it came to in it (a tick, the rope, the sun, the serac), and its word beside it, "Lucky", "A serac". At the camp, the time the climb took, and a bar of hours (`TimeBar`) with the sources' hours the first time as a blue band and the climb's own as an orange mark. Then [Continue] (Esc too) and [Start over]; a climb that's over chooses [Start over] first.
- **At the right, on a dark plate.** The expert's review: the verdict in words with what would have prevented it, today's debrief (`ClimbDebrief`, ported with its tests), beside a stripe of its colour. Then what happened, as tiles: each line's glyph in the colour of how it went, its number or its hour in Jost's light face, and its label under it in Inter: out of the Icefall, unclipped, unclipped where a slip was a fall, the rope's catches, falls with no rope, under the seracs and standing still there, what came down near, the injuries, the frostbite (the face's and the hand's glyphs), the training events, and the gear check as the gear's own pictures with a tick or a cross. Last, at the camps, Pemba's words, by his name in orange.
- **A place reached** (`PlaceBanner`, `PlaceWatch`): over the climb, top middle, on a plate for 4.5 s: small capitals saying where it is (the Khumbu Icefall, out of the Icefall, the Western Cwm, the route), the place's name in Jost 200 capitals (the camps' names from `content/camps.json`, the parts as the devices name them in `content/devices.json`), the route's strip, and the altitude. The place a climb starts or resumes at, and then each place reached for the first time; never one already named.
- The words are today's `content/debrief.json` and `camps.json`, with the verdicts' words, the plate's headings and the band's in `content/screens.json`. The glyphs added for it: unclipped, fall, injury, seracs (the towers), stopped, debris, crossing (a ladder over a crevasse), avalanche, crevasse, expert (a shield); a serac falling is the god sheet's, the tick Base Camp's.
- `EVEREST_SCREENS` open=debrief (a late arrival), debrief-clean, debrief-died (a serac in the Football Field), debrief-evacuated, banner, banner-camp draw them with climbs made up (`DebriefSamples`).

## Every screen, as it will be

The rest of today's interface (`src/page`, `src/interface`, `reference/browser.html`) gets the same look, each from today's words in `content/`:

- **The devices** (radio, GPS watch, weather meter, satellite tracker): not a screen but the real things (Albalaeff, 13 Dec 2026: "Not screens, the devices should be real!", #486): each modelled in 3D to the millimetre, taken out into the gloved right hand and held up in front of the eyes, the watch read on the raised left forearm, the radio brought to the mouth; its own screen lit and live on its glass, as the real one's LCD (the radio's channel, the watch's pages, the meter's segment number, the tracker's menu and forecast), its buttons caps that go in under the thumb. G takes one out or the next, Q the radio, Esc puts it away. Only what a real one can't show goes on a plate at the left: the radio's words heard, as subtitles, with its ready phrases (arrows to pick, Enter to talk), and the meter's wind name and frostbite risk, red once bare skin can freeze.
- **Before the climb, at Base Camp**: built (#489), see below.
- **The debrief**, at Camp 1 or when the climb ends: over the climb's last picture, held, the verdict, the time it took, what happened, Pemba's words and the expert's review; Continue or Start over. Built: The debrief, above.
- **Injury and rescue**: the coach's card in red for what to do now (built, The climb's screen above), and the casualty's state on the self-check.
- **A place reached** (the Football Field, Camp 1): its name across the top for a moment, small capitals over it, the altitude under it. Built: The debrief, above.
- **God mode**: a sheet of its own (below, built in #485).

## Before the climb

Climb on the main menu, when no climb is under way, or New climb beside Go on climbing when one is, leads through three screens at Base Camp before the climb (#489), over the mountain at dawn as the main menu stands, the choices in the column at the left over the night's shade and, at the right on a dark plate (`Plate`), what the chosen thing means (`BaseCampScreen`). At the top, the three steps by their glyphs, a climber, a pack and a tick, the one the player is on in the rope's orange and the ones done in Ice; Base Camp's name in small capitals and the screen's own in Jost 300, 50 px. Esc goes back a step; Set off closes the night on the screens and opens it on the new climb (`Climb.Begin`), saved at once with the choices (`ClimbChoices`, `user://saves/choices.json`), which the next new climb opens on. Until then the climb waits at Base Camp, its clock still (`Climb.Build(..., awaitBegin)`, unless `--along` or `--hour` puts it somewhere).

- **Your climber** (`ClimberScreen`): who's climbing, each question a line with its glyph: the age, the height and the weight as numbers between two arrows, ‹ 175 cm ›, stepped by left and right, held to run on, or the mouse's wheel; the sex as a word; the training as bars and the mountain experience as peaks, rising, as many lit as the answer is high, what the answer means in words under the question (`LevelMarks`); the illnesses had up high and the conditions doctors ask about as glyphs on squares, ticked by Enter or a click, the one under the cursor named beside them (`ToggleRow`). The plate says what the guide says of the answers (`GuideAdvice`), each line by its glyph: fitness a bolt, age an hourglass, the ladders a carabiner, the peak asked for a mountain, each illness and condition its own, the cautions in orange (`GuideGlyphs`). It opens on the last climb's answers, or the typical client's.
- **Your pack** (`BaseCampPackScreen`): each thing drawn as many times as a climber carries it, the ones packed bright and the ones left in the tent faint, how many at the right between two arrows (`PackLine`); the pack's weight at the right of the screen's name and the load in all on today's meter under it; what's worn anyway, small, under them. The plate shows the chosen thing's picture large, its name, what it weighs as packed and what it's for. It opens on the last climb's pack, or the route's.
- **Gear check** (`GearCheckScreen`): the crampons, the headlamp and the water, each by its picture with what's checked and a box at the right that turns the rope's orange with a tick (`CheckLine`); nothing ticked to begin with. The plate shows the chosen check's picture and why it matters. Small at the foot: a game model, not instructions for the route.

The words are today's (`content/climber.json`, `pack.json`, `gear.json`) and the screens' own (`content/screens.json`); the rules the C# core's (`Questionnaire`, `GuideAdvice`, `PackFacts`); the choices kept as they're made in `godot/src/Core/BaseCamp/` (`BaseCampFlow`). `EVEREST_SCREENS` open=climber, base-pack or gear-check shows them with made-up answers (`BaseCampSamples`).

## Building a screen

A new screen derives from `Screen`: `Build()` fills its column with `Group`, `Text`, `Gap` and `Item` (or a `ChoiceRow`), in the theme's looks; `Back()` is what Esc does; `Hints()` lists its hints. `Screens.Push` puts it up over the one up now, and `Pop` takes it down. The words go in `content/screens.json`, in English and Russian, with the same names in both (`TextFileTests` checks it).

A sheet derives from `Sheet`: `Glyph`, `Title`, and if it needs them `Eyebrow` and `Lead` head it, `Aside()` and `UnderTitle()` stand beside and under its name, `Build(column)` fills it with `Section`, `Gap`, `Indented` and lines, and `Hints()` lists its keys. `ClimbHud.Show` opens it, `Close` closes it. Keys go on caps with `KeyCaps`, meters are `Gauge` and `Dial`, things to choose in a grid `Tile` (used with Enter or a click, `Pressed`; the one in force underlined, `InForce`), the gear's pictures and the glyphs `Icons`, a part of the climb's screen goes on a `Plate`, and a unit stands on its number's baseline with `Baseline.Unit`. The climb's words go in `content/hud.json`.

## Still to come

- Sounds for moving between lines and doing one (with the recorded sound, #404).
