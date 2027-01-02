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

# Read the CPU placements before flush. Godot's headless renderer can
# count MultiMesh instances but it cannot return their transforms.
func check_expedition(room: ROOM, trade: String, layout: int) -> void:
    const Kit = preload("res://src/Kathmandu/ShopKit.gd")
    const Expedition = preload("res://src/Kathmandu/ShopExpedition.gd")
    var side := 1 if trade == "trek" else -1
    var good: String = {"trek":"boots", "oxygen":"cylinder", "kirana":"sack_jute"}[trade]
    var label := "%s #%d" % [trade,layout]
    var aisle := AABB(Vector3(side*2.05-.65,.10,-4.95),Vector3(1.30,1.9,3.35))
    var contacts := 0
    for shape in room._solid.get_children():
        var box: AABB = shape.transform * AABB(-shape.shape.size/2,shape.shape.size)
        check(not box.intersects(aisle), "Blocked work aisle " + label)
        if box.get_center().x*side > 2.8 and absf(box.get_center().z+3.37) < 1.6:
            contacts += 1
    check(contacts == 7, "Missing fitted contacts " + label)

    var parent := Node3D.new()
    var frame := Kit.new(parent,105.)
    var detail := Kit.new(parent,38.)
    Expedition.new().build(frame,detail,trade,layout)
    var supports := frame.placed()
    var goods: Array[AABB] = []
    var levels := {}
    var bay := AABB(Vector3(-1.76,0,-.315),Vector3(3.52,2.72,1.50))
    for place in supports + detail.placed():
        var item: AABB = place[1]
        check(bay.encloses(item), "Outside work bay %s %s %s" % [label,place[0],item])
        if place[0] != good:
            continue
        var foot := item.get_center()
        foot.y = item.position.y
        var supported := false
        for piece in supports:
            var board: AABB = piece[1]
            if absf(board.end.y-foot.y) < .006 and board.grow(.006).has_point(foot):
                supported = true
                break
        check(supported, "Unsupported " + good + " in " + label)
        for other in goods:
            check(not other.intersects(item), "Overlapping " + good + " in " + label)
        goods.append(item)
        levels[roundi(foot.y*10)] = true
    if trade == "kirana":
        var scales := 0
        for piece in detail.placed():
            if piece[0] == "scale":
                scales += 1
                var surface: AABB = piece[1]
                check(absf(surface.get_center().x - (1-layout)*1.098 + .196) < .03,
                    "Scale does not follow the weighing desk " + label)
        check(scales == (0 if layout == 2 else 1),"Wrong weighing bay " + label)
    parent.free()
    # Count only the bay's real models in the assembled room. Window stock
    # lives below Stock and distant substitutions have a positive range start.
    var actual := 0
    for batch in room.get_node("Fittings").get_children():
        if batch is MultiMeshInstance3D and batch.visible and batch.visibility_range_begin == 0.:
            if batch.multimesh.mesh == Kit._goods[good].mesh:
                actual += batch.multimesh.instance_count
    print("SHOP BAY ", label, " ", good, "=", actual, " levels=", levels.size())
    check(actual == goods.size() and actual >= 6 and levels.size() >= 2, "Missing stocked work bay " + label)

# The top and seller's side must remain clear for the real till and drawer.
# Both display openings need supported, distinct merchandise inside the front.
func check_counter(trade: String) -> void:
    const Kit = preload("res://src/Kathmandu/ShopKit.gd")
    const Counter = preload("res://src/Kathmandu/ShopCounter.gd")
    var parent := Node3D.new()
    var frame := Kit.new(parent,105.)
    var detail := Kit.new(parent,38.)
    Counter.new().build(frame,detail,trade)
    var shell := frame.placed()
    var recess := AABB(Vector3(-2.42,.12,.001),Vector3(4.84,.803,.457))
    var sides := {}
    var expected: String = {"trek":"helmet","oxygen":"case_hard","kirana":"jar_big"}[trade]
    var packed: Array[AABB] = []
    for piece in detail.placed():
        if not piece[0]:
            continue
        var box: AABB = piece[1]
        check(recess.encloses(box),"Outside counter recess %s %s" % [trade,box])
        for other in packed:
            check(not box.intersects(other),"Overlapping counter stock " + trade)
        packed.append(box)
        var foot := box.get_center()
        foot.y = box.position.y
        var supported := false
        for part in shell:
            var board: AABB = part[1]
            if absf(board.end.y-foot.y) < .003 and board.grow(.003).has_point(foot):
                supported = true
                break
        check(supported,"Unsupported counter stock " + trade)
        if piece[0] == expected:
            sides[signf(foot.x)] = true
    check(sides.has(-1.) and sides.has(1.),"Missing counter display " + trade)
    print("SHOP COUNTER ", trade, " pieces=", packed.size())
    parent.free()

