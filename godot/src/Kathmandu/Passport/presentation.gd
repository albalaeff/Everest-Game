extends Control

# Presentation only. The paused host owns the confirmation, cancellation,
# retry, save and gate. A completed scan cannot authorize a crossing.
signal finished(ok: bool)

const Pair = preload("pair.gd")
const Props = preload("props.gd")
const Shots = preload("shots.gd")
var actors := Pair.new()
var props: Props
var camera: Shots
var required: Array[Node] = []
var elapsed := 0.0
var active := false
var scanned := false
var paper: AudioStreamPlayer
var reader: AudioStreamPlayer

func _ready() -> void:
	set_process(false)
	var stage = Node3D.new()
	$Picture/View.add_child(stage)
	if not actors.build(stage):
		call_deferred("emit_signal","finished",false)
		return
	actors.clerk.choose_inspection(get_meta("passport_visit",0))
	paper = AudioStreamPlayer.new()
	reader = AudioStreamPlayer.new()
	paper.volume_db = -11
	reader.stream = preload("res://sounds/city/reader.ogg")
	reader.volume_db = -15
	add_child(paper)
	add_child(reader)
	props = Props.new()
	props.build(stage)
	camera = Shots.new()
	stage.add_child(camera)
	camera.near = .01
	camera.far = 12
	camera.current = true
	required.assign([actors.employee,actors.visitor,actors.clerk.skeleton,actors.passenger.rig.skeleton,
		props.base,props.leaf,camera,props.progress,props.status,props.indicator,props.light])
	required.append_array(props.beams)
	active = true
	draw_frame(0.0)
	set_process(true)

func draw_frame(t: float) -> void:
	actors.pose(t)
	props.show_pose(actors,t)
	camera.frame(t)

func on_reader() -> bool:
	var center = actors.book.origin
	return center.distance_to(Vector3(.586875,1.306403,.033058)) < .001 and \
		actors.book.basis.y.dot(actors.lid.basis.y) < -.95 and \
		actors.clerk.target_error < .001 and actors.clerk.left_margin > .001

func advance(t: float) -> bool:
	for part in required:
		if not is_instance_valid(part) or not part.is_inside_tree() or part.is_queued_for_deletion():
			return false
	# Sample the actual transfer instants even between rendered frames.
	if elapsed < Pair.TAKE and t >= Pair.TAKE and not actors.registered(Pair.TAKE):
		return false
	if elapsed < Pair.GIVE and t >= Pair.GIVE:
		if not scanned or not actors.registered(Pair.GIVE):
			return false
	if elapsed < Pair.SCAN_END and t >= Pair.SCAN_END:
		actors.pose(Pair.SCAN_END)
		scanned = on_reader()
		if not scanned:
			return false
		reader.play()
	# Match the opening and closing edges of Clerk.cover. The players inherit
	# the cutaway's pause mode and leave with it if the exchange is cancelled.
	if elapsed < 4.45 and t >= 4.45:
		paper.stream = preload("res://sounds/city/pageOpen.ogg")
		paper.play()
	if elapsed < 8.53 and t >= 8.53:
		paper.stream = preload("res://sounds/city/pageClose.ogg")
		paper.play()
	draw_frame(t)
	if t >= Pair.SCAN_START and t < Pair.SCAN_END and not on_reader():
		return false
	elapsed = t
	return true

func _process(delta: float) -> void:
	if not active or is_queued_for_deletion():
		return
	var valid = advance(minf(Pair.END,elapsed+minf(delta,.10)))
	if valid and elapsed < Pair.END:
		return
	active = false
	set_process(false)
	var pocket = Pair.OPPOSITE*Pair.Traveler.BAG_CENTER
	finished.emit(valid and scanned and actors.book.origin.distance_to(pocket) < .001)
