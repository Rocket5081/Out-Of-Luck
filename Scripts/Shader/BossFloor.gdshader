shader_type spatial;

render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

uniform vec4 fog_color : source_color = vec4(0.15, 0.18, 0.22, 1.0);
uniform float fog_density : hint_range(0.01, 2.0) = 0.35;
uniform float scroll_speed : hint_range(0.0, 0.5) = 0.03;
uniform sampler2D noise_tex : repeat_enable;
uniform sampler2D depth_tex : hint_depth_texture, filter_linear_mipmap;

void fragment() {
	vec2 uv1 = UV * 2.0 + vec2(TIME * scroll_speed, TIME * scroll_speed * 0.5);
	vec2 uv2 = UV * 3.0 - vec2(TIME * scroll_speed * 0.7, TIME * scroll_speed * 0.3);
	float noise = (texture(noise_tex, uv1).r + texture(noise_tex, uv2).r) * 0.5;

	float raw_depth = texture(depth_tex, SCREEN_UV).r;
	vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, raw_depth);
	vec4 view_pos = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
	view_pos.xyz /= view_pos.w;
	
	float depth_diff = abs(VERTEX.z - view_pos.z);

	float alpha = 1.0 - exp(-depth_diff * fog_density);
	
	alpha = clamp(alpha + (noise - 0.5) * 0.15 * alpha, 0.0, 1.0);

	ALBEDO = fog_color.rgb;
	ALPHA = alpha;
}
