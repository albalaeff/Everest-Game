extends RefCounted

# Per-instance additive pose over the last sample used by StreetLife.Show.
# Distances in metres in desk space. The source rig uses cm.
const OFFER := Transform3D(Basis.IDENTITY, Vector3(.944,1.324,.175))
const MODEL := "res://climbers/city/Business_Male_01.gltf"
const PASSENGER := "res://climbers/traveller/Approach.gltf"
const WRIST_TO_BOOK := Transform3D(Basis(Vector3.RIGHT, PI), Vector3(.1525, .020, .059))
var at_edge := OFFER * WRIST_TO_BOOK.inverse()
const BONES = ["Spine","Spine1","Spine2","L Thigh","R Thigh","Neck","Head",
	"R Clavicle","R UpperArm","R Forearm","R Hand","R Finger0","R Finger01",
	"R Finger1","R Finger11","L UpperArm","LEye","REye"]
var skeleton: Skeleton3D
var lane_inverse := Transform3D.IDENTITY
var saved := {}
var leg_positions := {}
var ids := {}
var upper: float
var lower: float
var target_error: float
var reach_margin: float
var initial_wrist: Transform3D
var initial_elbow: Vector3
var initial_shoulder: Vector3
var initial_head: Basis

func bind(actor: Node3D, anchor := Transform3D.IDENTITY) -> bool:
	if not is_instance_valid(actor) or not actor.is_inside_tree() or not anchor.is_finite():
		return false
	if not (anchor.basis.transposed()*anchor.basis).is_equal_approx(Basis.IDENTITY) or anchor.basis.determinant()<0.0 or is_instance_valid(skeleton):
		return false
	lane_inverse = anchor.inverse()
	if not (lane_inverse*actor.global_transform).is_equal_approx(
		Transform3D(Basis(Vector3.UP,PI/2),Vector3(0,.055,0))):
		return false
	if actor.scene_file_path not in [MODEL,PASSENGER]:
		return false
	var rigs := actor.find_children("*","Skeleton3D",true,false)
	if rigs.size() != 1:
		return false
	skeleton = rigs[0]
	for b in BONES:
		var id = skeleton.find_bone("Bip01 " + b)
		if id < 0:
			return false
		ids[b] = id
		saved[b] = skeleton.get_bone_pose_rotation(id)
	for leg in ["L Thigh","R Thigh"]:
		leg_positions[leg] = skeleton.get_bone_pose_position(ids[leg])
	initial_shoulder = pose("R UpperArm").origin
	initial_elbow = pose("R Forearm").origin
	initial_wrist = pose("R Hand")
	initial_head = pose("Head").basis
	upper = initial_shoulder.distance_to(initial_elbow)
	lower = initial_elbow.distance_to(initial_wrist.origin)
	return initial_wrist.origin.distance_to(Vector3(.03527,.93874,.27839)) < .0002 \
		and absf(upper - .28512) < .001 and absf(lower - .27091) < .001

func restore() -> void:
	if not is_instance_valid(skeleton):
		return
	for leg in leg_positions:
		skeleton.set_bone_pose_position(ids[leg],leg_positions[leg])
	for b in saved:
		skeleton.set_bone_pose_rotation(ids[b],saved[b])

func pose(b: String) -> Transform3D:
	return (lane_inverse * skeleton.global_transform * skeleton.get_bone_global_pose(ids[b])).orthonormalized()

func orient(b: String, frame: Basis) -> void:
	var id = ids[b]
	var parent = skeleton.get_bone_parent(id)
	var space = lane_inverse.basis * skeleton.global_basis * skeleton.get_bone_global_pose(parent).basis
	var local = space.orthonormalized().transposed() * frame
	skeleton.set_bone_pose_rotation(id,local.orthonormalized().get_rotation_quaternion())

func rotate(b: String, axis: Vector3, degrees: float) -> void:
	orient(b, Basis(axis,deg_to_rad(degrees))*pose(b).basis)

