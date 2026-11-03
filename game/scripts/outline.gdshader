shader_type spatial;
// Dark outline: draws the mesh a second time, inside out, pushed outward on screen by a fixed
// number of pixels, in flat dark ink. Working on screen keeps the line the same thickness on
// every model, whatever the model's own scale.
render_mode unshaded, cull_front, depth_draw_opaque;

uniform vec4 ink : source_color = vec4(0.05, 0.04, 0.07, 1.0);
uniform float width_px = 5.0;

void vertex() {
	vec4 clip = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	vec3 n_view = mat3(MODELVIEW_MATRIX) * NORMAL;
	vec2 dir = (PROJECTION_MATRIX * vec4(n_view, 0.0)).xy;
	float len = length(dir);
	if (len > 0.00001) {
		dir /= len;
		clip.xy += dir * width_px * 2.0 / VIEWPORT_SIZE * clip.w;
	}
	POSITION = clip;
}

void fragment() {
	ALBEDO = ink.rgb;
}
