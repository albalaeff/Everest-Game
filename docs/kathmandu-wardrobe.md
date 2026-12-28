# Kathmandu clothing

The city dresses its existing 43 figures in 106 combinations. The role, figure, size and gesture come from the same tables and seeded choices used by [the crowd](kathmandu-crowds.md). Tailoring is done once per combination. Nearby and distant figures use the same outfit.

## Visual references

- [The approach to the square](https://www.kimkim.com/c/neighborhoods-of-kathmandu) and [people beside the wheels](https://heritageasplacemaking.com/outreach-projects/jhijhiya-dance-from-the-tarai-to-the-valley) informed the mix of casual tops, jeans, bags and light shells. The game's winter sun favours layers, with lighter pieces among visitors. The rain front darkens outdoor cloth most at the shoulders. Coated jackets retain less water.
- [The Boudha textile stalls](https://www.myholidays.com/blog/shopping-in-nepal/) informed the mix of practical outer layers and longer draped clothing at counters. Keep prints sparse among the patterned goods.
- [Sunrise kora at Boudhanath](https://www.nationalgeographic.com/photography/article/photo-of-the-day-july-2026-skydiving-baby-seal-planting) and [the wheel-side procession](https://www.tourhound.co.uk/tour/exodus-adventure-travels/everest-and-gokyo-lakes-circuit/tne) informed the layered maroon, saffron underlayer and diagonal shoulder wrap. Only the monastic role has that ensemble.

The photographs are visual references only. The project uses its shipped figure rigs, new procedural geometry and original periodic textile maps.

## Construction and motion

- [Looks](../godot/src/Kathmandu/Asan/Looks.cs) selects compatible pieces. A jacket opens by clipping its two fronts separately, leaving the shirt underneath. Folded hoods go on people without a daypack. Cuffs inherit the two sides of the actual sleeve cut. A pocket lip folds back over its opening.
- [Leg panels](../godot/src/Kathmandu/Asan/Wardrobe.Lower.cs) are cut in bind space. The trouser cuff, heel and welt use the wearer's own joint weights. The sole remains at its modelled height. The knee and hem wear is limited to selected work clothes and jeans.
- [Textiles](../godot/src/Kathmandu/Asan/Textiles.cs) packs normal XY, roughness and yarn brightness into mipmapped 64 mm swatches. Keep the array order in step with `swatch` in [the shader](../godot/shaders/crowd.gdshader). UV lengths are metres. Use a whole repeat count at closed seams.
- In the live pose, two unused bone interpolation channels carry horizontal lag. The vertex's freedom is stored above the dye and prop bits in UV2.y. Fixed seams have zero freedom. The far mesh reads the baked poses as before. Loose ends are skinned with a damped displacement. There is no cloth solver.
- The market actors performing hand work keep their native animation players. Their clothing surfaces use the original bone indices. Airport uniforms retain their identification details.

## Clearance

The [original Windows fit log](https://github.com/albalaeff/Everest-Game/actions/runs/52346853172/job/161904075290) records the unscaled back and head extents and scaled gameplay profiles. Only the 31 figures exceeding the existing 5 cm threshold need a separate rear extent. The other 75 keep the regular shoulder capsule. These measurements are fixed by figure and cut so a changed visual seam cannot change the width required for passage. The arm placement solver still uses the current garment surface.

## Repeating the review

Use a hosted Windows checkout with Godot .NET, the debug build, the mobile renderer, D3D12, 960 × 540, high quality and fixed 60 Hz. Set `EVEREST_KTM_BAZAAR` to a fresh output folder, `EVEREST_KTM_HOUR=9` and `EVEREST_KTM_WARM=90`. Start the Kathmandu scene afresh for each row.

| Variable | Value |
| --- | --- |
| EVEREST_KTM_STROLL | `gate:1089,-281.5:63.43,-8:own:-.2:6 square:1092,-286:90,-8:own:W2.5,-.5:6 masks:1065.58,-290.64:151.77,-8:own:-.3:6 keeper:1138.57,-307.43:-122.73,-8:own:-.3:6 lane:1114.11,-291.42:-153.61,-6:own:W5.5:12` |
| EVEREST_KTM_SHOTS with EVEREST_KTM_FILM=14,4 | `wheel:=Spin:-1.25,1.5,-0.55:55:0:1.17 brush:=WalkWheels:-1.45,1.48,0.55:56:0:1.15 shopper:=Browse:0.7,1.48,1.15:56:0:1.16 beads:=WalkBeads:0.55,1.5,1.8:56:0:1.06` |
| EVEREST_KTM_CROWD with EVEREST_KTM_EVERY=6 and EVEREST_KTM_VIEW=out | `20,cases:gap-right+dense+alley-tight,stupa` |

Compare the same numbered files and check the player endpoints. Stroll uses player input. The second run follows live actions from inspection cameras. The third uses staged collisions in Ratna Park and observes the actual stupa crowd. The crowd check also traverses the garment vertices at every mesh level and checks weights, finite coordinates and material coverage.
