# The 3D picture's models

What others made keeps its licence and its credit beside it ([docs/design.md](../../docs/design.md) → Decided in chat). Each model here was shrunk for the game with glTF-Transform (`weld`, `simplify`, `resize` to 512 px, `prune`; README → The game in 3D); its look is the maker's.

| File | What it is | Made by | Licence | From |
|---|---|---|---|---|
| `rocks/rock_07.glb` | Rock 07, a photoscanned rock: the stones Base Camp's guy lines are tied to | Jenelle van Heerden | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) | [Poly Haven](https://polyhaven.com/a/rock_07) |
| `rocks/rock_09.glb` | Rock 09, a photoscanned rock | Jenelle van Heerden | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) | [Poly Haven](https://polyhaven.com/a/rock_09) |
| `rocks/stone_01.glb` | Stone 01, a photoscanned stone | Dario Barresi, Rico Cilliers | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) | [Poly Haven](https://polyhaven.com/a/stone_01) |
| `gear/pack.glb` | Lowe Alpine Sirac 65 Backpack, a modelled 65 L pack: the pack in the camps' tents | [Marco Workspace](https://sketchfab.com/MarcoWorkspace) | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | [Sketchfab](https://sketchfab.com/3d-models/lowe-alpine-sirac-65-backpack-ffcaa22c9a6a41e18d65935842a82a44) |

The pack (#334) was changed more than the rocks, from its original GLB:

- **Thinned:** welded, then simplified with glTF-Transform (`--ratio 0.08 --error 0.004`), from 607,954 triangles to 48,636.
- **Dyed:** its blue, light and navy, is the player's pack's dark colour, each texel kept as bright against the light blue as it was; the maker's logo on the lid and the model's badge on the front are taken off, the relief under them smoothed.
- **Shrunk:** its colour and normal maps to 1024 px and its roughness and metal to 512 px, as JPEG, with no occlusion in the red channel; and set in metres, 78 cm tall, standing on its origin.

The ice tool (#344), the second tool climbers take up the Icefall's steps of ice, from its original GLB:

| File | What it is | Made by | Licence | From |
|---|---|---|---|---|
| `gear/ice-tool.glb` | Ice Climbing Pick, a modelled technical ice tool: the second tool in the climber's left hand | [Loopenkoopen](https://sketchfab.com/Loopenkoopen) | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | [Sketchfab](https://sketchfab.com/3d-models/ice-climbing-pick-b4534bd7024e44e98eadd68baaee06bc) |

- **Kept whole:** its 1,146 triangles as modelled.
- **Shrunk:** its colour and normal maps to 1024 px and its occlusion, roughness and metal to 512 px, as JPEG; set in metres, 48.5 cm from the spike to the head, the spike at its origin, the shaft up and the pick out along +x.