# Use the narrowest site and the same kit transforms as the production wall.
# Check the real contacts as well as the unbatched stock bearing on the joinery.
func check_bay(room: ROOM, trade: String, layout: int) -> void:
    const Kit = preload("res://src/Kathmandu/ShopKit.gd")
    const Market = preload("res://src/Kathmandu/ShopMarket.gd")
    const Dining = preload("res://src/Kathmandu/ShopDining.gd")
    const Service = preload("res://src/Kathmandu/ShopService.gd")
    var service := trade in Service.LIGHTS
    var food := trade in Dining.LIGHTS
    var label := "%s #%d" % [trade,layout]
    var side := -1 if layout == 1 else 1
    var parent := Node3D.new()
    var frame := Kit.new(parent,105.)
    var detail := Kit.new(parent,38.)
    if service:
        Service.new().furnish(frame,detail,trade,layout)
    elif food:
        Dining.new().furnish(frame,detail,trade,layout)
    else:
        Market.new().furnish(frame,detail,trade,layout)
    var supports := frame.placed()
    var limits := AABB(Vector3(-1.76,0,-.351),Vector3(3.52,2.70,1.471))
    var signature: String = {"books":"map_folded","produce":"nanglo","craft":"bowl_sing",
        "momo":"bottle_drink","tea":"tea_glass","mithai":"sweet_box",
        "mobile":"phone","barber":"towel_fold","pharmacy":"medicine_box",
        "tailor":"cone","textile":"shawl_fold","butcher":"price_card","cafe":"cup_dry"}[trade]
    var packed: Array[AABB] = []
    var counts := {}
    for piece in supports + detail.placed():
        var name_: String = piece[0]
        var box: AABB = piece[1]
        check(limits.encloses(box),"Outside market bay %s %s %s" % [label,name_,box])
        if not name_:
            continue
        counts[name_] = counts.get(name_,0)+1
        for other in packed:
            check(not box.intersects(other),"Stock overlap %s %s %s" % [label,name_,box])
        packed.append(box)
        if name_ in Market.Stock.MASKS or name_ == "shawl_hang":
            continue
        var foot := box.get_center()
        foot.y = box.position.y
        var supported := false
        for part in supports:
            var board: AABB = part[1]
            if absf(board.end.y-foot.y) < .007 and board.grow(.007).has_point(foot):
                supported = true
                break
        check(supported,"Unsupported %s %s %s" % [label,name_,foot])
    var actual := 0
    for batch in room._fittings.get_children():
        if batch is MultiMeshInstance3D and batch.visibility_range_begin == 0.:
            if batch.multimesh.mesh == Kit._goods[signature].mesh:
                actual += batch.multimesh.instance_count
    check(actual == counts.get(signature,0) and actual >= 5,"Missing stock " + label)
    if trade == "produce":
        check(counts.get("scale",0) == 1 and not detail._heaps.is_empty(),"Missing weigh station or crops " + label)
    if trade == "textile":
        check(counts.get("shawl_hang",0) == [9,9,6][layout] and counts.get("bolt_flat",0) == [0,0,36][layout],
            "Missing handloom display " + label)
    if trade == "cafe":
        check(counts.get("book",0) == [12,0,0][layout] and counts.get("tray_croissant",0) == [0,2,0][layout]
            and counts.get("radio",0) == [0,0,1][layout], "Missing cafe fittings " + label)
    if trade == "tailor":
        check(counts.get("sewing",0) == (2 if layout == 2 else 1),"Missing sewing station " + label)
    if trade == "butcher":
        check(counts.get("scale",0) == 1 and counts.get("price_card",0) == 12 and counts.get("chicken",0) == 12
            and counts.get("cuts",0) == 4 and counts.get("sausages",0) == 6, "Missing cold case or scale " + label)
    if service:
        var required: Dictionary = {
            "barber":{"chair":[2,1,1][layout],"washbasin":[0,0,1][layout],
                "clippers":[2,1,1][layout],"chair_wood":[0,1,0][layout]},
            "mobile":{"pane":[0,1,0][layout],"phone":6},
            "pharmacy":{}
        }[trade]
        for item in required:
            check(counts.get(item,0) == required[item], "Service equipment %s %s" % [label,item])
        if trade == "pharmacy":
            check(counts.get("medicine_box",0) >= 36 and counts.get("syrup",0) >= 4 and counts.get("pills",0) >= 4,
                "Dispensary stock " + label)
        if trade == "mobile":
            check(counts.get("card_case",0) >= 3 and counts.get("charger",0) >= 2,"Repair stock " + label)
        check(is_equal_approx(room._lamp.position.z,-3.37+side*Service.station(layout)),"Station light " + label)
    if food:
        var required: Dictionary = {
            "momo":{"steamer":1,"wok":1,"thali":1,"momo_plate":1},
            "tea":{"kettle":1,"radio":1,"tea_glass":6,"jar_big":6},
            "mithai":{"scale":1,"sweet_box":21,"price_card":18},
            "cafe":{"espresso":1,"grinder":1},
        }[trade]
        for item in required:
            check(counts.get(item,0) == required[item],"Service stock %s %s" % [label,item])
        if trade == "mithai":
            for item in Dining.TRAYS:
                check(counts.get("tray_"+item,0) > 0,"Missing tray %s %s" % [label,item])
        elif trade in ["momo","tea"]:
            var outlet: Vector3 = room._steam.position
            var source := Dining.steam(trade,layout)
            check(is_equal_approx(outlet.z,-3.37+side*source.x) and is_equal_approx(outlet.y,source.y)
                and is_equal_approx(side*outlet.x,room.half_width()-.52-source.z),"Misplaced steam " + label)
        check(is_equal_approx(room._lamp.position.z,-3.37+side*Dining.station(layout)),"Task light alignment " + label)
    var edges: Array = Market.CABINETS if food or service else Market.JOINTS[trade]
    var fronts := frame.front_depths(edges)
    var fine := detail.front_depths(edges)
    var near := -INF
    var far := INF
    var recess := 0.
    for i in fronts.size():
        var span: float = edges[i+1]-edges[i]
        var z: float = -3.37+side*(edges[i]+span*.5)
        var depth := maxf(fronts[i],fine[i])
        near = maxf(near,depth)
        if depth < far:
            recess = edges[i]+span*.5
        far = minf(far,depth)
        var edge := room.half_width()-.52-depth
        check(edge > 1.08, "Narrow browsing space " + label)
        var fitted := false
        for shape in room._solid.get_children():
            var size: Vector3 = shape.shape.size
            if is_equal_approx(size.z,span) and absf(shape.position.z-z) < .001:
                fitted = absf(side*shape.position.x-size.x*.5-edge) < .002
                if fitted:
                    break
        check(fitted,"Incorrect bay contact %s section %d" % [label,i])
    check(near-far > .15,"No approach recess " + label)
    if trade in ["textile","tailor","butcher","cafe"]:
        check(absf(recess-Dining.station(layout)) < .04,"Misplaced worktop recess " + label)
    # A 64 cm corridor accommodates the 59.2 cm player across the approach.
    # Sweep from the centre aisle to within 4 cm of the inset front.
    if trade != "books":
        var offset: float = [ -1.108,1.108,0. ][layout] if trade == "produce" else 0.
        if food or service or trade in ["textile","tailor","butcher"]:
            offset = recess
        var reach := room.half_width()-.52-far-.04
        var lane := AABB(Vector3(minf(0.,side*reach),.10,-3.37+side*offset-.32),Vector3(reach,1.9,.64))
        for shape in room._solid.get_children():
            var box: AABB = shape.transform * AABB(-shape.shape.size/2,shape.shape.size)
            check(not box.intersects(lane),"Blocked inset " + label)
    var lights := Service.LIGHTS if service else (Dining.LIGHTS if food else Market.LIGHTS)
    check(room._lamp.position.x*side > .5 and room._lamp.light_color.is_equal_approx(Color(lights[trade])), "Task lighting " + label)
    print("SHOP FOOD " if food else "SHOP MARKET ",label," ",counts," projection=",far,"..",near)
    parent.free()

