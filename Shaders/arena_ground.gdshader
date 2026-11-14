// Бленд трёх поверхностей пола арены по splat-маске (R=асфальт, G=плитка, B=газон).
// Плоскость 200×200, UV 0..1 на всю арену; у каждого слоя свой tile scale.
shader_type spatial;
render_mode world_vertex_coords;

uniform sampler2D splat_mask : filter_linear, repeat_disable;
uniform sampler2D marking : filter_linear, repeat_disable;

uniform sampler2D asphalt_albedo : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_normal : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_rough : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float asphalt_tile = 25.0;

uniform sampler2D pavement_albedo : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D pavement_normal : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D pavement_rough : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float pavement_tile = 18.0;

uniform sampler2D grass_albedo : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_normal : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_rough : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float grass_tile = 30.0;

varying vec2 world_uv;

void vertex() {
	// мировые XZ в метрах, далее нормируем на размер арены (200) в fragment
	world_uv = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

vec3 blend_normals(vec3 n1, vec3 n2, vec3 n3, vec3 w) {
	vec3 nm = n1 * w.x + n2 * w.y + n3 * w.z;
	return normalize(nm * 2.0 - 1.0);
}

void fragment() {
	vec2 arena_uv = (world_uv + vec2(65.0)) / 130.0; // плоскость 130×130 м, центр в (0,0)
	vec3 w = texture(splat_mask, arena_uv).rgb;
	float wsum = max(w.r + w.g + w.b, 0.001);
	w /= wsum;

	vec2 uv_a = arena_uv * asphalt_tile;
	vec2 uv_p = arena_uv * pavement_tile;
	vec2 uv_g = arena_uv * grass_tile;

	vec3 alb = texture(asphalt_albedo, uv_a).rgb * w.x
		+ texture(pavement_albedo, uv_p).rgb * w.y
		+ texture(grass_albedo, uv_g).rgb * w.z;

	vec3 nrm = blend_normals(
		texture(asphalt_normal, uv_a).rgb,
		texture(pavement_normal, uv_p).rgb,
		texture(grass_normal, uv_g).rgb, w);

	float rough = texture(asphalt_rough, uv_a).r * w.x
		+ texture(pavement_rough, uv_p).r * w.y
		+ texture(grass_rough, uv_g).r * w.z;

	vec4 mark = texture(marking, arena_uv);

	ALBEDO = mix(alb, mark.rgb, mark.a);
	NORMAL_MAP = nrm;
	ROUGHNESS = rough;
	METALLIC = 0.0;
}
