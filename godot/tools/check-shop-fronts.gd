extends SceneTree
## Set out every trade's small shop (ShopFront.gd) in each look, from the narrowest front in the city to the
## widest: it holds real goods, keeps inside its walls and behind its glass, and is like no other trade's.
## godot --headless --path . --script tools/check-shop-fronts.gd
const FRONT := preload("res://src/Kathmandu/ShopFront.gd")
const LOOKS := 6
const WIDTHS := [2.03, 2.76, 4.49]
const LEAST_PIECES := 7
# With every good at its finest, as in tools/check-shop-rooms.gd: what is drawn is a fraction of it.
const MOST_TRIANGLES := 2200000
const MOST_BATCHES := 75
var failures := 0
var trades := range(32) + range(100, 148)


func check(ok: bool, message: String) -> void:
    if not ok:
        push_error(message)
        failures += 1


func _initialize() -> void:
    call_deferred("run")


func run() -> void:
    var rules := FileAccess.get_file_as_string("res://src/Core/Kathmandu/Trading.cs")
    rules = rules.substr(rules.find("bool Glazed("))
    var glass := []
    for number in rules.left(rules.find(";")).replace("or", " ").split(" ", false):
        if number.strip_edges().is_valid_int():
            glass.append(int(number))
    var most := [0, 0]
    for trade in trades:
        var goods := {}
        var tallest := 0
        var seen := {}
        for look in LOOKS:
            for width in WIDTHS:
                for glazed in [trade in glass]:
                    var shop = FRONT.new()
                    shop.arrange(trade, width, glazed, look, trade)
                    if width == WIDTHS[1]:
                        seen[hash(shop.k.placed())] = look
                    var got := _measure(shop, width, glazed, "%d look %d at %.2f m%s" % [trade, look, width, " behind glass" if glazed else ""])
                    goods.merge(got.goods)
                    tallest = maxi(tallest, got.triangles)
                    check(got.pieces >= LEAST_PIECES, "%d look %d at %.2f m: only %d goods" % [trade, look, width, got.pieces])
                    check(got.triangles < MOST_TRIANGLES, "%d look %d at %.2f m: %d triangles" % [trade, look, width, got.triangles])
                    check(got.batches < MOST_BATCHES, "%d look %d at %.2f m: %d batches" % [trade, look, width, got.batches])
                    most = [maxi(most[0], got.triangles), maxi(most[1], got.batches)]
                    shop.free()
        check(seen.size() == LOOKS, "%d: only %d looks differ" % [trade, seen.size()])
        print(trade, ": ", goods.size(), " kinds of goods, up to ", tallest, " triangles")
    print("Shop fronts: %d trades in %d looks, up to %d triangles and %d batches; %d failures" % [trades.size(), LOOKS, most[0], most[1], failures])
    quit(mini(failures, 100))


func _measure(shop: Node3D, width: float, glazed: bool, what: String) -> Dictionary:
    var got := {"goods": {}, "pieces": 0, "triangles": 0, "batches": 0}
    # Open shops spread a little over the step. The glass of the others stands .07 m in from it.
    var room := AABB(Vector3(-width / 2, 0, -1.8), Vector3(width, 2.48, 1.8 + (-.07 if glazed else .3)))
    var out := {}
    for piece in shop.k.placed():
        var good: String = piece[0] if piece[0] else "fittings"
        if piece[0] and piece[0] != "pane":
            got.goods[good] = got.goods.get(good, 0) + 1
            got.pieces += 1
        var box: AABB = piece[1]
        var low := room.position - box.position
        var over := box.end - room.end
        var most := maxf(low[low.max_axis_index()], over[over.max_axis_index()])
        if most > .012:
            out[good] = snappedf(maxf(most, out.get(good, 0.)), .01)
    check(out.is_empty(), "%s: outside its walls %s" % [what, out])
    shop.k.flush()
    for batch in shop.get_children():
        if batch is MultiMeshInstance3D and batch.visibility_range_begin == 0.:
            got.batches += 1
            got.triangles += batch.multimesh.instance_count * (batch.multimesh.mesh.get_faces().size() / 3)
            if not batch.is_in_group("shop_goods") and batch.multimesh.mesh is ArrayMesh:
                got.pieces += batch.multimesh.instance_count
    return got
