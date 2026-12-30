extends RefCounted

const Clerk = preload("clerk.gd")
const Traveler = preload("traveler.gd")
const TAKE = 3.20
const SCAN_START = 7.20
const SCAN_END = 8.25
const GIVE = 10.40
const END = 13.50
const FLIP = Basis(Vector3.UP,PI)
const OPPOSITE = Transform3D(FLIP,Vector3(1.888,0,.350))
var clerk := Clerk.new()
var passenger := Traveler.new()
var employee: Node3D
var visitor: Node3D
var book := Transform3D.IDENTITY
var lid := Transform3D.IDENTITY
var from_clerk := Transform3D.IDENTITY
var from_visitor := Transform3D.IDENTITY

static func stopped(parent: Node3D, path: String, anchor: Transform3D) -> Node3D:
	var scene = load(path) as PackedScene
	if scene == null:
		return null
	var actor = scene.instantiate() as Node3D
	parent.add_child(actor)
	actor.transform = anchor*Transform3D(Basis(Vector3.UP,PI/2),Vector3(0,.055,0))
	var player = actor.find_child("AnimationPlayer",true,false) as AnimationPlayer
	if player == null or not player.has_animation("Animation"):
		return null
	player.play("Animation")
	player.pause()
	player.seek(player.get_animation("Animation").length,true)
	return actor

func build(parent: Node3D) -> bool:
	employee = stopped(parent,Clerk.MODEL,Transform3D.IDENTITY)
	visitor = stopped(parent,Clerk.PASSENGER,OPPOSITE)
	if visitor == null:
		return false
	var skins := visitor.find_children("*", "MeshInstance3D", true, false)
	if skins.size() != 1:
		return false
	var skin := skins[0] as MeshInstance3D
	skin.set_surface_override_material(0, preload("res://climbers/traveller/canvas.tres"))
	skin.set_surface_override_material(1, preload("res://climbers/traveller/portrait.tres"))
	return clerk.bind(employee) and passenger.bind(visitor,OPPOSITE)

func pose(t: float) -> void:
	from_clerk = clerk.evaluate(t)
	from_visitor = OPPOSITE*passenger.sample(t)*Transform3D(FLIP,Vector3.ZERO)
	book = from_clerk if t >= TAKE and t < GIVE else from_visitor
	lid = Clerk.cover(book,t)

func registered(t: float) -> bool:
	pose(t)
	if not (clerk.target_error < .001 and passenger.rig.target_error < .001):
		return false
	var a = clerk.pose("R Hand")*Clerk.WRIST_TO_BOOK
	var b = OPPOSITE*passenger.rig.pose("R Hand")*Clerk.WRIST_TO_BOOK*Transform3D(FLIP,Vector3.ZERO)
	return aligned(a,b) and aligned(a,Clerk.OFFER) and aligned(b,Clerk.OFFER)

static func aligned(a: Transform3D, b: Transform3D) -> bool:
	return a.origin.distance_to(b.origin) < .001 and \
		a.basis.get_rotation_quaternion().angle_to(b.basis.get_rotation_quaternion()) < .009
