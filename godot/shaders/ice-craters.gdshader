// The marks picks and boots leave on the ice (#456), drawn once as the level loads, as today's game
// bakes them (TextureBaker.CRATERS): a texture of 4 x 2 cells, columns 0 to 2 a pick's marks (the
// lower row where it bit poorly and a plate broke off, the upper where it bit soundly), column 3 a
// boot's front points. Each texel: how deep the ice is cut there (0 to 1 of the mark's depth), how
// white it's crushed, how much of a crack, and how far out from where it was struck, for the cracks
// to grow out. The noise is today's, so the marks are the same shapes.
shader_type canvas_item;
render_mode blend_disabled, unshaded;

float corner(vec2 cell, float period) {
	cell = mod(cell, period);
	return fract(sin(dot(cell, vec2(127.1, 311.7))) * 43758.5453);
}

float lumps(vec2 at, float period) {
	vec2 cell = floor(at);
	vec2 share = fract(at);
	share = share * share * (3.0 - 2.0 * share);
	return mix(mix(corner(cell, period), corner(cell + vec2(1.0, 0.0), period), share.x),
		mix(corner(cell + vec2(0.0, 1.0), period), corner(cell + vec2(1.0, 1.0), period), share.x),
		share.y);
}

float crater_hash(float n) {
	return fract(sin(n) * 43758.5453);
}

// One crack from the middle, at a point r out and turned angle: how much the point is on it, between
// from and reach out.
float crater_crack(float r, float angle, float base, float from, float reach, float wide, float seed) {
	float wander = (lumps(vec2(r * 5.0 + seed * 5.3, seed * 3.1), 64.0) - 0.5) * 0.55;
	float along = base + wander / max(r, 0.12) * 0.22;
	float off = atan(sin(angle - along), cos(angle - along)) * r;
	float width = mix(wide, 0.003, clamp((r - from) / max(reach - from, 0.01), 0.0, 1.0));
	float out_ = (1.0 - smoothstep(reach * 0.8, reach, r)) * smoothstep(from, from + 0.05, r);
	return (1.0 - smoothstep(width * 0.45, width, abs(off))) * out_;
}

// Cracks out from the middle, count of them, each from from out to a reach between near and far, with
// a branch off each partway.
float crater_cracks(vec2 p, float seed, float count, float from, float near, float far, float wide) {
	float r = length(p);
	float angle = atan(p.y, p.x);
	float crack = 0.0;
	for (int k = 0; k < 9; k++) {
		float fk = float(k);
		if (fk >= count) {
			break;
		}
		float base = 6.2831853 * (fk + 0.7 * crater_hash(seed * 13.1 + fk * 7.7)) / count;
		float reach = mix(near, far, crater_hash(seed * 3.7 + fk * 1.31));
		float one = crater_crack(r, angle, base, from, reach, wide, seed + fk);
		float start = mix(from + 0.1, reach * 0.6, crater_hash(seed * 5.9 + fk * 2.3));
		float turn = (crater_hash(seed * 9.1 + fk) - 0.5) * 1.3;
		float branch = crater_crack(r, angle, base + turn * start / max(r, start), start, reach * 0.8,
			wide * 0.5, seed + fk + 0.5) * smoothstep(start, start + 0.04, r);
		crack = max(crack, max(one, branch * 0.8));
	}
	return crack;
}

// Lumps round a circle, way the way out from its middle, a length of 1, many of them round it.
float crater_round(vec2 way, float many, float seed) {
	return lumps(way * many * 0.16 + vec2(seed * 5.3, seed * 2.9), 64.0);
}

