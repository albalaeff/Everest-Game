# Run on a fresh hosted Windows profile after import and build, with SHOP_VIEWS
# set to an empty output directory. Reuse the real walking and floor probes.
extends "res://tools/check-kathmandu-grade.gd"

var stops := OS.get_environment("TRADES").split(",")
var side := 1.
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
    for i in range(63):
        var room = current_scene.get_node("ShopRoom%d"%i)
        await place(room,0.,1.47,0.,-.115,"%02d-%s-%d" % [i,room._trade,room._layout])
        if room._trade in ["butcher","pharmacy","mobile"]:
            side = -1. if room._layout == 1 else 1.
            await place(room,0.,-3.37,-PI*.5*side,-.14,"label-%s-%d" % [room._trade,room._layout])
        if i == 55:
            await place(room,.27,-4.13,.51,-.08,"tea-rear")
            await place(room,.06,4.,0.,.05,"tea-piers")
        if i == 10:
            await place(room,0.,-4.13,-.54,-.04,"produce-rear")
        if i == 3:
            await place(room,.08,-3.025,.94,-.17,"handloom-racks")
            await place(room,0.,-4.13,0.,.01,"handloom-back")
            await place(room,.16,.89,0.,-1.08,"handloom-lip")
            await visit_shop(room,"handloom")
    Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
    print("SHOP TOUR failures=",failures)
    quit(1 if failures else 0)

func look(room: Node3D, angle: float, pitch: float):
    var camera := root.get_camera_3d()
    var event := InputEventMouseMotion.new()
    var face := camera.global_basis.z.slide(Vector3.UP).normalized()
    var turn := face.signed_angle_to(room.global_basis.z.rotated(Vector3.UP,angle),Vector3.UP)
    event.relative = Vector2(-turn/.0026,(camera.global_rotation.x-pitch)/.0023)
    Input.parse_input_event(event)
    Input.flush_buffered_events()
    for i in 12:
        await physics_frame

func shot(room: Node3D, label: String):
    await RenderingServer.frame_post_draw
    var frame := root.get_texture().get_image()
    if frame.save_png(folder.path_join(label+".png")) != OK:
        fail("Missing " + label,feet.position)
    print("SHOP VIEW ",label," local=",room.to_local(feet.position)," camera=",room.to_local(root.get_camera_3d().global_position))
    await physics_frame

func place(room: Node3D, x: float, z: float, yaw: float, pitch: float, label: String):
    var start := room.to_global(Vector3(x,0,z))
    start.y = floor_at(start)+.026
    feet.position = start
    feet.velocity = Vector3.ZERO
    feet.reset_physics_interpolation()
    for i in 15:
        await physics_frame
    await look(room,yaw,pitch)
    await shot(room,label)

func visit_shop(room: Node3D, trade: String):
    # Stage on the pavement only. Use the ordinary inputs for the entire visit.
    var start := room.to_global(Vector3(.10*side,0,1.65))
    start.y = floor_at(start)+.06
    feet.position = start
    feet.velocity = Vector3.ZERO
    feet.reset_physics_interpolation()
    for i in 24:
        await physics_frame
    await look(room,0.,-.13)
    if root.get_camera_3d().global_basis.z.slide(Vector3.UP).normalized().dot(room.global_basis.z) < .995:
        fail("Turn towards " + trade, feet.position)
        return
    await shot(room,trade+"-door")
    if not await shop_leg(room,KEY_W,-1.93):
        return
    await look(room,-.94*side,-.23)
    await shot(room,trade+"-bay")
    await look(room,0.,-.18)
    if not await shop_leg(room,KEY_W,-3.17):
        return
    await look(room,-PI*.5*side,-.20)
    await shot(room,trade+"-close")
    if not await across(room,KEY_W,room.half_width()-2.06):
        return
    await look(room,-PI*.5*side,-.39)
    await shot(room,trade+"-worktop")
    if not await across(room,KEY_S,.31):
        return
    await look(room,0.,-.18)
    if not await shop_leg(room,KEY_W,-4.62):
        return
    await look(room,0.,-.69)
    key(KEY_E,true)
    key(KEY_E,false)
    for i in 46:
        await physics_frame
    if paused or not room._offered or room._slide < .99 or room._paper == null:
        fail("Missing sample " + trade,feet.position)
        return
    await shot(room,trade+"-service")
    print("SAMPLE ",room._paper.stream.resource_path," ",room.sample_prompt())
    key(KEY_E,true)
    key(KEY_E,false)
    for i in 46:
        await physics_frame
    if room._offered or room._slide > .01:
        fail("Tray return " + trade,feet.position)
    await look(room,PI,-.14)
    if not await outward(room,-1.0):
        return
    await shot(room,trade+"-out")
    if not await outward(room,.35):
        return
    if paused or room._inside or FileAccess.get_file_as_string("user://saves/kathmandu.txt") != "KTM2:0":
        fail("Exit or save changed " + trade,feet.position)
    print("SHOP EXIT ",trade," local=",room.to_local(feet.position)," tray=",room._slide," unchanged save")

func outward(room: Node3D, target: float) -> bool:
    key(KEY_W,true)
    var reached := false
    for i in 165:
        await physics_frame
        if not feet.is_on_floor() or absf(feet.position.y-floor_at(feet.position)) > .025:
            break
        if room.to_local(feet.position).z >= target:
            reached = true
            break
    key(KEY_W,false)
    for i in 10:
        await physics_frame
    if not reached:
        fail("Exit blocked or lost contact",feet.position)
    return reached


func across(room: Node3D, code: Key, target: float) -> bool:
    key(code,true)
    var reached := false
    for i in 105:
        await physics_frame
        if not feet.is_on_floor() or absf(feet.position.y-floor_at(feet.position)) > .025:
            break
        var x := side*room.to_local(feet.position).x
        if (code == KEY_W and x >= target) or (code == KEY_S and x <= target):
            reached = true
            break
    key(code,false)
    for i in 10:
        await physics_frame
    if not reached:
        fail("Counter approach blocked or lost floor",feet.position)
    return reached
