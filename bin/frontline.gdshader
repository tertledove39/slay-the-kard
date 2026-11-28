shader_type canvas_item;

uniform float alpha_at_v0 = 0.5; // V = 0 时的 alpha
uniform float alpha_at_v1 = 0.0; // V = 1 时的 alpha

void fragment() {
	vec4 col = texture(TEXTURE, UV);
	float a = mix(alpha_at_v0, alpha_at_v1, UV.y);
	COLOR = vec4(col.rgb, col.a * a);
}
