// The temple's built surfaces (src/Swayambhu/Finishes.cs). UV is in metres, level and up the surface; COLOR tints, its
// alpha is how open to the sky a place is. The picture and the relief come from tools/swayambhu/paint.py.
uniform sampler2D picture : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D relief : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cloudy : repeat_enable, filter_linear_mipmap;
uniform float metres = 1.;        // how much of the surface the picture covers
uniform vec3 paint : source_color = vec3(1.);
uniform float picture_share = 1.; // 0 leaves the paint alone, 1 the picture
uniform float deep = 1.;          // how strongly the relief turns the light
uniform float rough = .85;
uniform float metal = 0.;
uniform float moss = 0.;          // on what lies flat and stays damp
uniform float streaks = 0.;       // rain's marks down a wall
uniform float rain = 0.;
varying vec3 where_;
varying vec3 facing_;

void vertex() {
	where_ = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
	facing_ = normalize((MODEL_MATRIX * vec4(NORMAL, 0.)).xyz);
}

vec3 leaned(vec3 up, vec2 slope) {
	vec3 along = abs(up.y) > .98 ? vec3(1., 0., 0.) : normalize(cross(vec3(0., 1., 0.), up));
	vec3 rise = cross(up, along);
	return normalize(up + along * slope.x - rise * slope.y);
}
