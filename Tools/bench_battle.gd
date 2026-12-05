extends SceneTree
# Бенчмарк боевой сцены: frametime + мониторы Performance, без правок сцены.
var _frames := 0
const WARMUP := 120
const TOTAL := 1500
var _last_us := 0
var _ft: Array = []        # мс с кадра (после разогрева)
var _dc: Array = []        # draw calls
var _prim: Array = []      # примитивы
var _max_ft := 0.0
var _scene: Node

func _initialize() -> void:
	_scene = load("res://Scenes/main_scene.tscn").instantiate()
	get_root().add_child(_scene)
	# диагностический режим --no-fx: выключаем пост-эффекты окружения ТОЛЬКО в рантайме
	# (файл сцены не трогаем) — чтобы оценить их вклад в frametime.
	# --quality=low|medium|high подхватывает автолоад QualityManager (этап A).
	if "--no-fx" in OS.get_cmdline_user_args():
		var we := _scene.find_child("WorldEnvironment", true, false)
		if we and we.environment:
			we.environment.ssao_enabled = false
			we.environment.ssil_enabled = false
			we.environment.sdfgi_enabled = false
			we.environment.glow_enabled = false
			print("NOFX: post-effects disabled at runtime")
	var csv := FileAccess.open("C:/Temp/bench_ft.csv", FileAccess.WRITE)
	csv.store_string("frame,ft_ms,draw_calls,prims\n")
	_csv = csv
	_last_us = Time.get_ticks_usec()

var _csv: FileAccess

func _process(_dt: float) -> bool:
	var now := Time.get_ticks_usec()
	var ft_ms := (now - _last_us) / 1000.0
	_last_us = now
	_frames += 1
	if _frames <= WARMUP:
		return false
	_ft.append(ft_ms)
	var d := Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
	var p := Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME)
	_dc.append(d)
	_prim.append(p)
	_csv.store_string("%d,%.2f,%d,%d\n" % [_frames, ft_ms, int(d), int(p)])
	if _frames >= TOTAL:
		_report()
		quit()
	return false

func _report() -> void:
	var n := _ft.size()
	_ft.sort()
	var avg := 0.0
	for v in _ft:
		avg += v
	avg /= n
	var p50: float = _ft[int(n * 0.50)]
	var p95: float = _ft[int(n * 0.95)]
	var p99: float = _ft[int(n * 0.99)]
	var mx: float = _ft[n - 1]
	var over33 := 0
	var over50 := 0
	for v in _ft:
		if v > 33.3:
			over33 += 1
		if v > 50.0:
			over50 += 1
	var fps := 1000.0 / avg
	var qm := root.get_node_or_null("QualityManager")
	var q := -1
	if qm:
		q = int(qm.get("Current")) # 0=Low 1=Medium 2=High (C#-enum)
	var out := "=== BENCH main_scene ===\n"
	out += "quality=%d frames=%d avg=%.2fms (%.1f fps) p50=%.2f p95=%.2f p99=%.2f max=%.2f\n" % [q, n, avg, fps, p50, p95, p99, mx]
	out += "spikes: >33ms=%d (%.1f%%) >50ms=%d (%.1f%%)\n" % [over33, over33 * 100.0 / n, over50, over50 * 100.0 / n]
	_dc.sort()
	_prim.sort()
	out += "draw_calls avg=%d p95=%d max=%d\n" % [_avg(_dc), _dc[int(n * 0.95)], _dc[n - 1]]
	out += "primitives avg=%d p95=%d max=%d (%.2fM max)\n" % [_avg(_prim), _prim[int(n * 0.95)], _prim[n - 1], _prim[n - 1] / 1e6]
	out += "video_mem=%.1f MB\n" % (Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED) / 1048576.0)
	out += "static_mem=%.1f MB nodes=%d objs=%d\n" % [
		Performance.get_monitor(Performance.MEMORY_STATIC) / 1048576.0,
		Performance.get_monitor(Performance.OBJECT_NODE_COUNT),
		Performance.get_monitor(Performance.OBJECT_COUNT)]
	out += "phys_3d_active=%.0f phys_proc=%.3fms idle_proc=%.3fms\n" % [
		Performance.get_monitor(Performance.PHYSICS_3D_ACTIVE_OBJECTS),
		Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS),
		Performance.get_monitor(Performance.TIME_PROCESS)]
	print(out)
	var f := FileAccess.open("C:/Temp/bench_result.txt", FileAccess.WRITE)
	f.store_string(out)

func _avg(a: Array) -> int:
	var s := 0.0
	for v in a:
		s += v
	return int(s / a.size())
