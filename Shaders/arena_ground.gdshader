// Бленд трёх поверхностей пола арены по splat-маске (R=асфальт, G=плитка, B=газон).
// Плоскость 130×130 м, мировые координаты; у каждого слоя свой tile scale.
// Макро-вариация (крупный шум мирового масштаба) разбивает монотонность тайлинга.
shader_type spatial;
render_mode world_vertex_coords;

uniform sampler2D splat_mask : filter_linear, repeat_disable;
uniform sampler2D marking : filter_linear, repeat_disable;
// Осветление альбедо пола (08.12, вариант B): текстуры асфальта/бетона
// блоков 2–3 тёмные, без SDFGI арена читалась ночью — добираем яркость
// здесь, per-block через материал (блок 1 = 1.0).
uniform float albedo_boost = 1.0;

uniform sampler2D asphalt_albedo : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_normal : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_rough : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float asphalt_tile = 75.0;
uniform sampler2D pavement_albedo : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D pavement_normal : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D pavement_rough : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float pavement_tile = 54.0;

uniform sampler2D grass_albedo : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_normal : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_rough : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float grass_tile = 90.0;

varying vec2 world_uv;

void vertex() {
	// мировые XZ в метрах, далее нормируем на размер арены в fragment
	world_uv = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

// --- value-noise для макро-вариации (мировой масштаб, без текстур)
float hash21(vec2 p) {
	p = fract(p * vec2(234.34, 435.345));
	p += dot(p, p + 34.23);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x),
	           mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x), u.y);
}

float macro_noise(vec2 p) {
	return vnoise(p * 0.11) * 0.62 + vnoise(p * 0.31 + 17.7) * 0.38;
}

// анти-тайлинг: второй сэмпл той же текстуры, повёрнутый на 90° со сдвигом;
// градации крупнее, чем у макро-шума (иначе ломали бы и его работу)
float anti_tile(vec2 w) {
	return macro_noise(w * 2.1);
}

// нормал из повёрнутого на 90° сэмпла: крутим xy обратно в касательный базис
vec3 rotated_normal(vec3 n) {
	return vec3(n.y, 1.0 - n.x, n.z);
}

vec3 blend_normals(vec3 n1, vec3 n2, vec3 n3, vec3 w) {
	vec3 nm = n1 * w.x + n2 * w.y + n3 * w.z;
	return normalize(nm * 2.0 - 1.0);
}

void fragment() {
	vec2 arena_uv = (world_uv + vec2(195.0)) / 390.0; // плоскость 390×390 м, центр в (0,0)
	vec4 mask4 = texture(splat_mask, arena_uv);
	vec3 w = mask4.rgb;
	float w_gv = mask4.a; // гравий (дорожки парка)
	float wsum = max(w.r + w.g + w.b + w_gv, 0.001);
	w /= wsum;
	w_gv /= wsum;

	vec2 uv_a = arena_uv * asphalt_tile;
	vec2 uv_p = arena_uv * pavement_tile;
	vec2 uv_g = arena_uv * grass_tile;

	// UV второго (повёрнутого на 90°) сэмпла каждого слоя
	vec2 uv_a2 = vec2(uv_a.y, 1.0 - uv_a.x) + vec2(0.31, 0.77);
	vec2 uv_p2 = vec2(uv_p.y, 1.0 - uv_p.x) + vec2(0.31, 0.77);
	vec2 uv_g2 = vec2(uv_g.y, 1.0 - uv_g.x) + vec2(0.31, 0.77);
	float at = anti_tile(world_uv);

	vec3 alb_a = mix(texture(asphalt_albedo, uv_a).rgb,
	                 texture(asphalt_albedo, uv_a2).rgb, at);
	vec3 alb_p = mix(texture(pavement_albedo, uv_p).rgb,
	                 texture(pavement_albedo, uv_p2).rgb, at);
	vec3 alb_g = mix(texture(grass_albedo, uv_g).rgb,
	                 texture(grass_albedo, uv_g2).rgb, at);
	// гравий: сплошная земля с двухчастотным шумом (без тайлинга и нормалей,
	// иначе по краям лезли тёмные зубцы от плиточного нормал-мапа)
	float gn = macro_noise(world_uv * 1.9) * 0.62 + vnoise(world_uv * 8.7) * 0.38;
	vec3 alb_gv = mix(vec3(0.40, 0.295, 0.20), vec3(0.55, 0.43, 0.30), gn);
	vec3 alb = alb_a * w.x + alb_p * w.y + alb_g * w.z + alb_gv * w_gv;

	vec3 n_a = mix(texture(asphalt_normal, uv_a).rgb,
	               rotated_normal(texture(asphalt_normal, uv_a2).rgb), at);
	vec3 n_p = mix(texture(pavement_normal, uv_p).rgb,
	               rotated_normal(texture(pavement_normal, uv_p2).rgb), at);
	vec3 n_g = mix(texture(grass_normal, uv_g).rgb,
	               rotated_normal(texture(grass_normal, uv_g2).rgb), at);
	// гравий: плоская нормаль (0,0,1), иначе на чистом гравии сумма весов = 0
	// и normalize(vec3(0)) давал NaN -> чёрная земля в игре с SSIL/SSAO
	vec3 nrm = normalize((n_a * 2.0 - 1.0) * w.x + (n_p * 2.0 - 1.0) * w.y + (n_g * 2.0 - 1.0) * w.z + vec3(0.0, 0.0, 1.0) * w_gv);

	float r_a = mix(texture(asphalt_rough, uv_a).r, texture(asphalt_rough, uv_a2).r, at);
	float r_p = mix(texture(pavement_rough, uv_p).r, texture(pavement_rough, uv_p2).r, at);
	float r_g = mix(texture(grass_rough, uv_g).r, texture(grass_rough, uv_g2).r, at);
	float rough = r_a * w.x + r_p * w.y + r_g * w.z + 0.95 * w_gv;

	vec4 mark = texture(marking, arena_uv);

	// макро-вариация: по мировому шуму; у газона амплитуда выше (±14%),
	// иначе большие газоны читаются плоским зелёным полем
	float macro = macro_noise(world_uv);
	float amp_a = 0.91 + macro * 0.18;
	float amp_g = 0.86 + macro * 0.28;
	alb *= mix(vec3(amp_a), vec3(amp_g), w.z);
	rough *= 0.94 + macro * 0.12;

	ALBEDO = mix(alb, mark.rgb, mark.a) * albedo_boost;
	NORMAL_MAP = nrm;
	ROUGHNESS = clamp(rough, 0.0, 1.0);
	METALLIC = 0.0;
}
