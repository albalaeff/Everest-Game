shader_type canvas_item;

// The climb's last picture behind the pause menu (#406): sharp at first, then soft, darker and a
// little cooler as `amount` goes to 1, so the menu's words stand out and the mountain still shows
// where the player left it. The softness is the same picture at an eighth of its size, read
// between its pixels by a 3x3 tent: a wide blur that costs nine reads.

uniform sampler2D soft : filter_linear, repeat_disable;
uniform vec2 soft_texel = vec2(0.004, 0.007);
uniform float amount : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	vec3 sharp = texture(TEXTURE, UV).rgb;
	vec3 blurred = vec3(0.0);
	for (int y = -1; y <= 1; y++) {
		for (int x = -1; x <= 1; x++) {
			float weight = float((2 - abs(x)) * (2 - abs(y)));
			blurred += texture(soft, UV + soft_texel * vec2(float(x), float(y))).rgb * weight;
		}
	}
	blurred /= 16.0;
	float grey = dot(blurred, vec3(0.2126, 0.7152, 0.0722));
	vec3 settled = mix(blurred, vec3(grey), 0.3) * vec3(0.9, 0.95, 1.04) * 0.6;
	COLOR = vec4(mix(sharp, settled, amount), 1.0);
}
