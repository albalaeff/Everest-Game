# Kathmandu standing motion

The source is [Microsoft Rocketbox at 0943055](https://github.com/microsoft/Microsoft-Rocketbox/tree/0943055db6ec570bcef9f2c8b41c9e5467c808f9/Assets/Animations/all_animations_max_motextr_static), copyright © 2020 Microsoft. The [MIT notice](../godot/climbers/city/LICENSE.md) also ships in Credits/city-LICENSE.md.

[StreetBreaths.tres](../godot/src/Kathmandu/StreetBreaths.tres) is a reduced, additive Godot library. It contains four distinct performances. Each standing actor samples all four at an individual rate and phase. A stationary actor keeps the last sample of their own walk clip as their base pose. Walk, traffic and game time stay under their existing owners.

| Source file | Git blob | Duration in frames at 30 Hz |
| --- | --- | --- |
| f_idle_breathe_01.max.fbx | 64d93cc3d5c38dc107d4dad23da70855a64ddb10 | 80 |
| f_idle_breathe_02.max.fbx | f893d627efbf141fb6e10f780d0dd9017fab15ac | 300 |
| f_idle_breathe_03.max.fbx | fecbe7ce6c66ea3e21bfa3f06e653deceb5aa2cd | 350 |
| m_idle_breathe_01.max.fbx | 735b406c2f19cf233f042bfe0424c2a15c053c95 | 82 |

## Conversion and limitations

1. Check the original file against the blob with `git hash-object`. Inspect the FBX in Blender and sample Take 001 in Godot 4.8 every 1/30 s including the endpoint. Use local bone rotations in the shared Bip01 axes. The two longer male takes have large head and shoulder turns and are excluded.
2. Keep Spine1, Spine2, Neck, Head and both clavicles, in this order on every take. **Both thighs descend from Bip01 Spine.** Rotating that joint shifts planted feet even with the pelvis locked. Keep it, the pelvis, root, legs, fingers, face and all translations and scales out of the library.
3. For each bone store the normalized quaternion inverse(q0) × q(t) in the identity hemisphere. Verify the last key is within 0.001 rad of identity, then pin both ends to identity. Recursively retain the worst intermediate sample until the angular interpolation error is at most 0.022° at the source sample times. Play each delta on the right of the captured standing rotation. Restore that rotation before returning the model to its pool.
4. Eye closure uses the current rig's upper and lower lid positions. [Measured spontaneous blinks](https://pubmed.ncbi.nlm.nih.gov/19157026/) inform the faster close and slower recovery. [Blink phases](https://doi.org/10.3389/fnsys.2023.1242654) inform the short hold. The four envelopes, spacing and partial closure amounts are animation choices. Timing derives from city time and a separate address seed.

From an imported godot directory run `godot --headless --script res://tools/check-street-pose.gd`. The test exercises two adult rigs and a guard over 65 seconds each, measures head motion and both feet, checks blink variation and seeks backwards, then releases and reuses the rig. This isolates bone motion. It cannot certify ground height, hand clearance, scene integration or real-time rendering. In the actual scene inspect the lane queue, both guards and shop counters from the front and side. Walk away past 73 m, approach within 65 m again and verify the same appearance and phase. Check faces across the 14 m detail boundary.
