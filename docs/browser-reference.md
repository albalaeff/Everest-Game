# Retired browser implementation reference

Historical design and controls, retained for migration and provenance. The old player commands, browser deployment and E2E suite are no longer supported; descriptions below are historical, not instructions to run a player client. For the native game, see [Godot README](../godot/README.md). For the dependency boundary, see [browser retirement](browser-retirement.md).

## God mode

`?god` in the address (`/reference/browser.html?god`) gives the climb alone a tester's powers (#245): go anywhere on the route and set a scenario up there, rather than walk from Base Camp for minutes. It keeps a climb of its own on the device, so the player's own climb isn't touched; a room has none. To look at a part of the route or a scenario, by hand or as Claude in a browser, use it.

- **The panel:** `[God mode]`, beside `[Graphics]`, opens it. Go to a place of the list (the camps, the parts of the route, the ladders, the steps of ice, the hazards' stretches and where the seed staged its training), to metres along the ground, or to where the next click on the slope lands: you arrive on your feet, clipped to the rope there, Pemba with you; under a ladder you stand at its nearer end, on a step of ice at its foot or its top. Set the clock on to a time of day, the speed (×1, ×5, ×20) and the weather; stage a serac collapse over you, the ladder ahead breaking, a gust, a twist on a lashed ladder, a slip or a broken leg, for Pemba to rescue you; stay immortal.
- **A script** (a story, Claude in a browser) has the same on `window.everest.god`:

  ```js
  const god = window.everest.god;
  god.places; // [{ id: "ladder:big-crevasse", kind: "ladder", name: "big-crevasse", along: 318.75 }, ...]
  god.teleport("face:upper-icefall"); // the crux; or metres along: god.teleport(312.5)
  god.teleport("camp:camp-1", "pemba"); // Pemba alone
  god.where; // { along, altitude, sherpa }
  god.hour("13:00"); // the next 13:00: the clock never runs back
  god.weather("snow"); // clear, cloud, snow or wind
  god.speed(20);
  god.serac(); // a collapse over you: it cracks at once
  god.ladder(); // the next ladder long enough to break, or god.ladder("big-crevasse")
  god.jolt("gust"); // or "twist", on a lashed ladder
  god.slip();
  god.calm(); // no gust nor twist from now on: for a long scenario with no chance of its own
  god.injure(); // your leg breaks where you stand, and Pemba comes to you
  god.injure({ part: "arm", kind: "open-fracture" }, "pemba", 52); // his arm, on a crevasse's floor
  god.immortal(true);
  ```

- **Flying, in 3D** (#330): with `?3d&god`, `V` takes the camera off the climber's eyes, to fly anywhere over the Icefall and back; while it flies, `W` and `S` go where you look, `A` and `D` to the sides, `Space` up and `C` down, `Shift` five times faster, and `L` puts you down on the route under the camera, Pemba with you. The climb hears none of these keys, and a click on the picture only takes hold of the mouse to look; you see your own climber whole. A script has the same on `window.everest.fly`:

  ```js
  const fly = window.everest.fly;
  fly.over("ladder:big-crevasse"); // 25 m over a place of god.places and 35 m behind it, looking at it
  fly.over(400, 300, 400); // or metres along the ground, from 300 m up and 400 m back
  fly.to(0, 120, -150, 0, -0.6); // a point of the world, x right, y up, z down the valley; yaw, pitch
  fly.move(20, 0, 5); // metres ahead where it looks, to the right, and up
  fly.where; // { x, y, z, yaw, pitch, along }: along, the route's metres under the camera
  fly.land(); // the climber on the route under the camera, and the eyes theirs again
  fly.off(); // back to the eyes, the climber where they were
  ```

- **In a story:** `openTheGameAsGod` in `e2e/climb.ts` sets off with it, and `e2e/god.spec.ts` uses it; `e2e/rescue.spec.ts` stages an injury with it and runs a rescue's long waits faster.

## The game in 3D

`?3d` in the address (`http://localhost:5173/?3d`, or the live site's) draws the climb alone through the climber's own eyes, in three dimensions (#311): the Icefall, on the same simulation as the 2D game, which stays as it is without it. `?3d&god` adds the god mode's powers, and its flight over the level (README → God mode).

- **Looking:** a click on the picture takes hold of the mouse, which then turns the head (Esc lets it go); looking down shows your own body. `A` and `D` turn the head too.
- **Walking:** `W` goes forward, the way you look along the route, onto the ladders and up them; `S` goes back. The other keys are the 2D game's.
- **Tools:** a click swings the ice axe into the ice in front of you, as high as you look; looking down at your boots, it's the crampons.
- **Ropes:** the fixed lines and the cowstails hang, sag, swing and lie on the snow by a rope physics of the game's own (`SoftRope`), stepped in short steps each frame, every piece at its length. Holding `Space` on a fixed line takes the jumar in hand and slides it up the rope with each step; the clips, the changeovers at the anchors and the lowers are drawn as the 2D game's keys make them, the body bending and turning for a rope lying low and the carabiner's gate opening as the rope goes in, and the player's own hands are a scanned glove, open or closed round what they hold ([docs/conventions/rendering-3d.md](docs/conventions/rendering-3d.md) → The ropes are physical).
- **Tents:** at a camp, `T` at a tent's door, or the button over it once you turn to it, takes you in, in first person; inside, the tent's panel lies over the picture, and `T` again takes you out.
- **Sound** (#371): what you hear is real recordings, CC0 or CC BY 4.0 from [Freesound](https://freesound.org), each credited in `public/sounds/CREDITS.md`: the boots in cold and in softened snow, on ice, the moraine's stones and the ladders' rungs, the picks and the rope work's steel, the wind and its gusts, the tents and the stove, the glacier creaking and its seracs falling, and your own breath. It starts with your first key or click, as browsers ask. A new sound is takes cut from a recording, mono, levelled to the others' loudness and faded in and out, packed into one of the six sprites in `public/sounds/` (MP3, 64 to 96 kbit/s) and placed by its times in `src/sound/takes.ts`, with its credit. A script reads `window.everest.heard()`: how many takes of each kind have played.
- **Models:** the places' models (#314) are in `public/models/`, the climbers' beside their code (below), each credited in `public/models/CREDITS.md` with its maker, licence and page: CC0 or CC BY only, never NoDerivatives, since the game ships a changed copy. Shrink a model before you commit it, with [glTF-Transform](https://gltf-transform.dev/): `npx @gltf-transform/cli weld in.glb a.glb`, then `simplify a.glb b.glb --ratio 0.5 --error 0.001` while it looks the same, `resize b.glb c.glb --width 512 --height 512`, and `prune c.glb out.glb`; a rock or a tool is a few thousand triangles and a few hundred kilobytes.
- **How fast it draws:** the test machine is a laptop with Intel UHD graphics at 1920×1080, and the game holds 60 frames a second there. `#slope`'s `data-triangles` says how much the level asks of a graphics card, and `[Graphics]` sets the budget of pixels; a picture whose frames run long is drawn softer by itself ([docs/conventions/rendering-3d.md](docs/conventions/rendering-3d.md)). Started with `--disable-gpu-vsync --disable-frame-rate-limit`, Chromium isn't held to the screen's 60 a second: the frames `requestAnimationFrame` gets in a few seconds then say what the card can do.
- **Measuring a change:** [scripts/frame-times.js](scripts/frame-times.js), run in the page of a climb set off with `?3d&god` (Chrome DevTools' `evaluate_script` with `sourcePath`, or pasted into the console and called), takes the climber to Base Camp at night, the maze by day, the big crevasse, the Upper Icefall and Camp 1, and looks down there. At each place it times the frames for 4 seconds, with the screen's 60 a second left on. It gives the median and worst frame, the late ones, and how long the page's code and the graphics card took of each frame. The card's time comes from WebGL's timer query, which costs the frame nothing, and is what a change adds to. A PR states those before and after, on a page just opened each time: a picture that drew softer after long frames (`sharpness` in the result) has fewer pixels to draw. Not a DevTools trace: it takes a screenshot every frame, and under one the same page's frames ran a median of 16.9 ms and at worst 29.9 ms, against 16.7 and 17.5 timed in the page (#323).
- **A script** has `window.everest.look(yaw, pitch)`, the head's turn in radians, left of up the valley and up from level.
- **What it loads, and whose it is** (#324): the climbers' faces are Microsoft Rocketbox avatars' heads (MIT, [../src/rendering3d/heads/LICENSE.md](../src/rendering3d/heads/LICENSE.md)); their clothes' cloth is from Poly Haven's scans (CC0, [src/rendering3d/cloth/LICENSE.md](src/rendering3d/cloth/LICENSE.md)); their helmets, goggles, boots, crampons, ice axes and packs are Sketchfab models under CC BY 4.0 by Mayday Academy, BlurryRender, inciprocal, Amad Junaid, KwintenH and Marco Workspace ([../src/rendering3d/gear/LICENSE.md](../src/rendering3d/gear/LICENSE.md)), thinned and recoloured for the game, the pack the camps' tents' own (#334); their down jackets and trousers are Sketchfab models under CC BY 4.0 by oluwaphemi and Alexander Kurmanin ([../src/rendering3d/garments/LICENSE.md](../src/rendering3d/garments/LICENSE.md)), thinned and fitted to the climbers.
