extends SceneTree
## Exercise every dressing at the narrowest permitted shell, independent of the city seed.
const ROOM = preload("res://src/Kathmandu/ShopRoom.gd")
var failures := 0

func check(ok: bool, message: String) -> void:
    if not ok:
        push_error(message)
        failures += 1

func _initialize() -> void:
    call_deferred("run")

func run() -> void:
    var peak := 0
    var samples := 0
    for trade in ROOM.TRADES:
        for layout in 3:
            var room = ROOM.new()
            var anchor: bool = trade in ["trek", "oxygen", "kirana"]
            room.build(trade, layout, 9.0 if anchor else 5.4, anchor)
            root.add_child(room)
            room.visit(Vector3(0, 1.63, -2.0), 0.1)
            var tris := 0
            var instances := 0
            for batch in room.get_node("Fittings").find_children("*", "MultiMeshInstance3D", true, false):
                var multi: MultiMesh = batch.multimesh
                tris += multi.instance_count * (multi.mesh.get_faces().size() / 3)
                instances += multi.instance_count
                for i in multi.instance_count:
                    var pose := multi.get_instance_transform(i)
                    check(pose.is_finite() and pose.basis.determinant() > 0, "Invalid " + trade + " transform")
            check(instances > 110 and tris < 95000, "%s #%d: %d pieces, %d tris" % [trade,layout,instances,tris])
            peak = maxi(peak, tris)
            check(room.find_children("*","OmniLight3D",true,false).size() == 1, "Light count")
            for shape in room.find_children("*","CollisionShape3D",true,false):
                if shape.shape is BoxShape3D:
                    var bounds: AABB = (room.global_transform.affine_inverse() * shape.global_transform) * AABB(-shape.shape.size / 2, shape.shape.size)
                    check(not bounds.intersects(AABB(Vector3(-0.65,0.12,-4.75),Vector3(1.3,1.9,5.25))), "Blocked aisle " + trade)
            room.visit(Vector3(0,1.63,92), 0.1)
            check(not room.get_node("Fittings").visible, "Distant stock still visible")
            room.visit(Vector3(0,1.63,2), 0.1)
            check(room.get_node("Fittings").visible, "Stock did not return")
            room.free()
            samples += 1
    print("ROOM CHECK layouts=",samples," peak fitting triangles=",peak," failures=",failures)
    quit(1 if failures else 0)