// A flake of ice spalled off, about an ellipse round c with radii, turned turn, its outline ragged, h
// deep: how deep it is at p, and how near p is to its edge.
vec2 crater_scoop(vec2 p, vec2 c, vec2 radii, float turn, float h, float seed) {
	vec2 d = p - c;
	float cs = cos(turn);
	float sn = sin(turn);
	vec2 q = vec2(cs * d.x + sn * d.y, -sn * d.x + cs * d.y) / radii;
	float r = length(q) * (1.0 + (crater_round(q / max(length(q), 1e-4), 9.0, seed) - 0.5) * 0.35);
	float inside = 1.0 - smoothstep(0.92, 1.0, r);
	float depth = h * pow(max(1.0 - r * r, 0.0), 0.35) * inside;
	float edge = (1.0 - smoothstep(0.0, 0.05, abs(r - 0.95))) * smoothstep(0.3, 0.6, h * 3.0);
	return vec2(depth, edge);
}

// Where a pick bit soundly: its slot, the ice knocked in round it, a few flakes spalled off beside it,
// the ice round it starred white, and the cracks.
vec4 crater_strike(vec2 p, float seed) {
	float r = length(p);
	vec2 way = p / max(r, 1e-4);
	float slot = (1.0 - smoothstep(0.026, 0.046, abs(p.x))) * (1.0 - smoothstep(0.16, 0.24, abs(p.y + 0.02)));
	float depth = slot * (0.85 + 0.15 * (1.0 - smoothstep(0.0, 0.2, abs(p.y + 0.02))));
	float funnel = 0.24 * pow(max(1.0 - length(p * vec2(1.4, 0.8)) / 0.22, 0.0), 1.5);
	depth = max(depth, funnel);
	float edges = 0.0;
	float floors = 0.0;
	float count = 1.0 + floor(crater_hash(seed * 1.3) * 2.99);
	for (int k = 0; k < 4; k++) {
		float fk = float(k);
		if (fk >= count) {
			break;
		}
		float a = 1.5708 + (crater_hash(seed * 3.1 + fk * 1.7) - 0.5) * 4.4 + fk * 2.1;
		float off = mix(0.06, 0.18, crater_hash(seed * 5.3 + fk * 2.9));
		vec2 radii = vec2(mix(0.08, 0.2, crater_hash(seed * 7.1 + fk)), mix(0.06, 0.13, crater_hash(seed * 9.7 + fk * 3.3)));
		vec2 scoop = crater_scoop(p, vec2(cos(a), sin(a)) * off, radii,
			a + (crater_hash(seed * 4.1 + fk) - 0.5) * 1.2, mix(0.1, 0.28, crater_hash(seed * 11.3 + fk * 0.7)),
			seed + fk * 7.0);
		depth = max(depth, scoop.x);
		edges = max(edges, scoop.y);
		floors = max(floors, smoothstep(0.0, 0.03, scoop.x));
	}
	float ragged = (crater_round(way, 6.0, seed) - 0.5) * 0.2 + (crater_round(way, 18.0, seed + 3.0) - 0.5) * 0.08;
	float reach = mix(0.32, 0.46, crater_hash(seed * 2.7)) + ragged;
	float far = length(p * vec2(1.1, 0.85));
	float starred = 1.0 - smoothstep(reach * 0.45, reach, far);
	float feathers = smoothstep(0.58, 0.82, crater_round(way, 40.0, seed + 9.0))
		* (1.0 - smoothstep(reach * 0.6, reach * 1.35, far)) * smoothstep(0.05, 0.12, far);
	float grains = lumps(p * 38.0 + seed * 17.0, 64.0);
	depth = max(depth - starred * grains * 0.03, 0.0);
	float crack = crater_cracks(p, seed, 7.0, 0.12, 0.42, 0.92, 0.014);
	float white = starred * (0.8 + 0.2 * grains) * (1.0 - 0.3 * smoothstep(0.08, reach, far));
	white = max(white * (1.0 - 0.75 * floors), max(edges * 0.8, feathers * 0.6));
	white = max(white, 1.0 - smoothstep(0.05, 0.11, length(p * vec2(1.6, 0.7))));
	return vec4(depth, white, crack, clamp(r, 0.0, 1.0));
}

