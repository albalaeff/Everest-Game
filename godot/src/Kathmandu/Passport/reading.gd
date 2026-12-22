extends RefCounted

# Microsoft Rocketbox m_documents_check.max.fbx (MIT, Copyright (c) 2020 Microsoft).
# microsoft/Microsoft-Rocketbox @ 0943055db6ec570bcef9f2c8b41c9e5467c808f9
# Assets/Animations/all_animations_max_motextr_static/m_documents_check.max.fbx
# Blob e4f37bba4c264d0af56f58acc40397f2e4f404f6. See climbers/city/LICENSE.md.
# Source samples 117 to 171 inclusive, zero-based at 30 Hz. Head relative
# to Spine2 in degrees, positive down and right. Sample 117 is the reference.
const DELTA := [
	Vector2(0.0000, 0.0000), Vector2(0.1582, 0.0915), Vector2(0.4538, 0.2434),
	Vector2(1.0368, 0.3751), Vector2(1.9121, 0.5043), Vector2(3.1816, 0.6620),
	Vector2(4.9517, 0.8952), Vector2(6.7650, 1.3184), Vector2(7.9990, 1.6752),
	Vector2(8.4498, 1.8435), Vector2(8.2979, 1.8211), Vector2(7.8331, 1.8353),
	Vector2(7.2267, 2.0153), Vector2(6.6160, 2.2872), Vector2(6.1455, 2.4921),
	Vector2(5.7258, 2.6225), Vector2(5.3798, 2.6603), Vector2(5.0817, 2.6298),
	Vector2(4.6804, 2.4588), Vector2(4.2668, 2.1221), Vector2(3.8115, 1.6508),
	Vector2(3.3045, 0.9579), Vector2(2.7372, 0.1041), Vector2(2.0434, -0.9586),
	Vector2(1.1011, -2.3349), Vector2(0.4647, -4.0125), Vector2(-0.2276, -5.7949),
	Vector2(-0.9136, -7.6004), Vector2(-1.3998, -9.0658), Vector2(-1.5579, -9.9643),
	Vector2(-1.4205, -10.3159), Vector2(-1.0756, -10.1590), Vector2(-0.7172, -9.8342),
	Vector2(-0.3925, -9.6196), Vector2(-0.0432, -9.4036), Vector2(0.3143, -9.0614),
	Vector2(0.6260, -8.5535), Vector2(1.0125, -7.8650), Vector2(1.4247, -7.1229),
	Vector2(1.7607, -6.4737), Vector2(2.0344, -5.8918), Vector2(2.3326, -5.2671),
	Vector2(2.6499, -4.4648), Vector2(2.9553, -3.3737), Vector2(3.1906, -2.4259),
	Vector2(3.3654, -1.8670), Vector2(3.4831, -1.4997), Vector2(3.5826, -1.1401),
	Vector2(3.6897, -0.7725), Vector2(3.7876, -0.5222), Vector2(3.8246, -0.4191),
	Vector2(3.8454, -0.3422), Vector2(3.8573, -0.2810), Vector2(3.8760, -0.2513),
	Vector2(3.8623, -0.2880),
]

static func offset(t: float) -> Vector2:
	if t <= 4.90 or t >= 6.70:
		return Vector2.ZERO
	var p := (t-4.90)*30.0
	var i := mini(floori(p), DELTA.size()-2)
	var gain := .55*smoothstep(4.90,5.10,t)*(1.0-smoothstep(6.50,6.70,t))
	return DELTA[i].lerp(DELTA[i+1],p-i)*gain
