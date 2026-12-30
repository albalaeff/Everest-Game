extends SceneTree
## godot --headless --path godot --script tools/check-shop-street.gd
## For a rendered view omit --headless and append -- --shop-capture=/absolute/path/new.png
## Synthetic street using production rooms. Instance counts reflect scene visibility flags only.

const ROOM = preload("res://src/Kathmandu/ShopRoom.gd")
# Paired left/right storefronts in street order, keeping the three wider rooms apart.
const STREET := [
    "trek", "craft", "textile", "barber", "produce", "cafe",
    "kirana", "tea", "mobile", "butcher", "books", "oxygen",
    "momo", "pharmacy", "tailor", "mithai", "craft", "momo",
    "pottery", "lokta", "khaja", "leaf", "utensils", "tailor"
]
const COUNT := 24
const ANCHORS := ["trek", "oxygen", "kirana"]
var rooms: Array[ROOM] = []
var camera := Camera3D.new()
var failures := 0

func check(ok: bool, message: String) -> void:
    if not ok:
        push_error(message)
        failures += 1

func _initialize() -> void:
    call_deferred("run")

func build_street() -> void:
    root.add_child(camera)
    camera.current = true
    camera.keep_aspect = Camera3D.KEEP_WIDTH
    camera.fov = 96.
    var covered := {}
    for i in COUNT:
        var trade: String = STREET[i]
        covered[trade] = true
        var side := 1 if i%2 else -1
        var room := ROOM.new()
        # Give even the last recessed entrance a real sight line past the previous jamb.
        room.position = Vector3(side*9.2, 0, -10.25-8*floorf(i*.5))
        room.rotation.y = -side*deg_to_rad(85.75)
        var anchor := trade in ANCHORS
        room.build(trade, i%3, 9. if anchor else 5.4+.4*(i%3), anchor)
        root.add_child(room)
        rooms.append(room)
        if i >= 2:
            var prev := rooms[i-2]
            check(absf(prev.to_local(room.position).x) > prev.half_width()+room.half_width(), "Overlapping shops")
    check(covered.size() == 21 and covered.size() == ROOM.TRADES.size(), "Missing trade")

func sample_at(z: float) -> void:
    camera.position = Vector3(0, 1.63, z)
    for room in rooms:
        room.visit(room.to_local(camera.position), 1./60.)

func check_openings() -> void:
    var openings := 0
    var clear := 0
    var aisles := 0
    var space := root.world_3d.direct_space_state
    for room in rooms:
        var fits := true
        var half := 1.39 if room.half_width() == 4.5 else .94
        for edge in [-half, half]:
            for y in [0., 2.5]:
                if not camera.is_position_in_frustum(room.to_global(Vector3(edge, y, 0))):
                    fits = false
        if fits:
            openings += 1
        var target := room.to_global(Vector3(0, 1.4, 0))
        var ray := PhysicsRayQueryParameters3D.create(camera.position, target, 1)
        if space.intersect_ray(ray).is_empty():
            clear += 1
        var enter := room.to_global(Vector3(0, .8, .8))
        var till := room.to_global(Vector3(0, .8, -4.88))
        if space.intersect_ray(PhysicsRayQueryParameters3D.create(enter, till, 1)).is_empty():
            aisles += 1
    print("SHOP STREET trades=", ROOM.TRADES.size(), " openings in frustum=", openings, "/", COUNT, " clear door rays=", clear, " clear aisles=", aisles)
    check(aisles == COUNT, "Blocked path to till")
    check(openings == COUNT and clear == COUNT, "Street does not expose every doorway")

func snapshot(stage: String) -> Dictionary:
    var result := {"lights":0, "fittings":0, "instances":0, "resident":0, "stocked":0}
    for room in rooms:
        for light in room.find_children("*", "OmniLight3D", true, false):
            if light.is_visible_in_tree():
                result.lights += 1
        var fittings := room.get_node("Fittings") as Node3D
        var stocked := fittings.get_node("Stock").get_child_count() > 0
        if stocked:
            result.stocked += 1
        if fittings.is_visible_in_tree():
            result.fittings += 1
            check(stocked, "Visible room has no stock")
        for batch in fittings.find_children("*", "MultiMeshInstance3D", true, false):
            var count: int = batch.multimesh.instance_count
            result.resident += count
            if batch.is_visible_in_tree():
                result.instances += count
    print("SHOP STREET ", stage, " ", result)
    return result

func capture(path: String) -> void:
    if DisplayServer.get_name() == "headless" or not path.is_absolute_path() or FileAccess.file_exists(path):
        check(false, "Supply a new absolute PNG path and a rendering display")
        return
    var sun := DirectionalLight3D.new()
    sun.rotation_degrees = Vector3(-44, -30, 0)
    root.add_child(sun)
    await RenderingServer.frame_post_draw
    var frame := root.get_texture().get_image()
    check(frame != null and not frame.is_empty() and frame.save_png(path) == OK, "Street capture failed")

func run() -> void:
    build_street()
    await physics_frame
    await physics_frame
    var cold := snapshot("cold")
    check(cold.stocked == ANCHORS.size(), "Unexpected stock before arrival")
    sample_at(0)
    check_openings()
    var first := snapshot("approach")
    check(first.lights > 0 and first.lights < first.fittings and first.fittings < COUNT, "Light or fitting tiers")
    check(first.instances > 0 and first.resident > cold.resident, "No detailed stock loaded")
    for arg in OS.get_cmdline_user_args():
        if arg.begins_with("--shop-capture="):
            await capture(arg.trim_prefix("--shop-capture="))
    var midway := 0
    var visited := {}
    for step in 26:
        sample_at(-4.*step)
        for room in rooms:
            if room.get_node("Fittings").visible and room.get_node("Fittings/Stock").get_child_count() > 0:
                visited[room] = true
        if step == 13:
            midway = snapshot("midway").resident
    check(visited.size() == COUNT and midway > first.resident, "Incomplete traversal")
    for step in range(24, -23, -1):
        sample_at(-4.*step)
    await process_frame
    var far := snapshot("far")
    check(far.fittings == 0 and far.lights == 0 and far.instances == 0, "Distant detail still active")
    check(far == cold, "Non-anchor stock was retained after departure")
    sample_at(0)
    check(snapshot("return") == first, "Stock counts changed after reload")
    print("SHOP STREET visited=", visited.size(), " failures=", failures)
    quit(1 if failures else 0)
