# Design notes

> Platform update (#402, #337): Godot/.NET on Windows is the supported client. Browser and mobile player clients and Pages publishing are retired; references to the original browser architecture are historical migration context. See [browser retirement inventory](browser-retirement.md).

What Alex (albalaeff) decided in chats with Claude on claude.ai, and the notes those chats wrote on four parts of the game as they were built, here so that Claude Code sessions and agents know them too. [spec.md](../spec.md) is the plan, [guidelines.md](guidelines.md) the rules for what the player sees and [conventions.md](conventions.md) those for the code; this page holds what they don't say. Moved here from the claude.ai project "Everest Game" on 21 Nov 2026.

## Decided in chat

These hold for every change:

- **Realistic and beautiful.** Everything in the game is as true to the real mountain and as beautiful as it can be, and every change is judged by both (Nov 2026). Readability stays the floor under the beauty ([guidelines.md](guidelines.md) → Principles, 2). Realism is the main requirement: every motion and number is checked against sources, and where they show life slower or harder than the game, the game goes as life does (21 Nov 2026, #256).
- **Graphics and sound by any means.** Code, images, textures, 3D models, recordings and generated assets are all open to the game, whatever makes it most real and beautiful: albalaeff gave full freedom on 28 Nov 2026, lifting the rule that everything is drawn in code. What others made keeps its licence and credit beside it.
- **The game moves to 3D, in first person** (28 Nov 2026, #311). The climb is seen through the climber's own eyes, and looking down shows their own body. The look to aim for: Death Stranding for the ground, the light and the weight of a step; Dota 2 for a picture that stays clear and runs fast on weak machines. It has to run at 60 frames a second on a laptop with no graphics card. The mechanics stay the 2D game's; the Icefall is the first level, opened with `?3d` beside the 2D game until the 3D one has caught up ([conventions/rendering-3d.md](conventions/rendering-3d.md)).
- **A climb opens in clear weather** (8 Dec 2026, #369). The player sees the mountain at its most beautiful first, to want to play on; fog, snow and storms come later in the game, never on the first day ([design/weather.md](design/weather.md)).
- **Pemba talks like a Sherpa.** The Sherpa, alone and in a room, knows everything about Everest and thinks and talks like a Sherpa, not like an AI. Written lines for now; a live voice through the Claude API later.

Planned, not built yet:

- **Alpine style.** An option to climb without the fixed ropes, so a player can take the risk and fall as a real climber would, where a rope would have held them. The game makes it tempting, as the real mountain does.
- **Your own climber.** Players will build and customise their character, face parts included: the tent's `Features` and `Appearance` (`src/page/tent/`) are made for that editor.

The rest of what was decided in chat (one hard difficulty, a tutorial for everyone, Russian and English, free online, every real accident plus made-up scenarios, open sources until experts review the game, co-op for 2–4 players with a room code) is in [spec.md](../spec.md) → Concept and requirements and → Co-op.

## Parts as built

Each page was written in chat as its part was built (16–19 Nov 2026). The merges were checked on 21 Nov; the open questions at the pages' ends weren't. The code's own rules stay in [conventions/](conventions/), and the pages link there.

| Part                                                                                 | Issues and PRs         | Page                                       |
| ------------------------------------------------------------------------------------ | ---------------------- | ------------------------------------------ |
| The main menu: Everest before dawn, with the route to the summit                     | #248, #249             | [design/main-menu.md](design/main-menu.md) |
| The climber's devices: a radio, a GPS watch, a weather meter and a satellite tracker | #260, #261, #275       | [design/devices.md](design/devices.md)     |
| The camps' tents: the way in, the inside and the person in it                        | #258 to #282           | [design/tents.md](design/tents.md)         |
| Injury and rescue                                                                    | #241 to #281, #305     | [design/rescue.md](design/rescue.md)       |
| Weather that changes, the forecast and the cold                                      | #272                   | [design/weather.md](design/weather.md)     |
| The Icefall's walls of ice: their look by day and night, and the taller steps        | #290                   | [design/ice-walls.md](design/ice-walls.md) |
| The glacier's ice under the route: its layers, its bare blue ice, a headlamp in it   | #306                   | [design/glacier-ice.md](design/glacier-ice.md) |
| The Godot game's screens: the main menu over the live Icefall, the pause, the settings | #406 | [design/godot-interface.md](design/godot-interface.md) |

A change that alters what a page says updates the page in the same PR.
