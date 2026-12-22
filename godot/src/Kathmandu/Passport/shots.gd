extends Camera3D

# Use a constant 16:9 safe area for the contacts, even on a narrow window.
func view(eye: Vector3, target: Vector3, lens: float) -> void:
	var size = get_viewport().get_visible_rect().size
	var aspect = clampf(size.x/maxf(1,size.y),.5,16.0/9)
	fov = rad_to_deg(2*atan(18.0/(lens*aspect)))
	look_at_from_position(eye,target)

func frame(t: float) -> void:
	if t < 1.67 or t >= 11.87:
		var r = smoothstep(1,1.75,t) if t < 2 else 1-smoothstep(11.9,12.67,t)
		view(Vector3(1.679,1.09+r*.375,-.56),Vector3(1.784-r*.055,.904+r*.35,.158),49)
	elif t < 2.82 or t >= 10.82:
		view(Vector3(1.09,1.74,2.68),Vector3(.958,1.448,.125),36)
	elif t < 4.06 or t >= 9.35:
		var u = smoothstep(3.54,4.35,t) if t < 5 else 1-smoothstep(9.17,9.98,t)
		view(Vector3(1.164-u*.435,1.756+u*.098,.898-u*.125),Vector3(.938-u*.44,1.346+u*.12,.16-u*.115),48)
	elif t < 5.4 or t >= 8.71:
		var u = 1-smoothstep(3.54,4.35,t) if t < 6 else smoothstep(9.17,9.98,t)
		view(Vector3(.205+.428*u,1.931,.385+.13*u),Vector3(.476+.448*u,1.439-.12*u,-.010+.14*u),53)
	elif t < 6.65:
		view(Vector3(1.61,1.76,.862),Vector3(.32,1.54,.02),46)
	elif t < 7.68:
		view(Vector3(.348,1.845,.244),Vector3(.573,1.300,-.012),49)
	else:
		# From inside the desk, clear of the officer’s hair and hands.
		view(Vector3(.33,1.65,-.53),Vector3(1.052,1.542,-.72),34)
