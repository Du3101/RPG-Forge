shader_type canvas_item;

uniform sampler2D screen_texture : hint_screen_texture, filter_nearest;
uniform float dither_strength : hint_range(0.0, 1.0) = 0.0;
uniform float color_levels : hint_range(0.0, 128.0) = 0.0;
uniform float pixel_scale : hint_range(1.0, 8.0) = 1.0;

float bayer4x4(ivec2 p) {
	int idx = (p.y & 3) * 4 + (p.x & 3);
	int m[16] = int[16](
		0,  8,  2, 10,
		12, 4, 14,  6,
		3, 11,  1,  9,
		15, 7, 13,  5
	);
	return (float(m[idx]) / 16.0) - 0.5;
}

void fragment() {
	vec4 src = texture(screen_texture, SCREEN_UV);
	vec3 col = src.rgb;

	if (color_levels >= 2.0) {
		ivec2 cell = ivec2(floor(FRAGCOORD.xy / max(pixel_scale, 1.0)));
		float dither = bayer4x4(cell) * (dither_strength / color_levels);
		col = clamp(col + dither, 0.0, 1.0);
		col = floor(col * color_levels + 0.5) / color_levels;
	}

	COLOR = vec4(col, 1.0);
}
