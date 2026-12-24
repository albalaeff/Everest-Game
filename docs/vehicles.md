# Vehicle work in Everest

See the [Kathmandu fleet](kathmandu-fleet.md) for the roster, how the models are made and what they are checked for, the lamps, the people aboard, triangle budgets and the fleet lab, and [Kathmandu's traffic](kathmandu-traffic.md) for how they drive.

For changes to the expedition 4×4, other vehicles, cabins, wheels or Kathmandu traffic, use the relevant tools below. Record the revision tested, the scenario and what you observed. Keep the game playable without development tools installed.

## Handling and suspension

1. Read [ExpeditionCar.cs](../godot/src/Kathmandu/ExpeditionCar.cs) and the tyre forces in [Arrival.cs](../godot/src/Core/Kathmandu/Arrival.cs). On a machine with the `everest-vehicle` MCP, call `vehicle_status` and use `drive_test` for a baseline. Check the revision it reports. A run against a pinned reference only describes that revision.
2. Use [Godot Advanced Vehicle](https://github.com/Dechode/Godot-Advanced-Vehicle) for tyre slip and drivetrain comparisons, [Easy Vehicle Physics](https://github.com/DAShoe1/Godot-Easy-Vehicle-Physics) for keyboard assists and surface response, and [KV Vehicle](https://github.com/Kurtzmusch/kv-vehicle) for modular suspension comparisons. Check the physics backend and tick rate before comparing results. Test Jolt and different rates in isolation before changing project settings.
3. For deeper dynamics work, use [Chrono Vehicle](https://projectchrono.org/vehicle/) as an independent reference. The BeamNG connector requires a separately installed, licensed simulator for live tests. Keep third-party example assets and simulator data out of builds unless their licence and attribution are verified.
4. Test the actual change in the working Godot project. Follow [Kathmandu development checks](../godot/KATHMANDU.md#development-checks). Check braking, turns, kerbs, parking on the Gate–Bridge grade and recovery as relevant. Review contact and motion at normal speed and frame by frame.

## Traffic and models

- Use `everest-kathmandu` and [Streets.cs](../godot/src/Kathmandu/Streets.cs) for game coordinates. Use OpenStreetMap for real-world reference. The compressed game layout has its own metre scale and junctions.
- Use `sumo` with left-hand traffic for offline route, queue and junction experiments. Verify the resulting behaviour with the [traffic's own checks](kathmandu-traffic.md#checks) and in the city, with **F9** on.
- Bodywork, wheels and seats are made by the Python in [tools/fleet](../godot/tools/fleet), which runs without a Blender window. Change the script, never the `.glb` it writes. Look at the result in the [fleet lab](kathmandu-fleet.md#6-checks), then in the city, and verify the driver's view, steering and wheel travel.

If a connector is unavailable, use the equivalent local tools or the project checks and report what remains unverified. Keep local paths, private credentials, generated logs and external services out of the game.
