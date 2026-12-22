extends RefCounted

# One Male_Adult_11 stop. Local +X faces the desk. A half-turn on the
# actor frame maps the two right-hand grips to opposite book corners.
const Officer = preload("officer.gd")
const BAG_CENTER := Vector3(.103,.875,.219)
var rig := Officer.new()

func bind(actor: Node3D, anchor := Transform3D.IDENTITY) -> bool:
	return rig.bind(actor,anchor)

func restore() -> void:
	rig.restore()

static func pouch() -> Transform3D:
	return Transform3D(Basis(Vector3.BACK,-.36)*Basis(Vector3.RIGHT,-PI/2), BAG_CENTER)

# Reverse the reach after the second shared contact. Leave the offer pose
# fixed during the change of holder, independent of the presentation rate.
static func motion_time(t: float) -> float:
	if t < 4.35:
		return t
	if t <= 9.0:
		return 4.35
	if t <= 10.1:
		return lerpf(4.35,3.38,(t-9.0)/1.1)
	if t <= 10.4:
		return lerpf(3.38,3.20,(t-10.1)/.30)
	if t <= 10.80:
		return lerpf(3.20,2.85,(t-10.4)/.40)
	if t <= 12.65:
		return lerpf(2.85,1.0,(t-10.80)/1.85)
	return clampf((13.5-t)/.85,0,1)

func wrist(clock: float, idle: float) -> Transform3D:
	var at_bag = pouch()*Officer.WRIST_TO_BOOK.inverse()
	var approach = smoothstep(.02,.54,clock)
	var start = rig.initial_wrist.interpolate_with(at_bag,approach)
	# Oppose the thumb and index on the exposed upper corner before lifting.
	start.origin -= pouch().basis.x*.090*approach*(1-smoothstep(.54,.72,clock))
	start.origin.z += .055*sin(PI*smoothstep(.02,.444,clock))
	start.origin.y += .091*sin(PI*approach)
	# Clear the mouth before changing the book's angle. Raise the bottom
	# edge past the stone lip, then rotate the cover upward on extension.
	var draw = smoothstep(1.18,1.75,clock)
	var mid = Transform3D(Basis(Vector3.RIGHT,-.55),Vector3(.158,1.30,.255))*Officer.WRIST_TO_BOOK.inverse()
	var hand = start.interpolate_with(mid,draw)
	hand.origin.y = lerpf(start.origin.y,mid.origin.y,smoothstep(1.0,1.75,clock))
	hand.origin.z += .04*sin(PI*draw)
	hand.origin.y += .03*sin(PI*draw)
	var extend = smoothstep(1.75,2.85,clock)
	hand = hand.interpolate_with(rig.at_edge,extend)
	hand.origin.y += .085*sin(PI*extend)
	hand.basis = Basis(Vector3.BACK,.40*sin(PI*extend))*hand.basis
	var leave = smoothstep(3.38,4.35,clock)
	var rest = Transform3D(Basis(Vector3.BACK,.24)*Basis(Vector3.RIGHT,2.1),Vector3(.084,1.301,.312))
	hand = hand.interpolate_with(rest,leave)
	hand.origin.y += .066*sin(PI*leave)
	hand.basis = Basis(Vector3.BACK,.30*sin(PI*leave))*hand.basis
	var wait = Transform3D(Basis(Vector3.BACK,-.46)*Basis(Vector3.RIGHT,2.1),Vector3(.041,1.098,.310))
	hand = hand.interpolate_with(wait,idle)
	hand.origin.x -= .042*sin(PI*idle)
	return hand

func sample(t: float) -> Transform3D:
	rig.restore()
	var clock = motion_time(t)
	var grip = smoothstep(.72,.99,clock)*(1-smoothstep(3.20,3.38,clock))
	var lift = smoothstep(.02,.62,clock)
	var leave = smoothstep(3.38,4.35,clock)
	var reach = smoothstep(1.75,2.85,clock)*(1-leave)
	var look = smoothstep(.02,.65,clock)
	var idle = smoothstep(4.35,5.25,t)*(1-smoothstep(8.15,9.0,t))
	var pitch = lerpf(38.0,19.0,smoothstep(1.1,2.70,clock))
	rig.lean(.90*reach,lerpf(pitch,4.0,leave)*look,lerpf(15.0,6.0,leave)*look)
	rig.rotate("L UpperArm",Vector3.BACK,-12*reach)
	rig.arm(wrist(clock,idle),smoothstep(.0,.24,clock))
	# Distribute pronation along the forearm. Keeping the same world hand
	# orientation protects the thumb and index contacts at the pouch.
	var roll = smoothstep(.16,.54,clock)*(1-smoothstep(1.3,1.95,clock))
	if roll > 0:
		var hand = rig.pose("R Hand").basis
		rig.rotate("R Forearm",rig.pose("R Forearm").basis.x,-68*roll)
		rig.orient("R Hand",hand)
	rig.pinch(lift*(1-smoothstep(3.85,4.35,clock)),grip)
	# The m001 distal index pad sits about a quarter millimetre deeper.
	rig.rotate("R Finger1",rig.pose("R Hand").basis.z,-.42*grip)
	var book = rig.pose("R Hand") * Officer.WRIST_TO_BOOK
	if clock < 1:
		book = pouch()
	if clock >= 2.85:
		book = Officer.OFFER
	var focus = book.origin.lerp(Vector3(1.888,1.68,.35),leave)
	var tracking = smoothstep(.04,.78,clock)*lerpf(.30,1.0,smoothstep(1.5,2.65,clock))
	rig.glance_at(focus,tracking)
	return book
