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
    print("Checking shop clearances")
    for id in range(3,63):
        var shop = current_scene.get_node("ShopRoom%d"%id)
        print("SHOP PLOT ",id," ",shop._trade," ",shop.position," ",2*shop.half_width())
    for room in current_scene.find_children("ShopRoom*", "Node3D", false, false):
        var shape := BoxShape3D.new()
        shape.size = Vector3(room.half_width()*2-.58,2.26,7.41)
        var box := PhysicsShapeQueryParameters3D.new()
        box.shape = shape
        box.collision_mask = 1
        box.transform = room.global_transform * Transform3D(Basis.IDENTITY,Vector3(0,1.43,-4.))
        box.exclude = [room._solid.get_rid()]
        for hit in space.intersect_shape(box,32):
            var collider = hit.collider
            var index: int = hit.shape
            var own: int = collider.shape_find_owner(index)
            var tr: Transform3D = room.global_transform.affine_inverse()*collider.global_transform*collider.shape_owner_get_transform(own)
            var thing = collider.shape_owner_get_shape(own,0)
            print("WALL ",room.name," ",collider.get_path()," ",index, " ",tr.origin," ",thing," ",thing.get("size"))
    Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
    print("SHOP COVERAGE failures=",failures)
    quit(1 if failures else 0)
