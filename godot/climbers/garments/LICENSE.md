# The climbers' garments

`garments.bin` and the three JPEGs beside it are made from two models on [Sketchfab](https://sketchfab.com/), each
released under [Creative Commons Attribution 4.0](https://creativecommons.org/licenses/by/4.0/) (CC BY 4.0) by its
author:

| Garment      | Model                                                                                                 | Author                                               |
| ------------ | ----------------------------------------------------------------------------------------------------- | ---------------------------------------------------- |
| The jacket   | [Puffer Jacket](https://sketchfab.com/3d-models/puffer-jacket-7d95660645834760a0a638775e5fe4a7)       | [oluwaphemi](https://sketchfab.com/oluwaphemi)       |
| The trousers | [Male Cargo pants](https://sketchfab.com/3d-models/male-cargo-pants-3b54687837684dfea0552291c0ab88bc) | [Alexander Kurmanin](https://sketchfab.com/kurmanin) |

Changed for the game (#324), from each model's GLB with 4k textures (`.agent-runs/garments/fit.mjs` and `bake.mjs`):

- **Pieces:** the jacket's outer shell is kept, with its lining only where it shows (the collar, the rib knit hem and
  cuffs); its other linings and its zip's metal parts are left out. The bandana hanging from the trousers' back pocket
  is left out.
- **Thinned:** the jacket to about 17,000 triangles and the trousers to about 5,700, with meshoptimizer's simplifier,
  each piece's edges kept where it is sewn to the next.
- **Fitted:** both are turned to face −z, stretched to the climbers' proportions and re-posed onto the rest pose of
  their skeleton (`ClimberRig.REST`), each bone's stretch and turn blended as its points move with the bones; the
  jacket's hem is put just under the hips, its sleeves on the arms as they hang. Each point is given the bones it moves
  with, half and half on an armhole's seam, so that no seam opens.
- **The pack's straps:** where the pack's shoulder straps, chest strap and hip belt lie on the jacket, its down is
  pressed into a channel under them.
- **Shade:** each point is given how open it is to the sky round it, from rays against both garments and the climber's
  body.
- **Textures:** the jacket's colour map is dropped (it is drawn in each outfit's colour) and its normal map kept, at
  2048 texels square; the trousers' colour map is kept at 2048, its empty texels filled with its cloth's mean colour,
  and their normal map at 1024. All three are JPEGs.
