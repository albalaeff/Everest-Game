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
    # Keep the live pedestrians and move to the doorway after they pass.
    for i in [34,31,41]:
        var room = current_scene.get_node("ShopRoom%d"%i)
        var key_name := "%02d-%s-%d" % [i,room._trade,room._layout]
        await place(room,.05,1.45,0.,-.115,key_name+"-street")
        for tick in 110:
            await physics_frame
        await shot(room,key_name+"-pause")
        await place(room,-.06,.51,0.,-.11,key_name+"-door")
        await place(room,.05,-1.29,0.,-.175,key_name+"-aisle")
    await place(current_scene.get_node("ShopRoom25"),-.32,-2.25,PI*.5,-.135,"collection")
    await place(current_scene.get_node("ShopRoom38"),.32,-2.14,-PI*.5,-.14,"consultation")
    await place(current_scene.get_node("ShopRoom41"),0.,-3.37,-PI*.5,-.39,"cold-cases")
    await place(current_scene.get_node("ShopRoom55"),.82,3.83,.19,.065,"mountain-tea")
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

