# The climbers' gear

`gear.bin` is made from five models on [Sketchfab](https://sketchfab.com/), each released under
[Creative Commons Attribution 4.0](https://creativecommons.org/licenses/by/4.0/) (CC BY 4.0) by
its author:

| Piece        | Model                                                                                                                                     | Author                                                 |
| ------------ | ----------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------ |
| The helmet   | [Industrial Helmet / Climbing Helmet](https://sketchfab.com/3d-models/industrial-helmet-climbing-helmet-d4b0738c10fc4b6a9ccfaaffdedbf52c) | [Mayday Academy](https://sketchfab.com/Mayday-Academy) |
| The goggles  | [Ski Goggles](https://sketchfab.com/3d-models/ski-goggles-29bf30fb9c4d43548106c095505054a2)                                               | [BlurryRender](https://sketchfab.com/arjunmano10)      |
| The boots    | [Old Lowa Gore-Tex Boot (2021 / FREE)](https://sketchfab.com/3d-models/old-lowa-gore-tex-boot-2021-free-417531d1bfcd4fc39f9cedbc1c85963e) | [inciprocal](https://sketchfab.com/inciprocal.com)     |
| The crampons | [Crampons](https://sketchfab.com/3d-models/crampons-cbe212a008ab48898e155989a187147a)                                                     | [Amad Junaid](https://sketchfab.com/amadjunaid)        |
| The ice axe  | [Grivel Ice axe - Game Ready Asset](https://sketchfab.com/3d-models/grivel-ice-axe-game-ready-asset-5286057b08824f35ab79870748a69e23)     | [KwintenH](https://sketchfab.com/Kwintenhermans)       |

Changed for the game (#324), from each model's GLB with 1k textures:

- **Fitted:** each piece is turned and scaled into the frame of the bone it is worn on, and fitted there to the head, the
  boot or the pack. The helmet is made 22% lower than modelled, so that it sits on a head as a
  helmet is worn: its rim on the brow, its sides over the temples.
- **Thinned:** each model is cut to between 1,500 and 3,200 triangles with meshoptimizer's simplifier. The boot's
  scan is first welded into one surface, its texture's patches joined.
- **Colours:** textures and materials are dropped, and each part is drawn in the colour of the climber's outfit, as
  plastic, steel, webbing, rubber or a lens. The boot keeps its scan's colours, one at each point left, with the scan's
  occlusion multiplied in, a third lighter.
- **Faces:** the goggles' lens is turned to face outwards; thin straps and bands get a second, outward face.
- **The models' own parts:** the helmet's strap, the goggles' band and the crampons' straps. The goggles' band is
  worn round the helmet, the crampons are narrowed to the boot.

## The pack

`pack.bin` (#334) is made from [Lowe Alpine Sirac 65 Backpack](https://sketchfab.com/3d-models/lowe-alpine-sirac-65-backpack-ffcaa22c9a6a41e18d65935842a82a44)
by [Marco Workspace](https://sketchfab.com/MarcoWorkspace), released under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), the model the camps' tents draw their pack from
(`public/models/CREDITS.md`). Changed for the climbers' backs, from its original GLB:

- **Cut:** its shoulder straps and hip belt, behind its back panel, are cut off: the jacket draws the straps.
- **Thinned:** welded into one surface and cut to 3,395 triangles with meshoptimizer's simplifier, in metres, 78 cm
  tall; a climber carries it at 80%, a Sherpa's load at 92%.
- **Colours:** its texture is dropped for a colour at each point left. Its light blue and navy panels are each a
  brightness, dyed the outfit's pack colour and a shade of it; its buckles, webbing and mesh keep their own colours.

## The technical tool

`ice-tool.glb` (#456) is [Ice Climbing Pick](https://sketchfab.com/3d-models/ice-climbing-pick-b4534bd7024e44e98eadd68baaee06bc)
by [Loopenkoopen](https://sketchfab.com/Loopenkoopen), released under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), the same file as today's game's
(`public/models/gear/ice-tool.glb`, credited in `public/models/CREDITS.md`): its 1,146 triangles as
modelled, its maps shrunk to 1024 px and 512 px JPEG, set in metres with the spike at its origin, the
shaft up and the pick out along +x. Godot takes its three maps out of it as it imports it
(`ice-tool_0.jpg` to `ice-tool_2.jpg`).
