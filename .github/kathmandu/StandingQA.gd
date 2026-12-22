extends SceneTree
# Disposable hosted observer. It reads the unmodified arrival scene without input.
const TICKS := 480
const RATE := 60
const POINTS := [Vector2(675, 149), Vector2(674, 153)]
var folder := OS.get_environment("STANDING_OUT")
var tick := -1
var start_us := 0
var images := 0
var draws := 0
var failed := false

class Witness:
    var body: CharacterBody3D
    var rig: Skeleton3D
    var model: Node3D
    var head: int
    var left: int
    var right: int
    var lids := PackedInt32Array()
    var gaps := PackedFloat32Array()
    var origin: Transform3D
    var first_head: Vector3
    var last_head: Vector3
    var first_left: Transform3D
    var first_right: Transform3D
    var excursion := 0.0
    var jump := 0.0
    var blink := 0.0
    var closures := 0

    func bind(city: Node, point: Vector2) -> bool:
        for actor in city.get_children():
            if actor is CharacterBody3D and actor.collision_layer == 16 and actor.visible:
                if Vector2(actor.position.x, actor.position.z).distance_to(point) < 0.01:
                    if body != null:
                        return false
                    body = actor
        if body == null:
            return false
        var skeletons := body.find_children("*", "Skeleton3D", true, false)
        if skeletons.size() != 1:
            return false
        rig = skeletons[0]
        for child in body.get_children():
            if child is Node3D and child.is_ancestor_of(rig):
                model = child
        if model == null or not model.is_visible_in_tree():
            return false
        origin = model.global_transform
        head = rig.find_bone("Bip01 Head")
        left = rig.find_bone("Bip01 L Foot")
        right = rig.find_bone("Bip01 R Foot")
        if mini(head, mini(left, right)) < 0:
            return false
        for side in ["L", "R"]:
            var top := rig.find_bone("Bip01 " + side + "EyeBlinkTop")
            var bottom := rig.find_bone("Bip01 " + side + "EyeBlinkBottom")
            if mini(top, bottom) < 0 or rig.get_bone_parent(top) != rig.get_bone_parent(bottom):
                return false
            var gap := rig.get_bone_rest(top).origin.distance_to(rig.get_bone_rest(bottom).origin)
            if gap < 0.00001:
                return false
            gaps.append(gap)
            lids.append(top)
            lids.append(bottom)
        first_head = world(head).origin
        last_head = first_head
        first_left = world(left)
        first_right = world(right)
        print("STANDING ACTOR ", point, " ", model.scene_file_path, " head ", first_head,
            " root ", origin, " feet ", first_left, " ", first_right)
        return true

    func world(bone: int) -> Transform3D:
        return rig.global_transform * rig.get_bone_global_pose(bone)

    func sample() -> bool:
        if not is_instance_valid(rig) or not model.is_visible_in_tree() or model.global_transform != origin:
            return false
        var here := world(head).origin
        if not here.is_finite() or world(left) != first_left or world(right) != first_right:
            return false
        excursion = maxf(excursion, here.distance_to(first_head))
        jump = maxf(jump, here.distance_to(last_head))
        last_head = here
        var previous := blink
        for i in 2:
            var top := rig.get_bone_pose_position(lids[2 * i])
            var bottom := rig.get_bone_pose_position(lids[2 * i + 1])
            var amount := 1.0 - top.distance_to(bottom) / gaps[i]
            if not is_finite(amount) or amount < -0.001 or amount > 1.001:
                return false
            if i == 0:
                blink = amount
            elif absf(blink - amount) > 0.001:
                return false
        if blink > 0.55 and previous <= 0.55:
            closures += 1
        return true

    func trace() -> String:
        return "%.7f %.7f %.7f %.6f" % [last_head.x, last_head.y, last_head.z, blink]

    func report() -> bool:
        print("STANDING RESULT ", body.position, " excursion_mm=", excursion * 1000,
            " peak_step_mm=", jump * 1000, " closures=", closures, " feet_and_root_unchanged=true")
        return excursion > 0.0005 and excursion < 0.055 and jump < 0.003 and closures >= 1 and closures <= 5

func fail(reason: String) -> void:
    failed = true
    push_error("STANDING FAIL " + reason)
    quit(1)

func capture() -> void:
    if failed or tick < 0:
        return
    draws += 1
    print("STANDING DRAW ", draws, " ", tick, " ", Time.get_ticks_usec() - start_us)
    if images == 0 or (images == 1 and tick >= TICKS / 2):
        var image := root.get_texture().get_image()
        if image == null or image.is_empty() or image.save_png(folder.path_join("arrival%d.png" % images)) != OK:
            fail("arrival view")
            return
        print("STANDING VIEW ", images, " tick=", tick, " ", image.get_size())
        images += 1

func _initialize() -> void:
    await process_frame
    var profile := OS.get_environment("STANDING_PROFILE")
    if folder.is_empty() or profile.is_empty() or OS.get_user_data_dir().get_file() != profile:
        return fail("expected disposable runner profile")
    if DirAccess.dir_exists_absolute("user://saves") or not OS.get_environment("EVEREST_KTM_CHECK").is_empty():
        return fail("unexpected saves or city driver")
    if Engine.physics_ticks_per_second != RATE or Engine.time_scale != 1.0:
        return fail("unexpected simulation timing")
    if change_scene_to_file("res://scenes/kathmandu.tscn") != OK:
        return fail("opening arrivals")
    await scene_changed
    for i in 4:
        await physics_frame
    var feet := current_scene.get_node_or_null("OnFoot") as CharacterBody3D
    if feet == null or Vector2(feet.position.x, feet.position.z).distance_to(Vector2(683, 150.65)) > 0.05:
        return fail("wrong arrival state")
    var witnesses: Array[Witness] = []
    for point in POINTS:
        var actor := Witness.new()
        if not actor.bind(current_scene, point):
            return fail("missing or ambiguous actor at " + str(point))
        witnesses.append(actor)
    var first_tick := Engine.get_physics_frames()
    start_us = Time.get_ticks_usec()
    print("STANDING BEGIN ", RenderingServer.get_video_adapter_name(), " tick=", first_tick, " physics_hz=", RATE)
    print("STANDING FORMAT tick physics_frame wall_us gx gy gz guard_blink nx ny nz neighbour_blink")
    RenderingServer.frame_post_draw.connect(capture)
    var apart := 0
    for i in range(TICKS + 1):
        if i > 0:
            await physics_frame
        tick = i
        var frame := Engine.get_physics_frames()
        if failed or paused or frame != first_tick + tick:
            return fail("paused or skipped physics tick " + str(tick))
        for actor in witnesses:
            if not actor.sample():
                return fail("root, foot, head or lid state at " + str(actor.body.position) + " tick " + str(tick))
        if absf(witnesses[0].blink - witnesses[1].blink) > 0.2:
            apart += 1
        print("STANDING SAMPLE ", tick, " ", frame, " ", Time.get_ticks_usec() - start_us,
            " ", witnesses[0].trace(), " ", witnesses[1].trace())
    RenderingServer.frame_post_draw.disconnect(capture)
    for actor in witnesses:
        if not actor.report():
            return fail("motion bounds at " + str(actor.body.position))
    if apart < 3 or images != 2 or draws < 2:
        return fail("synchronous or missing motion or incomplete capture")
    print("STANDING END simulated_s=8 wall_us=", Time.get_ticks_usec() - start_us,
        " draws=", draws, " different_blink_ticks=", apart)
    print("STANDING COMPLETE")
    quit(0)