func check_local(room: ROOM, trade: String, layout: int) -> void:
    const Kit = preload("res://src/Kathmandu/ShopKit.gd")
    const Local = preload("res://src/Kathmandu/ShopLocal.gd")
    var label := "%s #%d" % [trade,layout]
    var parent := Node3D.new()
    var frame := Kit.new(parent,105.)
    var detail := Kit.new(parent,66.)
    var stock := Local.new()
    stock.furnish(frame,detail,trade,layout)
    var all := frame.placed()+detail.placed()
    var goods: Array[AABB] = []
    var present := {}
    for record in all:
        var name_: String = record[0]
        if name_.is_empty():
            continue
        var item: AABB = record[1]
        present[name_] = true
        var foot := item.get_center()
        foot.y = item.position.y
        var supported := false
        for other in all:
            var below: AABB = other[1]
            if absf(below.end.y-foot.y)<.002 and below.grow(.002).has_point(foot):
                supported = true
                break
        check(supported, "Floating %s in %s at %s" % [name_,label,item])
        check(AABB(Vector3(-1.75,0,-.25),Vector3(3.5,2.24,.87)).encloses(item),"Beyond bench "+label)
        for other in goods:
            check(not other.intersects(item.grow(-.0005)), "Overlap %s %s at %s with %s" % [label,name_,item,other])
        goods.append(item)
    for good in Local.STOCK[trade]:
        check(present.has(good),"Missing %s in %s" % [good,label])
        check(Kit._goods[good].mesh.get_faces().size() >= 7500, "Missing close detail "+good)
    var expected: Mesh = Kit._goods[Local.sample(trade,layout)+"_fine"].mesh
    var has_fine := false
    for child in room._sample.get_children():
        if child is MultiMeshInstance3D and child.multimesh.mesh == expected:
            has_fine = true
    check(has_fine and expected.get_faces().size() >= 30000,"Missing detailed tray model "+label)
    var tray := Kit.new(parent,19.)
    stock.tray(tray,trade,layout)
    var sample: Array = tray.placed()[0]
    check(sample[0] == Local.sample(trade,layout) and room.sample_prompt().ends_with(Local.NAMES[sample[0]]),
        "Wrong sample "+label)
    check(AABB(Vector3(-.279,.035,-.21),Vector3(.558,.46,.40)).encloses(sample[1]),"Off tray "+label)
    check(absf(sample[1].position.y-.036)<.0002,"Floating sample "+label)
    print("SHOP LOCAL ",label," items=",goods.size()," sample=",sample[0])
    parent.free()

