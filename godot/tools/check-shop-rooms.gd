extends SceneTree
## Exercise every dressing at the narrowest permitted shell, independent of the city seed.
const ROOM = preload("res://src/Kathmandu/ShopRoom.gd")
# What a card has to draw with every good at its finest, which it never is: engine-made levels of
# detail and each batch's own distance bring a view of a room down to 30,000 to 180,000.
# Batches count draws; the goods share two materials. Only what is drawn close up counts: the
# coarser fruit and the plain blocks that stand in farther off (visibility_range_begin) replace it.
const MOST_TRIANGLES := 2700000
const MOST_BATCHES := 150
var failures := 0

func submitted(node: Node3D) -> int:
    var triangles := 0
    for batch in node.find_children("*","MultiMeshInstance3D",true,false):
        if batch.is_visible_in_tree():
            var multi: MultiMesh = batch.multimesh
            triangles += multi.instance_count * (multi.mesh.get_faces().size() / 3)
    return triangles

func check(ok: bool, message: String) -> void:
    if not ok:
        push_error(message)
        failures += 1

# Check the assembled room, including the actual library meshes and the clear
# strip between the island and the fitting, return or grain bay.
func check_expedition(room: Node3D, trade: String, layout: int) -> void:
    var side := 1 if trade == "trek" else -1
    var good: String = {"trek":"boots", "oxygen":"cylinder", "kirana":"sack_jute"}[trade]
    const Kit = preload("res://src/Kathmandu/ShopKit.gd")
    var target: Mesh = Kit._goods[good].mesh
    var aisle := AABB(Vector3(side*2.05-.65,.10,-4.95),Vector3(1.30,1.9,3.35))
    var label := "%s #%d" % [trade,layout]
    var supports: Array[AABB] = []
    var goods: Array[AABB] = []
    for shape in room.find_children("*","CollisionShape3D",true,false):
        if shape.shape is BoxShape3D:
            var contact: AABB = shape.transform * AABB(-shape.shape.size/2,shape.shape.size)
            check(not contact.intersects(aisle), "Blocked work aisle " + label)
    for batch in room.find_children("*","MultiMeshInstance3D",true,false):
        if not batch.is_visible_in_tree() or batch.visibility_range_begin > 0.:
            continue
        var multi: MultiMesh = batch.multimesh
        if multi.mesh != target and not multi.mesh is BoxMesh:
            continue
        var local: Transform3D = room.global_transform.affine_inverse() * batch.global_transform
        for i in multi.instance_count:
            var box := (local * multi.get_instance_transform(i)) * multi.mesh.get_aabb()
            var centre := box.get_center()
            if centre.x * side < 2.8 or centre.z < -5.12 or centre.z > -1.62:
                continue
            if multi.mesh == target:
                goods.append(box)
            else:
                supports.append(box)
    var levels := {}
    for item in goods:
        var foot := item.get_center()
        foot.y = item.position.y
        var supported := false
        for board in supports:
            if absf(board.end.y-foot.y) < .006 and board.grow(.006).has_point(foot):
                supported = true
                break
        check(supported, "Unsupported " + good + " in " + label)
        levels[roundi(foot.y*10)] = true
    print("SHOP BAY ", label, " ", good, "=", goods.size(), " levels=", levels.size())
    check(goods.size() >= 6 and levels.size() >= 2, "Missing stocked work bay " + label)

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
            var batches := 0
            for batch in room.find_children("*", "MultiMeshInstance3D", true, false):
                if batch.visibility_range_begin > 0.:
                    continue
                batches += 1
                if not room.get_node("Fittings").is_ancestor_of(batch):
                    continue
                var multi: MultiMesh = batch.multimesh
                tris += multi.instance_count * (multi.mesh.get_faces().size() / 3)
                instances += multi.instance_count
            print(trade," #",layout,": ",instances," pieces, ",tris," triangles, ",batches," batches")
            check(instances > 300 and tris < MOST_TRIANGLES, "%s #%d: %d pieces, %d tris" % [trade,layout,instances,tris])
            check(batches < MOST_BATCHES, "%s #%d: %d batches" % [trade,layout,batches])
            peak = maxi(peak, tris)
            check(room.find_children("*","OmniLight3D",true,false).size() == 1, "Light count")
            for shape in room.find_children("*","CollisionShape3D",true,false):
                if shape.shape is BoxShape3D:
                    var bounds: AABB = (room.global_transform.affine_inverse() * shape.global_transform) * AABB(-shape.shape.size / 2, shape.shape.size)
                    check(not bounds.intersects(AABB(Vector3(-0.65,0.12,-4.75),Vector3(1.3,1.9,5.25))), "Blocked aisle " + trade)
            if not anchor:
                var work := 0
                for child in room.get_node("Fittings").get_children():
                    if child is MultiMeshInstance3D:
                        work += child.multimesh.instance_count
                check(work > 35, "%s #%d: missing workstation" % [trade,layout])
            if anchor:
                check_expedition(room,trade,layout)
                room.paid(600)
                room.visit(Vector3(1.,1.63,-4.8),.44)
                check(room._drawer.position.z < -5.84 and room._readout.text == "NPR  600","Sale not reflected")
                room.visit(Vector3(1.,1.63,-4.8),2.1)
                check(is_equal_approx(room._drawer.position.z,-5.75),"Register did not close")
            else:
                var counter := Vector3(.1,1.63,-4.73)
                room.inspect_sample(counter)
                room.visit(counter,.61)
                check(room._sample.position.z > -5.5,"Tray did not move")
                room.visit(Vector3(0,1.63,-1.2),.61)
                check(is_equal_approx(room._sample.position.z,-5.91),"Tray left extended")
            room.schedule(3)
            room.shutter(Vector3(0,0,-1),4.)
            check(not room.closed(),"Closed on visitor")
            room.shutter(Vector3(0,0,4),1.5)
            room.shutter(Vector3(0,0,.92),1.0)
            check(not room.closed(),"Closing on approach")
            room.shutter(Vector3(0,0,4),4.)
            check(room.closed() != anchor,"Trading hours")
            if not anchor:
                check(room._shutter.collision_layer == 1, "Closed contact")
            room.schedule(450)
            room.shutter(Vector3(0,0,4),4.)
            check(not room.closed(),"Morning opening")
            room.set_conditions(true,true,false)
            room.visit(Vector3(0,1.63,.40),.1)
            room.visit(Vector3(0,1.63,-.24),.4)
            room.visit(Vector3(0,1.63,-1.2),4.)
            check(room._tracks.visible and room._rpm == 0. and not room._lamp.visible,"Rain or power-cut state")
            room.set_conditions(true,false,true)
            room.visit(Vector3(0,1.63,-1.2),.5)
            room.visit(Vector3(0,1.63,-1.2),.2)
            check(room._lamp.visible and room._lamp.light_energy > 2. and room._rpm > 0.,"Restore")
            room.visit(Vector3(0,1.63,92), 0.1)
            check(not room.get_node("Fittings").visible, "Distant stock still visible")
            check(submitted(room) in range(1,601), "Missing or excessive far proxy")
            room.visit(Vector3(0,1.63,2), 0.1)
            check(room.get_node("Fittings").visible, "Stock did not return")
            room.free()
            samples += 1
    print("ROOM CHECK layouts=",samples," peak fitting triangles=",peak," failures=",failures)
    quit(1 if failures else 0)