func lean(amount: float, glance: float, angle: float) -> void:
	var left = skeleton.get_bone_global_pose(ids["L Thigh"])
	var right = skeleton.get_bone_global_pose(ids["R Thigh"])
	var sleeve = pose("L UpperArm").basis
	rotate("Spine",Vector3.BACK,-30*amount)
	# On this rig both thighs descend from Spine. Preserve the stop support.
	var inverse_spine = skeleton.get_bone_global_pose(ids.Spine).affine_inverse()
	for pair in [["L Thigh",left],["R Thigh",right]]:
		var local = inverse_spine * pair[1]
		var id = ids[pair[0]]
		skeleton.set_bone_pose_position(id,local.origin)
		skeleton.set_bone_pose_rotation(id,local.basis.get_rotation_quaternion())
	rotate("Spine1",Vector3.BACK,-11*amount)
	rotate("Spine2",Vector3.UP,28*amount)
	rotate("R Clavicle",Vector3.UP,16*amount)
	orient("L UpperArm",sleeve)
	var look = Basis(Vector3.UP,deg_to_rad(-angle))*Basis(Vector3.BACK,deg_to_rad(-glance))
	var delta = look * initial_head * pose("Head").basis.transposed()
	orient("Neck",Basis.IDENTITY.slerp(delta.orthonormalized(),.43)*pose("Neck").basis)
	orient("Head", look * initial_head)

# Both links keep their sampled length. A low, slightly outboard elbow
# clears the stone lip without locking at full extension.
func arm(goal: Transform3D, blend: float) -> void:
	var a = pose("R UpperArm").origin
	var ray = goal.origin-a
	var d = ray.length()
	reach_margin = upper+lower-d
	var dir = ray.normalized()
	var pole = Vector3(dir.y,-dir.x,.46).slide(dir).normalized()
	if reach_margin < .001 or d <= absf(upper-lower)+.001:
		target_error = INF
		return
	var along = (upper*upper-lower*lower+d*d)/(2*d)
	var elbow = a + dir*along + pole*sqrt(maxf(0,upper*upper-along*along))
	var u = a.direction_to(elbow)
	var v = elbow.direction_to(goal.origin)
	var normal = dir.cross(pole).normalized()
	var ua = Basis(u,normal.cross(u),normal)
	var fa = Basis(v,normal.cross(v),normal)
	orient("R UpperArm",pose("R UpperArm").basis.slerp(ua,blend))
	orient("R Forearm",pose("R Forearm").basis.slerp(fa,blend))
	orient("R Hand",goal.basis)
	target_error = goal.origin.distance_to(pose("R Hand").origin)

# Track only the single booklet. The two optical axes converge at its centre.
func glance_at(point: Vector3, weight: float) -> void:
	for name in ["LEye","REye"]:
		var eye = pose(name)
		var aim = eye.origin.direction_to(point)
		var correction = Quaternion(eye.basis.x,aim)
		orient(name,Basis(Quaternion.IDENTITY.slerp(correction,weight))*eye.basis)

func pinch(lift: float, hold: float) -> void:
	var axis = pose("R Hand").basis.z
	rotate("R Finger0",axis,lift*lerpf(22.0,3.8,hold))
	rotate("R Finger1",axis,lift*lerpf(-15.0,-1.2,hold))
	rotate("R Finger11",axis,lift*lerpf(-25.0,-28.0,hold))

func sample(clock: float) -> Transform3D:
	restore()
	# Soften the initial forearm swing without shifting the ownership markers.
	var reach = clock*(.50 + .50*clock/.81) if clock < .81 else clock
	var r = smoothstep(.02,.81,reach)
	var lift = smoothstep(.02,.49,reach)
	var close = smoothstep(.79,.90,clock)
	var nod = smoothstep(.02,.62,reach)
	lean(.99*r,19*nod,15*nod)
	var position = initial_wrist.origin.lerp(at_edge.origin,r)
	position.x -= .055*exp(-pow((r-.25)/.17,2))*smoothstep(.0,.25,reach)
	position.y += .202*sin(PI*r) + .106*exp(-pow((r-.22)/.18,2))*smoothstep(.0,.28,reach)
	var basis = initial_wrist.basis.slerp(at_edge.basis,smoothstep(.03,.39,reach))
	# Keep the flexion modest during the upward approach, easing to the
	# flat pinch orientation before the index is above the cover.
	var lift_angle = smoothstep(.17,.40,reach)*(1-smoothstep(.46,.625,reach))
	basis = Basis(Vector3.UP,.115*lift_angle)*Basis(Vector3.BACK,.29*lift_angle)*basis
	arm(Transform3D(basis,position),smoothstep(.0,.21,reach))
	pinch(lift,close)
	var socket = pose("R Hand") * WRIST_TO_BOOK
	glance_at(OFFER.origin,smoothstep(.025,.39,reach))
	return socket