// Where a pick bit poorly: the bowl a plate of ice left as it broke off, glassy, rippled faintly, its
// rim a crisp white step; the pick's slot, the ice crushed white round it, and cracks out of the rim.
vec4 crater_plate(vec2 p, float seed) {
	vec2 hit = (vec2(crater_hash(seed * 2.1), crater_hash(seed * 4.3)) - 0.5) * 0.22;
	vec2 from = p - hit;
	float out_ = length(from);
	vec2 way = from / max(out_, 1e-4);
	float outline = 0.6 + (crater_round(way, 5.0, seed) - 0.5) * 0.28 + (crater_round(way, 16.0, seed + 1.7) - 0.5) * 0.08;
	float r = out_ / outline;
	float inside = 1.0 - smoothstep(0.97, 1.0, r);
	float bowl = 0.3 * pow(max(1.0 - r * r, 0.0), 0.4);
	float wobble = (crater_round(way, 7.0, seed + 4.0) - 0.5) * 2.5;
	float ripples = 0.018 * sin(r * 21.0 + wobble + seed * 2.0) * (1.0 - r);
	float hackles = (crater_round(way, 30.0, seed + 6.0) - 0.5) * 0.04 * smoothstep(0.15, 0.6, r);
	float depth = (bowl + ripples + hackles + 0.1) * inside;
	float slot = (1.0 - smoothstep(0.022, 0.04, abs(from.x))) * (1.0 - smoothstep(0.08, 0.12, abs(from.y)));
	depth = max(depth, slot);
	float rim = (1.0 - smoothstep(0.0, 0.035, abs(r - 0.985))) * smoothstep(0.5, 0.9, r)
		* (0.5 + 0.5 * smoothstep(0.3, 0.7, crater_round(way, 12.0, seed + 2.0)));
	float milky = smoothstep(0.55, 0.85, lumps(p * 6.0 + seed * 3.0, 64.0)) * 0.25 * inside;
	float crushed = 1.0 - smoothstep(0.05, 0.13, length(from * vec2(1.3, 0.8)));
	float white = max(max(rim * 0.9, milky), crushed);
	float crack = crater_cracks(from, seed, 6.0, outline * 0.9, outline * 1.15, outline * 1.6, 0.012);
	return vec4(depth, white, max(crack * (1.0 - inside * 0.8), rim * 0.4), clamp(out_, 0.0, 1.0));
}

// A boot's front points kicked in: two slots side by side, the ice crushed round each, and a crack or two.
vec4 crater_kick(vec2 p, float seed) {
	float depth = 0.0;
	float white = 0.0;
	for (int k = 0; k < 2; k++) {
		vec2 at = p - vec2(k == 0 ? -0.5 : 0.5, (crater_hash(seed + float(k)) - 0.5) * 0.12);
		float slot = (1.0 - smoothstep(0.07, 0.12, abs(at.x))) * (1.0 - smoothstep(0.22, 0.32, abs(at.y)));
		depth = max(depth, slot * (0.8 + 0.2 * (1.0 - smoothstep(0.0, 0.3, abs(at.y)))));
		float rough = (crater_round(at / max(length(at), 1e-4), 5.0, seed + float(k)) - 0.5) * 0.1;
		white = max(white, 1.0 - smoothstep(0.16 + rough, 0.3 + rough, length(at * vec2(1.0, 0.6))));
	}
	float crack = crater_cracks(p, seed, 4.0, 0.35, 0.6, 0.9, 0.02);
	return vec4(depth, white * 0.9, crack, clamp(length(p) * 0.8, 0.0, 1.0));
}

vec4 pattern(vec2 uv) {
	vec2 cell = floor(uv * vec2(4.0, 2.0));
	vec2 p = fract(uv * vec2(4.0, 2.0)) * 2.0 - 1.0;
	float seed = cell.x + cell.y * 4.0 + 1.0;
	vec4 mark = cell.x > 2.5 ? crater_kick(p, seed) : cell.y > 0.5 ? crater_strike(p, seed) : crater_plate(p, seed);
	float border = 1.0 - smoothstep(0.84, 0.97, max(abs(p.x), abs(p.y)));
	return mark * vec4(border, border, border, 1.0);
}

void fragment() {
	// The texture's rows as today's: its first row is the cells' bottom, as the marks read it.
	COLOR = pattern(UV);
}