# Wide supplier sites have space between the delivery sheet and fuse box.
func check_reserve(trade: String, layout: int) -> void:
    var parent := Node3D.new()
    check(ROOM.Expedition.reserve_width(trade,2.7) == 0., "Rack in a narrow shop")
    for half in [3.38,4.50]:
        var width := ROOM.Expedition.reserve_width(trade,half)
        var kit := ROOM.Kit.new(parent,66.)
        ROOM.Expedition.new().reserve(kit,trade,layout,width)
        var all := kit.placed()
        var goods: Array[AABB] = []
        for record in all:
            var item: AABB = record[1]
            check(item.position.x > 2.04 and item.end.x < half-.48,"Reserve beyond wall "+trade)
            if record[0] == "":
                continue
            var supported := false
            for other in all:
                var below: AABB = other[1]
                if other[0] == "" and absf(below.end.y-item.position.y) < .001:
                    var foot := item.get_center()
                    foot.y = item.position.y
                    supported = supported or below.grow(.001).has_point(foot)
            check(supported and item.end.y < 1.985,"Reserve off ledge "+trade)
            for placed in goods:
                check(not placed.intersects(item),"Overlapping reserve "+trade)
            goods.append(item)
        check(goods.size() >= (1 if half < 4. else 3),"Missing reserve "+trade)
    parent.free()

