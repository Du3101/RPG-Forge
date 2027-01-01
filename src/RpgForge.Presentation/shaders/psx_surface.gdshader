shader_type spatial;
render_mode cull_back, depth_draw_opaque, diffuse_burley, specular_schlick_ggx;

global uniform float psx_vertex_snap_strength;

uniform sampler2D albedo_texture : source_color, filter_nearest, repeat_enable, hint_default_white;
uniform vec4 albedo_color : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float roughness_value : hint_range(0.0, 1.0) = 0.85;
uniform float specular_value : hint_range(0.0, 1.0) = 0.15;

void vertex() {
	vec4 clip_pos = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	if (psx_vertex_snap_strength > 0.0001) {
		float w = max(abs(clip_pos.w), 0.0001);
		vec2 ndc = clip_pos.xy / w;
		float aspect = VIEWPORT_SIZE.x / max(VIEWPORT_SIZE.y, 1.0);
		vec2 step_ndc = vec2(psx_vertex_snap_strength / aspect, psx_vertex_snap_strength);
		ndc = floor(ndc / step_ndc + 0.5) * step_ndc;
		clip_pos.xy = ndc * w;
	}
	POSITION = clip_pos;
}

void fragment() {
	vec4 tex = texture(albedo_texture, UV);
	// Alpha channel is a tint mask (1.0 = tint by albedo_color, 0.0 = keep original fixed detail).
	ALBEDO = mix(tex.rgb, tex.rgb * albedo_color.rgb, tex.a);
	ROUGHNESS = roughness_value;
	SPECULAR = specular_value;
}
