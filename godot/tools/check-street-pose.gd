extends SceneTree
## After import: godot --headless --path godot --script res://tools/check-street-pose.gd

const POSE := preload("res://src/Kathmandu/StreetPose.gd")
const ADDRESS := Vector3(675, 0, 149)
var failed := false

func check(condition: bool, message: String) -> void:
    if not condition and not failed:
        push_error(message)
        failed = true

func _initialize() -> void:
    await process_frame
    for actor in ["Male_Adult_01", "Female_Adult_01", "Security_Male_01"]:
        test_actor(actor)
    quit(1 if failed else 0)

func test_actor(actor: String) -> void:
    var scene := (load("res://climbers/city/" + actor + ".gltf") as PackedScene).instantiate()
    root.add_child(scene)
    var rig: Skeleton3D = scene.find_children("*", "Skeleton3D", true, false)[0]
    var anim: AnimationPlayer = scene.find_children("*", "AnimationPlayer", true, false)[0]
    anim.play("Animation")
    anim.pause()
    anim.seek(anim.current_animation_length, true)
    var initial: Array[Transform3D] = []
    for bone in rig.get_bone_count():
        initial.append(rig.get_bone_pose(bone))
    var feet := [rig.find_bone("Bip01 L Foot"), rig.find_bone("Bip01 R Foot")]
    var start := [rig.get_bone_global_pose(feet[0]), rig.get_bone_global_pose(feet[1])]
    var head := rig.find_bone("Bip01 Head")
    var pose := POSE.new(rig, ADDRESS)
    var neighbour := POSE.new(rig, ADDRESS + Vector3.RIGHT)
    var previous := rig.to_global(rig.get_bone_global_pose(head).origin)
    var first := previous
    var travel := 0.0
    var peak_step := 0.0
    var different := 0
    var closures := 0
    var last := 0.0
    var seen := {}
    for frame in range(60 * 65):
        var t := frame / 60.0
        var strength := pose.blink(t)
        if strength > 0.55 and last <= 0.55:
            closures += 1
        check(strength >= 0.0 and strength <= 1.0, "Lids outside bounds")
        if absf(strength - neighbour.blink(t)) > 0.2:
            different += 1
        last = strength
        seen[pose.breathe(t)] = true
        for i in 2:
            check(rig.get_bone_global_pose(feet[i]) == start[i], actor + " foot drift")
        var now := rig.to_global(rig.get_bone_global_pose(head).origin)
        travel = maxf(travel, first.distance_to(now))
        if frame > 0:
            peak_step = maxf(peak_step, previous.distance_to(now))
        previous = now
    check(peak_step < 0.003 and travel > 0.001 and travel < 0.055, "Head jump or frozen pose")
    check(seen.size() == 4 and different > 100 and closures > 6 and closures < 30, "Variation lost")
    pose.breathe(37.0)
    var held := rig.get_bone_pose(head)
    pose.breathe(7.5)
    pose.breathe(37.0)
    check(rig.get_bone_pose(head).is_equal_approx(held), "Accumulated pose")
    pose.release()
    for bone in rig.get_bone_count():
        check(initial[bone].is_equal_approx(rig.get_bone_pose(bone)), "Pose leaked to pool")
    var reused := POSE.new(rig, ADDRESS)
    reused.breathe(37.0)
    check(rig.get_bone_pose(head).is_equal_approx(held), "Reentry lost phase")
    print(actor, " takes=", seen.size(), " blinks=", closures, " head excursion (mm)=", travel * 1000,
        " max step (mm)=", peak_step * 1000)
    scene.free()