# Test real package extents including foil seams, custom scaling and yaw. The counter
# varies with the room width, so check both its narrow and fully stocked ends.
func check_parcels(trade: String, layout: int) -> void:
    var label := "%s #%d" % [trade,layout]
    var parent := Node3D.new()
    for half in [0.,1.10,2.47]:
        var kit := ROOM.Kit.new(parent,66.)
        var space: AABB
        if half == 0.:
            ROOM.Parcels.shelf(kit,trade,Vector3.ZERO,layout)
            space = AABB(Vector3(-.257,-.001,-.21),Vector3(.514,.424,.41))
        else:
            ROOM.Parcels.counter(kit,trade,layout,half)
            space = AABB(Vector3(-half,1.019,-6.17),Vector3(half-.65,.44,.94))
        var all := kit.placed()
        var packages: Array[AABB] = []
        for part in all:
            var item: AABB = part[1]
            check(space.encloses(item),"Display outside shelf or till clearance "+label)
            if part[0] == "":
                continue
            var foot := item.get_center()
            foot.y = item.position.y
            var supported := false
            for piece in all:
                var below: AABB = piece[1]
                if piece[0] == "" and absf(below.end.y-foot.y) < .001 and below.grow(.001).has_point(foot):
                    supported = true
                    break
            check(supported,"Floating package "+label)
            for other in packages:
                check(not item.intersects(other),"Overlapping packages "+label)
            packages.append(item)
        var expected := 3 if half == 0. else (2 if half == 1.10 else 11)
        check(packages.size() == expected,"Wrong package count "+label)
    parent.free()

func check_sample(room: ROOM, label: String) -> void:
    var parent := Node3D.new()
    var kit := ROOM.Kit.new(parent,19.)
    room._tray_good(kit)
    var pieces := kit.placed()
    check(pieces.size() == 1,"Expected a single supported sample " + label)
    for piece in pieces:
        var box: AABB = piece[1]
        check(AABB(Vector3(-.279,.035,-.21),Vector3(.558,.46,.40)).encloses(box)
            and absf(box.position.y-.036) < .0002, "Sample off tray " + label)
    parent.free()

# Keep all nine full supplier builds under test, then exercise the six
# narrower showroom versions that share their stock but never take payment.
func check_showroom(trade: String, layout: int) -> void:
    var label := "%s #%d" % [trade,layout]
    var room := ROOM.new()
    room.build(trade,layout,5.4,false)
    root.add_child(room)
    var buyer := Vector3(.1,1.63,-4.73)
    room.visit(buyer,.2)
    check_sample(room,label)
    check(room.can_inspect(buyer),"Missing supplier sample " + label)
    room.inspect_sample(buyer)
    room.visit(buyer,.61)
    check(room._offered and room._slide == 1.,"Could not present " + label)
    room.inspect_sample(buyer)
    room.visit(buyer,.61)
    check(not room._offered and room._slide == 0.,"Could not return " + label)
    room.paid(600)
    check(room._receipt == 0.,"Showroom accepts a payment " + label)
    check_tiers(room,label)
    room.free()

func check_tiers(room: ROOM, label: String) -> void:
    # Walk out through each threshold and back. Keep the different
    # leave / return distances, including an unloaded shell on the way in.
    for state in [
        [23,true,true,true,false], [25,false,true,true,false],
        [39,false,true,true,false], [57,false,true,true,false],
        [59,false,false,true,false], [79,false,false,true,false],
        [81,false,false,true,true], [87,false,false,false,true],
        [73,false,false,false,true], [71,false,false,false,false],
        [67,false,false,true,false], [53,false,false,true,false],
        [51,false,true,true,false], [32,false,true,true,false],
    ]:
        room.visit(Vector3(0,1.5,state[0]-3.8),.1)
        check([room._lamp.visible,room._fittings.visible,room._loaded,room._proxy.visible] == state.slice(1)
            and room._shell.visible != room._proxy.visible,"Stock tier %s at %d m" % [label,state[0]])

