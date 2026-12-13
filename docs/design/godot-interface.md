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

| Name   | Value                  | For                                                                    |
| ------ | ---------------------- | ---------------------------------------------------------------------- |
| Snow   | `#f3f6fa`              | words, the chosen line's                                               |
| Mist   | Snow at 76 %           | a line not chosen, the motto                                           |
| Faint  | Snow at 70 %           | the words under a line's name, the hints                               |
| Rope   | `#ff8a3d`              | the mark beside the chosen line, the underline of the choice in force  |
| Ice    | `#a9dcff`              | the small capitals over a title                                        |
| Danger | `#ff5a4f`              | danger alone                                                           |
| Night  | `#04070e`              | the shade (86 % at the left edge, 72 % over the words) and the curtain |
| Glass  | `rgb(7 11 20)` at 74 % | behind words in a panel; Godot's own buttons and panels                |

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
- **The settings**, from either: the language, each named in itself (English, Русский), and the screen: full screen or a window. A choice takes hold at once and is kept for the next game (`Settings`, in `user://settings.cfg`). Until the player picks a language, the game speaks the computer's.

The game is paused while any screen is up. Nothing of the screens is drawn in the benchmark.

## Keys

- Up and down (the gamepad's D-pad or stick) move from line to line, round from the last to the first. The mouse chooses the line it's over, so the keys and the mouse never show two choices.
- Enter, Space, the gamepad's A or a click does the chosen line. Left and right change a setting.
- Esc or the gamepad's B goes back. On the pause it goes on climbing, and so does Start.
- The hints along the bottom show the keys on their caps, and the gamepad's buttons once the player uses one.

## Building a screen

A new screen derives from `Screen`: `Build()` fills its column with `Group`, `Text`, `Gap` and `Item` (or a `ChoiceRow`), in the theme's looks; `Back()` is what Esc does; `Hints()` lists its hints. `Screens.Push` puts it up over the one up now, and `Pop` takes it down. The words go in `content/screens.json`, in English and Russian, with the same names in both (`TextFileTests` checks it).

## Still to come

- Sounds for moving between lines and doing one (with the recorded sound, #404).
- The picture's settings (shadows, smoothing, detail) in the settings, once the speed-up (#398) has settled them.
