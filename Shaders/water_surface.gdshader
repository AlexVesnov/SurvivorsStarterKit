// Вода пруда парка (блок 1). Решение 24.11: вода — процедурная плоскость,
// без Tripo-модели. Прозрачность + две бегущие нормали (value-noise),
// макро-вариация глубины по мировому шуму. Мировые координаты —
// рябь не «плывёт» вместе с мешем.
shader_type spatial;
render_mode world_vertex_coords, blend_mix, depth_draw_always;

uniform vec4 shallow_color : source_color = vec4(0.30, 0.52, 0.55, 0.72);
uniform vec4 deep_color : source_color = vec4(0.10, 0.26, 0.34, 0.86);
uniform float wave_speed = 0.18;      // м/с сдвиг нормалей
uniform float wave_scale = 0.55;      // частота ряби (м^-1)
uniform float normal_strength = 0.22;
uniform float roughness_value = 0.32; // высоко: камера сверху, иначе блик солнца вымывает цвет
uniform float edge_softness = 0.0;    // запас под будущую маску берега

varying vec2 world_uv;

void vertex() {
	world_uv = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

// --- value-noise (тот же семейный стиль, что у arena_ground.gdshader)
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

// нормаль из двух слоёв бегущего шума: слои едут в разные стороны,
// пересечение даёт живую рябь без повторяемых «пятен»
vec3 water_normal(vec2 w, float t) {
	vec2 p1 = w * wave_scale + vec2(t * wave_speed, t * wave_speed * 0.6);
	vec2 p2 = w * wave_scale * 2.3 - vec2(t * wave_speed * 0.7, -t * wave_speed);
	float h1 = vnoise(p1) * 0.66 + vnoise(p1 * 2.7 + 3.1) * 0.34;
	float h2 = vnoise(p2) * 0.66 + vnoise(p2 * 3.1 + 9.4) * 0.34;
	float e = 0.12;
	float dx = (vnoise(p1 + vec2(e, 0.0)) - h1) + (vnoise(p2 + vec2(e, 0.0)) - h2) * 0.5;
	float dz = (vnoise(p1 + vec2(0.0, e)) - h1) + (vnoise(p2 + vec2(0.0, e)) - h2) * 0.5;
	return normalize(vec3(-dx * normal_strength, 1.0, -dz * normal_strength));
}

void fragment() {
	float t = TIME;
	vec3 n = water_normal(world_uv, t);

	// макро-вариация «глубины»: крупные пятна чуть светлее/темнее,
	// чтобы плоскость не читалась заливкой одним цветом
	float macro = vnoise(world_uv * 0.09 + vec2(t * 0.02, 0.0)) * 0.62
	            + vnoise(world_uv * 0.27 + 17.7) * 0.38;
	vec4 col = mix(deep_color, shallow_color, clamp(macro * 1.15 - 0.08, 0.0, 1.0));

	// лёгкая светлая кромка на гребнях ряби — имитация блика
	float crest = clamp((n.x + n.z) * 2.0, 0.0, 1.0);
	col.rgb += vec3(0.10, 0.12, 0.12) * crest;

	ALBEDO = col.rgb;
	ALPHA = clamp(col.a + edge_softness, 0.0, 1.0);
	NORMAL_MAP = n;
	ROUGHNESS = roughness_value;
	METALLIC = 0.0;
	SPECULAR = 0.2;
}
