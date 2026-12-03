// 建模预览临时参考：世界坐标每格（1 Godot 单位）接缝画黑线，XYZ 三轴。
// 仅 tests/tools 预览使用；export_presets 已 exclude tests/*，不进发布包。
shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never, shadows_disabled;

uniform vec4 line_color : source_color = vec4(0.0, 0.0, 0.0, 0.92);
uniform float cell_size : hint_range(0.25, 4.0, 0.25) = 1.0;
uniform float line_width : hint_range(0.005, 0.08, 0.001) = 0.028;

varying vec3 world_pos;
varying vec3 world_normal;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 cell = world_pos / cell_size;
	vec3 to_seam = min(fract(cell), 1.0 - fract(cell));
	float half_w = max(line_width / cell_size, 0.001);
	// 面法线主轴不参与：避免盒面贴着整数平面时整面涂黑。
	vec3 n = abs(world_normal);
	bool on_x = to_seam.x < half_w && n.x < 0.55;
	bool on_y = to_seam.y < half_w && n.y < 0.55;
	bool on_z = to_seam.z < half_w && n.z < 0.55;
	if (!(on_x || on_y || on_z)) {
		discard;
	}
	ALBEDO = line_color.rgb;
	ALPHA = line_color.a;
}
