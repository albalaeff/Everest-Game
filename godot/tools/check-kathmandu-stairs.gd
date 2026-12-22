# Hosted, isolated architecture probe. Normal controls, default west-facing
# heading and the actual hill surface, at normal 60 Hz simulation speed.
extends SceneTree

func _initialize():
    if OS.has_environment("EVEREST_KTM_CHECK") or Engine.time_scale != 1.0 or Engine.physics_ticks_per_second != 60:
        quit(1)
        return
    walk.call_deferred()

func key(code: Key, pressed: bool):
    var event := InputEventKey.new()
    event.keycode = code
    event.physical_keycode = code
    event.pressed = pressed
    Input.parse_input_event(event)
    Input.flush_buffered_events()

func walk():
    if change_scene_to_file("res://scenes/kathmandu.tscn") != OK:
        quit(1)
        return
    await scene_changed
    await physics_frame
    await physics_frame
    # The stair walk starts after airport pickup. A fresh arrival is still
    # pulling a case whose caster heights follow the street below this hill.
    if not current_scene.call("PrepareStairWalk"):
        push_error("Could not stage a return visit")
        quit(1)
        return
    var feet := current_scene.get_node("OnFoot") as CharacterBody3D
    var space := feet.get_world_3d().direct_space_state
    var start := Vector3(-667.96, 0, -154.03)
    var ground := space.intersect_ray(PhysicsRayQueryParameters3D.create(start + Vector3.UP*30, start - Vector3.UP*30, 2))
    if ground.is_empty():
        push_error("No support at the east stair")
        quit(1)
        return
    feet.position = ground.position + Vector3.UP*.055
    feet.velocity = Vector3.ZERO
    feet.reset_physics_interpolation()
    for i in 12:
        await physics_frame
    var begin := Time.get_ticks_msec()
    var ticks := 0
    var worst_step := 0.0
    var previous := feet.position
    var low := previous.y
    for direction in [KEY_W, KEY_S]:
        var up: bool = direction == KEY_W
        key(direction, true)
        var reached := false
        for i in 1080:
            await physics_frame
            ticks += 1
            var p := feet.position
            worst_step = maxf(worst_step,absf(previous.y-p.y))
            if not feet.is_on_floor() or worst_step > .085 or absf(p.z-start.z) > .27:
                push_error("Lost step or support at " + str(p) + " after " + str(previous))
                key(direction, false)
                quit(1)
                return
            previous = p
            if (up and p.x < -690) or (not up and p.x > -668.2):
                reached = true
                break
        key(direction, false)
        for i in 20:
            await physics_frame
            ticks += 1
        previous = feet.position
        print("KTM EAST STAIR up=",up," at=",previous," rise=",previous.y-low)
        if not reached or not feet.is_on_floor() or (up and previous.y-low < 7) or (not up and absf(previous.y-low) > .12):
            push_error("Incomplete east stair passage at " + str(previous))
            quit(1)
            return
    print("KTM EAST STAIR COMPLETE ticks=",ticks," elapsed_ms=",Time.get_ticks_msec()-begin," max_step_m=",worst_step)
    quit(0)
