extends SceneTree

# Run with Godot 4.8 after importing the shipped models.
# godot --headless --path godot -s res://tools/check-passport.gd
const Scene = preload("res://src/Kathmandu/Passport/scene.tscn")
var failed := false

func _init() -> void:
	call_deferred("run")

func verify(ok: bool, label: String) -> void:
	if not ok:
		failed = true
		push_error(label)

func trial(hz: int, fault: String) -> void:
	var scene = Scene.instantiate()
	var signals := []
	scene.finished.connect(func(result): signals.append(result))
	scene.size = Vector2(1280,720)
	root.add_child(scene)
	scene.set_process(false)
	var pair = scene.actors
	verify(scene.active and scene.can_process(),"process while city paused")
	verify(scene.get_node("Picture/View").size == Vector2i(1280,720),"HUD size")
	verify(pair.registered(3.20) and pair.registered(10.40),"two live wrist registrations")
	verify(not pair.registered(5.40),"do not release during inspection")
	var sweeps = 0
	var last = 0.0
	for i in range(15*hz):
		if fault == "cancel" and scene.elapsed >= 3.5:
			break
		if fault == "drop" and scene.elapsed >= 4:
			pair.visitor.free()
		if fault == "cover" and scene.elapsed >= 7:
			scene.props.leaf.free()
		if fault == "camera" and scene.elapsed >= 7:
			scene.camera.free()
		if fault == "mismatch" and scene.elapsed >= 9:
			pair.passenger.rig.at_edge.origin.x -= .013
		scene._process(1.0/hz)
		if not scene.active:
			break
		var t = scene.elapsed
		var p = scene.props
		verify(p.base.transform.is_equal_approx(pair.book),"base transform")
		verify(p.leaf.transform.is_equal_approx(pair.lid),"hinge transform")
		verify(pair.book.origin.is_finite() and pair.lid.origin.is_finite(),"finite")
		if t >= 7.20 and t < 8.25:
			sweeps += 1
			verify(p.light.visible and p.progress.scale.z >= last and scene.on_reader(),"live read")
			verify(p.indicator.visible and is_equal_approx(p.indicator.position.x,.487),"fixed reader")
			verify(p.beams.size() == 2 and p.beams[0].get_parent() == p.base and p.beams[1].get_parent() == p.leaf,"both leaves")
			for beam in p.beams:
				var x = lerpf(-.057,.057,inverse_lerp(7.20,8.25,t))
				verify(beam.visible and is_equal_approx(beam.position.x,x),"both beams sweep")
			last = p.progress.scale.z
		else:
			verify(not p.light.visible,"reader off")
		if t >= 9.2:
			verify(pair.book.basis.y.dot(pair.lid.basis.y) > .999 and scene.scanned,"closed after read")
	scene._process(.01)
	if fault == "":
		verify(scene.elapsed == 13.50 and sweeps >= hz and signals == [true],"finish once after stow")
	elif fault == "cancel":
		verify(signals.is_empty(),"no finish on cancel")
	else:
		verify(signals == [false],"reject lost actor or missed grip")
	print("Passport ",hz," Hz ",fault," seconds ",scene.elapsed," scan frames ",sweeps," signals ",signals)
	scene.free()

func run() -> void:
	paused = true
	for hz in [20,24,30,59,60,120]:
		trial(hz,"")
	for fault in ["cancel","drop","cover","camera","mismatch"]:
		trial(30,fault)
	quit(1 if failed else 0)
