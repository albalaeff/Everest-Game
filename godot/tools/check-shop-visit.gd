# Run on a fresh hosted Windows profile after import and build, with SHOP_VIEWS
# set to an empty output directory. Reuse the real walking and floor probes.
extends "res://tools/check-kathmandu-grade.gd"

const STOPS := ["momo", "tea", "mithai"]
var folder := ""

func _initialize():
    folder = OS.get_environment("SHOP_VIEWS")
    if OS.get_environment("RUNNER_OS") != "Windows" or OS.get_environment("GITHUB_ACTIONS") != "true" \
            or not folder.is_absolute_path() or OS.has_environment("EVEREST_KTM_CHECK") \
            or DirAccess.dir_exists_absolute("user://saves") or FileAccess.file_exists("user://settings.cfg") \
            or Engine.physics_ticks_per_second != 60 or Engine.time_scale != 1.0 \
            or DirAccess.make_dir_absolute("user://saves") != OK:
        push_error("Expected an isolated Windows runner and normal physics")
        quit(1)
        return
    var save := FileAccess.open("user://saves/kathmandu.txt", FileAccess.WRITE)
    if not save:
        quit(1)
        return
    save.store_string("KTM2:0")
    save.close()
    tour.call_deferred()

func tour():
    if not await open_grade_city():
        quit(1)
        return
    key(KEY_F8,true)
    key(KEY_F8,false)
    for i in 24:
        await physics_frame
    check_storefronts()
    var counts := {}
    for room in current_scene.find_children("ShopRoom*", "Node3D", false, false):
        var layouts: Array = counts.get_or_add(room._trade,[])
        layouts.append(room._layout)
    print("PLAYABLE ",counts)
    for trade in counts:
        counts[trade].sort()
        if counts[trade] != [0,1,2]:
            fail("Missing layout " + trade,feet.position)
    for id in range(3,63):
        var room = current_scene.get_node("ShopRoom%d"%id)
        print("VISITING ",id," ",room._trade," #",room._layout," at ",room.position)
        await walk_one(id,"KTM2:0")
        print("RESULT ",id," local=",room.to_local(feet.position)," yaw=",room.global_rotation.y," held=",room._customer," pass=",room.admitting()," seconds=",Engine.get_physics_frames()/60.)
        if paused:
            fail("Unexpected checkout",feet.position)
            break
    Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
    print("SHOP COVERAGE failures=",failures)
    quit(1 if failures else 0)

func walk_one(index: int, expected_receipt: String):
    var room := current_scene.get_node_or_null("ShopRoom%d" % index) as Node3D
    var camera := root.get_camera_3d()
    if not room or not camera:
        fail("Missing expedition shop or player camera", feet.position)
        return
    var target_x := .82 if index < 3 else .10
    var start := room.to_global(Vector3(target_x, 0, 0.39))
    start.y = floor_at(start) + 0.06
    feet.position = start
    feet.velocity = Vector3.ZERO
    feet.reset_physics_interpolation()
    for i in 12:
        await physics_frame
    var facing := camera.global_basis.z.slide(Vector3.UP).normalized()
    var turn := facing.signed_angle_to(room.global_basis.z, Vector3.UP)
    var arrow := KEY_LEFT if turn > 0 else KEY_RIGHT
    key(arrow, true)
    for i in roundi(absf(turn) * Engine.physics_ticks_per_second / 1.9):
        await physics_frame
    key(arrow, false)
    for i in 10:
        await physics_frame
    if camera.global_basis.z.dot(room.global_basis.z) < 0.995:
        fail("Could not face shop", feet.position)
        return
    if index == 0:
        sound.begin()
    if not await through(room, KEY_W, -4.7):
        return
    # A shopper may still be going around the player when we stop. Use
    # normal strafe input if the two people yielded the same way.
    for attempt in 3:
        var error := room.to_local(feet.position).x-target_x
        if absf(error) <= .14: break
        var strafe := KEY_A if error > 0 else KEY_D
        key(strafe,true)
        for i in 25:
            await physics_frame
            if not feet.is_on_floor() or absf(feet.position.y-floor_at(feet.position)) > .025:
                fail("Lost contact during sidestep", feet.position)
                break
            if absf(room.to_local(feet.position).x-target_x) < .125: break
        key(strafe,false)
        for i in 10:
            await physics_frame
    var counter := room.to_local(feet.position)
    print("COUNTER ",index," ",counter," occupied=",room.get("_customer"))
    if counter.z < -5.0 or absf(counter.x - target_x) > 0.18:
        fail("Missed the seller", feet.position)
        return
    key(KEY_E, true)
    key(KEY_E, false)
    await process_frame
    if index >= 3:
        for i in 45:
            await physics_frame
        if paused or not room._offered or room._slide < .99:
            fail("Sample did not open",feet.position)
            return
        if await through(room, KEY_S, .30):
            if paused or room._offered or room._slide > .01 or FileAccess.get_file_as_string("user://saves/kathmandu.txt") != expected_receipt:
                fail("Sample changed purchases or did not return",feet.position)
                return
            print("KTM sample ",room.store_name()," returned, save unchanged")
        return
    if not paused:
        fail("Checkout did not open", feet.position)
        return
    key(KEY_ENTER, true)
    key(KEY_ENTER, false)
    key(KEY_ESCAPE, true)
    key(KEY_ESCAPE, false)
    await process_frame
    if paused or FileAccess.get_file_as_string("user://saves/kathmandu.txt") != expected_receipt:
        fail("Checkout did not save or close", feet.position)
        return
    if not (room.get_node("Till") as AudioStreamPlayer).playing:
        fail("Missing cash drawer after purchase", feet.position)
    if await through(room, KEY_S, 0.30):
        key(KEY_E, true)
        key(KEY_E, false)
        if paused:
            fail("Checkout still active outside", feet.position)
            return
        print("KTM shop ", index, " counter=", counter, " exit=", room.to_local(feet.position), " saved=", expected_receipt)
        if index == 0:
            sound.finish("shop")

func through(room: Node3D, code: Key, target: float) -> bool:
    key(code, true)
    var reached := false
    # Allow a shopper to turn and clear the aisle when following them inside.
    var sideways: Key = KEY_NONE
    for i in 660:
        await physics_frame
        var p := room.to_local(feet.position)
        if i % 120 == 0:
            print("LEG ",room.name," i=",i," p=",p," customer=",room.get("_customer"))
        var aim: Key = KEY_NONE
        if absf(p.x-.10) > .101 and (p.z < -1.4 or absf(p.x)>.32):
            aim = KEY_A if p.x > .1 else KEY_D
        if aim != sideways:
            if sideways != KEY_NONE:
                key(sideways,false)
            if aim != KEY_NONE:
                key(aim,true)
            sideways = aim
        # The 60 mm kerb bevel continues right up to some thresholds.
        # Compare soles with the actual collision triangle throughout the crossing.
        var gap := absf(feet.position.y-floor_at(feet.position))
        if not feet.is_on_floor() or gap > 0.025:
            print("KTM SHOP contact ",p," gap=",gap," grounded=",feet.is_on_floor())
            break
        if (code == KEY_W and p.z <= target) or (code == KEY_S and p.z >= target):
            reached = true
            break
    if sideways != KEY_NONE:
        key(sideways,false)
    key(code, false)
    for i in 10:
        await physics_frame
    if not reached:
        fail("Blocked shop walk or lost floor contact", feet.position)
    return reached