# Check the actual mounted prints after the room's stock has streamed in.
# Signs in the wrong bay can have a perfectly valid crop and still be wrong.
func check_prints(room: ROOM, trade: String, layout: int, used: Dictionary) -> Vector2i:
    var cost := Vector2i.ZERO
    var slots: Array[int] = []
    # Sibling copies of a print can have engine-assigned names.
    for item in room.find_children("*", "MeshInstance3D", true, false):
        var board := item as MeshInstance3D
        var paper := board.mesh as QuadMesh
        if not paper:
            continue
        var material := paper.material as ShaderMaterial
        if not material or material.shader != preload("res://shaders/counter_print.gdshader"):
            continue
        cost.x += 2 * (1 + paper.subdivide_width) * (1 + paper.subdivide_depth)
        cost.y += 1
        var uv: Vector2 = material.get_shader_parameter("tile")
        var slot := int(uv.x + uv.y*4)
        check(uv.x >= 0 and uv.x < 4 and slot >= 5 and slot < 32, "Unknown print in " + trade)
        check(board.is_visible_in_tree() and board.global_basis.determinant() > 0, "Hidden or reversed " + trade)
        used[slot] = true
        slots.append(slot)
    var subjects: Array[String] = []
    for item in room.find_children("*", "Label3D", true, false):
        var text := item as Label3D
        if trade == "books" and text.text in ["Nepal", "TREK MAPS", "Fiction"]:
            subjects.append(text.text)
        check(text.font != null and text.font.resource_path != "res://fonts/Inter.ttf", "Unstyled " + text.text)
    match trade:
        "books":
            for subject in ["Nepal", "TREK MAPS", "Fiction"]:
                check(subjects.has(subject), "Missing book section " + subject)
        "pharmacy":
            check(slots.has(24) and slots.has(5) == (layout == 1), "Wrong pharmacy notice")
        "butcher":
            check(slots.has(6+layout) and slots.has(30) and slots.has(31), "Missing meat counter prints")
        "produce":
            check(slots.has(9+layout), "Wrong produce banner")
        "trek":
            check(slots.has(12+layout), "Missing fitting room sign")
    return cost

func _initialize() -> void:
    call_deferred("run")

func run() -> void:
    var greens = load("res://src/Kathmandu/Produce.cs").new()
    for crop in 20:
        var fine: ArrayMesh = greens.Piece(crop,0,0)
        var middle: ArrayMesh = greens.Piece(crop,1,0)
        check(fine.get_faces().size() > middle.get_faces().size(), "No finer shop crop %d" % crop)
    var peak := 0
    var samples := 0
    var used := {}
    for trade in ROOM.TRADES:
        for layout in 3:
            check_parcels(trade,layout)
            var room = ROOM.new()
            var anchor: bool = trade in ["trek", "oxygen", "kirana"]
            room.build(trade, layout, 9.0 if anchor else 5.4, anchor)
            root.add_child(room)
            room.visit(Vector3(0, 1.63, -2.0), 0.1)
            var prints := check_prints(room,trade,layout,used)
            var tris := prints.x
            var instances := 0
            var batches := prints.y
            var parcels := 0
            for batch in room.find_children("*", "MultiMeshInstance3D", true, false):
                if batch.visibility_range_begin > 0.:
                    continue
                batches += 1
                if not room.get_node("Fittings").is_ancestor_of(batch):
                    continue
                var multi: MultiMesh = batch.multimesh
                if multi.mesh == ROOM.Kit._goods["folded_carton"].mesh or multi.mesh == ROOM.Kit._goods["gusset_pouch"].mesh:
                    parcels += multi.instance_count
                tris += multi.instance_count * (multi.mesh.get_faces().size() / 3)
                instances += multi.instance_count
            print(trade," #",layout,": ",instances," pieces, ",tris," triangles, ",batches," batches")
            check(instances > 300 and tris < MOST_TRIANGLES, "%s #%d: %d pieces, %d tris" % [trade,layout,instances,tris])
            check(parcels >= 3, "No printed stock on the shelves of "+trade)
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
            if trade in ROOM.Local.STOCK:
                check_local(room,trade,layout)
            elif not anchor:
                check_bay(room,trade,layout)
            if not anchor:
                check_sample(room,"%s #%d" % [trade,layout])
                check_tiers(room,"%s #%d" % [trade,layout])
            if anchor:
                if layout == 0:
                    check_counter(trade)
                check_expedition(room,trade,layout)
                check_reserve(trade,layout)
                if ["trek","oxygen","kirana"][layout] != trade:
                    check_showroom(trade,layout)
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
            if not anchor:
                room.customer_inside(true)
                room.schedule(3)
                room.shutter(Vector3(0,0,4),4.)
                check(not room.closed() and not room.admitting(), "Shop closed on customer or admitted late arrival")
                room.customer_inside(false)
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
            check(not room.closed() and room.admitting(),"Morning opening")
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
    for i in range(5,32):
        check(used.has(i), "No shop uses print %d" % i)
    print("ROOM CHECK layouts=",samples," peak fitting triangles=",peak," failures=",failures)
    quit(1 if failures else 0)
