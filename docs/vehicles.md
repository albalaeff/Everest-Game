# Vehicle work in Everest

See the [Kathmandu fleet](kathmandu-fleet.md) for the roster, Blender pivots, Godot materials, driver controls, triangle budgets and test scenes.

For changes to the expedition 4×4, other vehicles, cabins, wheels or Kathmandu traffic, use the relevant tools below. Record the revision tested, the scenario and what you observed. Keep the game playable without development tools installed.

## Handling and suspension

1. Read [ExpeditionCar.cs](../godot/src/Kathmandu/ExpeditionCar.cs) and the tyre forces in [Arrival.cs](../godot/src/Core/Kathmandu/Arrival.cs). On a machine with the `everest-vehicle` MCP, call `vehicle_status` and use `drive_test` for a baseline. Check the revision it reports. A run against a pinned reference only describes that revision.
2. Use [Godot Advanced Vehicle](https://github.com/Dechode/Godot-Advanced-Vehicle) for tyre slip and drivetrain comparisons, [Easy Vehicle Physics](https://github.com/DAShoe1/Godot-Easy-Vehicle-Physics) for keyboard assists and surface response, and [KV Vehicle](https://github.com/Kurtzmusch/kv-vehicle) for modular suspension comparisons. Check the physics backend and tick rate before comparing results. Test Jolt and different rates in isolation before changing project settings.
3. For deeper dynamics work, use [Chrono Vehicle](https://projectchrono.org/vehicle/) as an independent reference. The BeamNG connector requires a separately installed, licensed simulator for live tests. Keep third-party example assets and simulator data out of builds unless their licence and attribution are verified.
4. Test the actual change in the working Godot project. Follow [Kathmandu development checks](../godot/KATHMANDU.md#development-checks). Check braking, turns, kerbs, parking on the Gate–Bridge grade and recovery as relevant. Review contact and motion at normal speed and frame by frame.

## Traffic and models

- Use `everest-kathmandu` and [Streets.cs](../godot/src/Kathmandu/Streets.cs) for game coordinates. Use OpenStreetMap for real-world reference. The compressed game layout has its own metre scale and junctions.
- Use `sumo` with left-hand traffic for offline route, queue and junction experiments. Verify the resulting behaviour in [StreetLife.cs](../godot/src/Kathmandu/StreetLife.cs) and in the city.
- Use Blender MCP for bodywork, wheel pivots, dimensions and cockpit geometry. Verify the imported model, driver view, steering and wheel travel in Godot.

If a connector is unavailable, use the equivalent local tools or the project checks and report what remains unverified. Keep local paths, private credentials, generated logs and external services out of the game.
