extends "officer.gd"
const Reading = preload("reading.gd")

const EXTRA = ["L Forearm","L Hand","L Finger1","L Finger11","L Finger2","L Finger21","L Finger3","L Finger4"]
const SCREEN = Vector3(1.05,1.54,-.72)
enum Inspection { TILT, TRACE, BRACE }
var inspection := Inspection.TILT
var rest: Transform3D
var left_margin: float
var segment_a: float
var segment_b: float

# Start each three-take set with a tilt. Shuffle the other two by actor,
# action and set number, so even across refills the preceding take changes.
func choose_inspection(visit: int) -> void:
	var slot = visit % 3
	var first_trace = hash([MODEL,"inspect",floori(visit/3.0)]) % 2 == 0
	if slot == 0:
		inspection = Inspection.TILT
	elif (slot == 1) == first_trace:
		inspection = Inspection.TRACE
	else:
		inspection = Inspection.BRACE

func bind(actor: Node3D, anchor := Transform3D.IDENTITY) -> bool:
	if not super.bind(actor,anchor):
		return false
	for b in EXTRA:
		var id = skeleton.find_bone("Bip01 " + b)
		if id < 0:
			return false
		ids[b] = id
		saved[b] = skeleton.get_bone_pose_rotation(id)
	rest = pose("L Hand")
	var elbow = pose("L Forearm").origin
	segment_a = pose("L UpperArm").origin.distance_to(elbow)
	segment_b = rest.origin.distance_to(elbow)
	return true

static func window(t: float, a: float, b: float, c: float, d: float) -> float:
	return smoothstep(a,b,t)*(1.0-smoothstep(c,d,t))

static func cover(book: Transform3D, t: float) -> Transform3D:
	var pivot = Vector3(0,0,-.044)
	var opening = window(t,4.45,5.30,8.35,9.12)
	var turn = Basis(Vector3.RIGHT,-2.89*opening)
	return book*Transform3D(turn,pivot+turn*Vector3(0,.0015,.044))

func left(goal: Transform3D, blend: float) -> void:
	var a = pose("L UpperArm").origin
	var ray = goal.origin-a
	var d = ray.length()
	left_margin = segment_a+segment_b-d
	if left_margin<.001 or d<.04:
		return
	var dir = ray.normalized()
	var pole = Vector3(dir.y,-dir.x,-1.75).slide(dir).normalized()
	var along = (segment_a*segment_a-segment_b*segment_b+d*d)/(2*d)
	var elbow = a + dir*along + pole*sqrt(maxf(0,segment_a*segment_a-along*along))
	var u = a.direction_to(elbow)
	var v = elbow.direction_to(goal.origin)
	var normal = dir.cross(pole).normalized()
	orient("L UpperArm",pose("L UpperArm").basis.slerp(Basis(u,normal.cross(u),normal),blend))
	orient("L Forearm",pose("L Forearm").basis.slerp(Basis(v,normal.cross(v),normal),blend))
	orient("L Hand",goal.basis)

func page_hand(book: Transform3D,t: float) -> void:
	var w = window(t,3.40,4.43,9.14,10.22)
	var leaf = cover(book,t)
	# The left index travels along the short edge of the moving leaf.
	var edge := .006
	if inspection == Inspection.TRACE:
		edge += .028*window(t,4.91,5.48,5.84,6.35)
	elif inspection == Inspection.BRACE:
		edge -= .041*window(t,8.25,8.49,8.70,9.04)
	var target = leaf * Vector3(-.0625,0,edge)
	var curl = Basis(Vector3.UP,-.22)*Basis(Vector3.RIGHT,PI)
	var wrist = Transform3D(book.basis*curl, target - book.basis*curl*Vector3(.16205,.029,-.021))
	var goal = rest.interpolate_with(wrist,w)
	goal.origin.y += .205*sin(w*PI)
	goal.origin.z -= .170*sin(w*PI)
	goal.origin.x -= .099*sin(w*PI)
	left(goal,smoothstep(.0,.44,w))
	var z = pose("L Hand").basis.z
	rotate("L Finger2",z,26*w)
	rotate("L Finger21",z,19*w)
	rotate("L Finger3",z,20*w)
	rotate("L Finger4",z,14*w)

func evaluate(t: float) -> Transform3D:
	var clock = clampf(minf(t-2.30,11.30-t),0,.90)
	var socket := Transform3D.IDENTITY
	var draw = window(t,3.60,4.36,9.18,9.91)
	var inspect = window(t,5.17,5.70,6.06,6.61)
	var scan = window(t,6.31,7.18,8.25,8.94)
	var look = window(t,7.05,7.53,8.22,8.65)
	if clock >= .89999:
		restore()
		var pitch = 19 + 10*draw - 5*inspect + 3*scan - 23*look
		var reading = Reading.offset(t)
		var angle = 15-11*draw-32*look
		lean(.99 - .72*draw+.26*scan,pitch,angle)
		# Neck also parents both clavicles on this rig. Keep the donor
		# motion on Head so the two arm solves retain their exact anchors.
		if reading != Vector2.ZERO:
			var facing = Basis(Vector3.UP,deg_to_rad(-angle-reading.y))
			var dip = Basis(Vector3.BACK,deg_to_rad(-pitch-reading.x))
			orient("Head", facing*dip*initial_head)
		var dest = Vector3(.342,1.418,.127) + Vector3(.014,.028,-.005)*inspect
		dest = dest.lerp(Vector3(.453,1.334,.125),scan)
		var basis = Basis(Vector3.UP,.23*draw)*Basis(Vector3.BACK,.29*draw+.15*inspect-.34*scan)*at_edge.basis
		var goal = Transform3D(basis,at_edge.origin.lerp(dest,draw))
		goal.origin.y += .035*sin(PI*draw)
		var free = window(t,4.23,4.45,4.66,4.94)+window(t,8.84,8.98,9.12,9.28)
		var holder = goal*WRIST_TO_BOOK
		goal.origin += holder.basis*Vector3(0,0,.022*free)
		arm(goal,1)
		pinch(1,1)
		rotate("R Finger1",pose("R Hand").basis.z,-17*free)
		rotate("R Finger1",pose("R Hand").basis.y,21*free)
		rotate("R Finger1",pose("R Hand").basis.z,2.87*window(t,4.71,5.00,8.68,8.9))
		socket = holder
		glance_at(socket.origin.lerp(SCREEN,look),1)
	else:
		socket = sample(clock)
	page_hand(socket,t)
	return socket
