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
    var camera := root.get_camera_3d()
    var detail := Camera3D.new()
    detail.near = .025
    detail.cull_mask = camera.cull_mask
    current_scene.add_child(detail)
    # For the gallery hide only the CityHud overlay. Keep all 3D labels, people and props.
    for layer in current_scene.get_children():
        if layer is CanvasLayer:
            for node in layer.get_children():
                if node is Node2D and node.get_script() and node.get_script().resource_path.ends_with("CityHud.cs"):
                    node.visible = false
                    print("SHOP GALLERY HUD hidden")
    for i in [42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,11,12,13,24,25,26,37,38,39,14,9,15,59,62,0,1,2,57,58,60,61]:
        var room = current_scene.get_node("ShopRoom%d"%i)
        var label := "%02d-%s-%d" % [i,room._trade,room._layout]
        var start: Vector3 = room.to_global(Vector3(.11,0,-4.58))
        start.y = floor_at(start)+.032
        feet.position = start
        feet.velocity = Vector3.ZERO
        feet.reset_physics_interpolation()
        for tick in 18:
            await physics_frame
        var s := -1. if room._layout == 1 else 1.
        var bay: float = s * (room.half_width()-.52)
        if i in [0,1,2,57,58,59,60,61,62]:
            await close_look(detail,room,Vector3(.26,1.59,-3.98),Vector3(1.45,1.48,-7.16),49.,label+"-reserve")
        if i in [42,43,44,45,46,13,14,59]:
            await close_look(detail,room,Vector3(0,1.61,.73),Vector3(0,1.1,-4.35),68.,label+"-entrance")
        if i >= 42 and i <= 56:
            var z: float = -3.37+s*((room._layout+1)%3-1)*1.12
            await close_look(detail,room,Vector3(bay-s*1.35,1.47,z+.14),Vector3(bay-s*.17,1.15,z),49.,label+"-bench")
            camera.make_current()
            await look(room,0.,-.72)
            key(KEY_E,true)
            key(KEY_E,false)
            for tick in 90:
                await physics_frame
                if room._offered and room._slide == 1.:
                    break
            if not room._offered or room._slide < .99:
                fail("Tray failed "+label,feet.position)
            var tall: bool = i in [42,43,46]
            var eye := Vector3(.27,1.46,-4.93) if tall else Vector3(.25,1.365,-5.044)
            var target := Vector3(.126,1.205 if tall else (1.147 if i in [45,50,51,48] else 1.108),-5.466)
            if i in [47,49,52,53,54,55,56]:
                eye.y += .125
            await close_look(detail,room,eye,target,44. if tall else 41.,label+"-item")
            camera.make_current()
            key(KEY_E,true)
            key(KEY_E,false)
            for tick in 90:
                await physics_frame
                if not room._offered and room._slide == 0.:
                    break
            print("SHOP RETURN ",label," slide=",room._slide," out=",room._offered)
            if room._offered or room._slide > .01:
                fail("Tray return "+label,feet.position)
        elif i not in [0,1,2,57,58,60,61]:
            await close_look(detail,room,Vector3(-s*.33,1.61,-3.34),Vector3(bay,1.24,-3.37),56.,label+"-bench")
        if i in [43,45,11,12,13,59,62,14,15]:
            var half: float = room.half_width()-1.60
            var amount := clampi(floori((half-.765)/.181),1,6)
            var x: float = -half+.045+amount*.0905
            await close_look(detail,room,Vector3(x+.18,1.41,-4.57),Vector3(x,1.162,-5.51),52.,label+"-pack")
        camera.make_current()
        await physics_frame
    detail.queue_free()
    if FileAccess.get_file_as_string("user://saves/kathmandu.txt") != "KTM2:0":
        fail("Changed inventory",feet.position)
    Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
    print("SHOP TOUR failures=",failures)
    quit(1 if failures else 0)

func close_look(camera: Camera3D, room: Node3D, eye: Vector3, target: Vector3, fov: float, label: String):
    # The production first-person body hides the head. Move only its visual
    # out of the detached camera's shots and restore it before any input.
    var body := current_scene.get_node("Traveller") as Node3D
    var was_visible := body.visible
    body.visible = false
    camera.fov = fov
    camera.global_position = room.to_global(eye)
    camera.look_at(room.to_global(target),Vector3.UP)
    camera.reset_physics_interpolation()
    camera.make_current()
    for j in 2:
        await process_frame
    if root.get_camera_3d() != camera:
        fail("Camera changed",feet.position)
    if body.visible:
        fail("Player obscures detached camera",feet.position)
    await shot(room,label)
    body.visible = was_visible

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

