extends SceneTree
## PERF-00: воспроизводимый внешний benchmark настоящей main_scene.tscn.
## Запуск выполняет владелец через Tools/run_perf_p0.py. Production без этого
## скрипта не включает счётчики, неуязвимость или подавление декоративных FX.

const SCENARIOS = ["B00", "B01", "B02", "B03", "B04", "B05", "B06", "B07", "B08", "B09", "B10", "B11"]
const OMA_BUILD = [
	"res://Resources/Weapons/grom.tres",
	"res://Resources/Weapons/myasorubka.tres",
	"res://Resources/Weapons/kuvarda.tres",
	"res://Resources/Weapons/titan_blades.tres",
	"res://Resources/Weapons/oma_tesla.tres",
]
const ELEM_BUILD = [
	"res://Resources/Weapons/elem_fire_orb.tres",
	"res://Resources/Weapons/elem_ball_lightning.tres",
	"res://Resources/Weapons/elem_blaze.tres",
	"res://Resources/Weapons/elem_eternal_frost.tres",
	"res://Resources/Weapons/elem_earthquake.tres",
]
const COIN_LADDER = [0, 25, 50, 100, 200, 400, 600]
const B10_LEVELS = [1, 2, 1, 2]

var _scenario = "B00"
var _seed = 23012
var _repetition = 1
var _difficulty = 0
var _warmup_sec = 10.0
var _measure_sec = 120.0
var _quality = "high"
var _resolution = Vector2i(1920, 1080)
var _output_dir = ""
var _metadata: Dictionary = {}
var _base_path = ""

var _gm: Node
var _started = false
var _measuring = false
var _finished = false
var _warmup_started_us = 0
var _measure_started_us = 0
var _last_frame_us = 0
var _last_maintenance_us = 0
var _last_fx_us = 0
var _next_sample_sec = 0.0

var _frame_ms: Array[float] = []
var _process_ms: Array[float] = []
var _physics_ms: Array[float] = []
var _draw_calls: Array[float] = []
var _primitives: Array[float] = []
var _samples: Array[Dictionary] = []
var _events: Array[Dictionary] = []
var _frames_file: FileAccess
var _samples_file: FileAccess
var _sample_columns: Array[String] = []

var _transition_pending = false
var _transition_old_scene = 0
var _transition_deadline_us = 0
var _b09_stage = -1
var _b10_step = 0
var _b11_step = 0

func _initialize() -> void:
	process_frame.connect(_on_process_frame)
	call_deferred("_start")

func _start() -> void:
	var error = _parse_args()
	if not error.is_empty():
		_fail(error)
		return
	_repo_metadata()
	var stamp = Time.get_datetime_string_from_system().replace(":", "-")
	_base_path = "%s/PERF_%s_%s_%dx%d_seed%d_r%d_%s" % [
		_output_dir, _scenario, _quality, _resolution.x, _resolution.y,
		_seed, _repetition, stamp]
	root.mode = Window.MODE_WINDOWED
	root.size = _resolution
	_gm = root.get_node_or_null("GameManager")
	if _gm == null:
		_fail("Не найден autoload GameManager")
		return
	seed(_seed)
	_gm.DebugBeginPerformanceScenario(_scenario, _seed, _difficulty)
	var change_error = change_scene_to_file("res://Scenes/main_scene.tscn")
	if change_error != OK:
		_fail("change_scene_to_file(main_scene) вернул %d" % change_error)
		return
	await process_frame
	await process_frame
	if current_scene == null:
		_fail("MainScene не загрузилась")
		return
	_gm.DebugPreparePerformanceScene()
	_setup_scenario()
	# B11 начинает с настоящей смерти и перезагрузки ДО warmup.
	if _scenario == "B11":
		var old_scene = current_scene.get_instance_id()
		_gm.DebugKillPlayerForDiagnostics()
		_events.append({"event": "initial_death", "wall_sec": 0.0})
		var changed = await _wait_for_scene_change(old_scene)
		if not changed:
			_fail("B11: сцена не перезагрузилась после стартовой смерти")
			return
		_prepare_after_reload("initial_death")
	var now = Time.get_ticks_usec()
	_warmup_started_us = now
	_last_frame_us = now
	_last_maintenance_us = now
	_started = true
	print("[PERF] start scenario=%s seed=%d repetition=%d quality=%s resolution=%dx%d warmup=%.1fs measure=%.1fs" % [
		_scenario, _seed, _repetition, _quality, _resolution.x, _resolution.y,
		_warmup_sec, _measure_sec])

func _parse_args() -> String:
	var requested_quality = false
	for arg in OS.get_cmdline_user_args():
		var parts = arg.split("=", true, 1)
		var key = parts[0]
		var value = parts[1] if parts.size() > 1 else ""
		match key:
			"--scenario": _scenario = value.to_upper()
			"--seed": _seed = int(value)
			"--repetition": _repetition = int(value)
			"--difficulty": _difficulty = int(value)
			"--warmup-sec": _warmup_sec = float(value)
			"--measure-sec": _measure_sec = float(value)
			"--quality":
				_quality = value.to_lower()
				requested_quality = true
			"--resolution":
				var dimensions = value.to_lower().split("x")
				if dimensions.size() != 2:
					return "--resolution должен быть WIDTHxHEIGHT"
				_resolution = Vector2i(int(dimensions[0]), int(dimensions[1]))
			"--output-dir": _output_dir = value
	if not _scenario in SCENARIOS:
		return "Неизвестный --scenario=%s; допустимы %s" % [_scenario, str(SCENARIOS)]
	if not requested_quality:
		for arg in OS.get_cmdline_user_args():
			if arg.begins_with("--quality="):
				_quality = arg.trim_prefix("--quality=").to_lower()
	if not _quality in ["low", "medium", "high"]:
		return "--quality должен быть low, medium или high"
	if _warmup_sec < 0.0 or _measure_sec <= 0.0 or _repetition < 1:
		return "warmup >= 0, measure > 0 и repetition >= 1 обязательны"
	if _resolution.x < 320 or _resolution.y < 240:
		return "Слишком маленькое разрешение benchmark"
	if _output_dir.is_empty():
		_output_dir = ProjectSettings.globalize_path("res://../документы/замеры")
	else:
		_output_dir = ProjectSettings.globalize_path(_output_dir)
	var dir_error = DirAccess.make_dir_recursive_absolute(_output_dir)
	if dir_error != OK:
		return "Не удалось создать каталог отчётов: %s (ошибка %d)" % [_output_dir, dir_error]
	return ""

func _repo_metadata() -> void:
	var repo = ProjectSettings.globalize_path("res://").trim_suffix("/")
	var commit_output: Array = []
	OS.execute("git", PackedStringArray(["-C", repo, "rev-parse", "HEAD"]), commit_output, true)
	var commit = str(commit_output[0]).strip_edges() if commit_output.size() > 0 else "unavailable"
	var dirty_output: Array = []
	OS.execute("git", PackedStringArray(["-C", repo, "status", "--porcelain"]), dirty_output, true)
	var dirty_text = str(dirty_output[0]).strip_edges() if dirty_output.size() > 0 else ""
	_metadata = {
		"commit": commit,
		"working_tree_dirty": not dirty_text.is_empty(),
		"os": OS.get_name(),
		"os_version": OS.get_version(),
		"computer_name": OS.get_environment("COMPUTERNAME"),
		"cpu": OS.get_processor_name(),
		"logical_cpu_count": OS.get_processor_count(),
		"gpu": RenderingServer.get_video_adapter_name(),
		"gpu_api_version": RenderingServer.get_video_adapter_api_version(),
		"gpu_driver_info": str(OS.get_video_adapter_driver_info()),
		"godot": Engine.get_version_info(),
		"scenario": _scenario,
		"seed": _seed,
		"repetition": _repetition,
		"difficulty": _difficulty,
		"hero": "Elementalist" if _scenario == "B05" else "OMA",
		"quality_argument": _quality,
		"resolution": [_resolution.x, _resolution.y],
		"warmup_sec": _warmup_sec,
		"requested_measure_sec": _measure_sec,
		"user_args": OS.get_cmdline_user_args(),
		"vsync_mode": DisplayServer.window_get_vsync_mode(),
		"rng_limitation": "Общий RNG используют gameplay и FX; fixed seed не гарантирует lockstep-identical replay при разном FPS.",
	}

func _setup_scenario() -> void:
	match _scenario:
		"B00", "B09", "B10", "B11":
			_gm.DebugRemoveWeapons()
		"B01":
			_gm.DebugRemoveWeapons()
			_gm.DebugFillHorde(200)
		"B02":
			_gm.DebugSetDecorativeFxSuppressed(true)
			_equip(["res://Resources/Weapons/grom.tres"])
			_gm.DebugFillHorde(200)
		"B03":
			_equip(OMA_BUILD)
			_gm.DebugSpawnDurableTarget()
		"B04", "B06":
			_equip(OMA_BUILD)
			_gm.DebugFillHorde(200)
		"B05":
			_equip(ELEM_BUILD)
			_gm.DebugFillHorde(200)
		"B07":
			_gm.DebugRemoveWeapons()
			_gm.DebugSpawnEnemies("Warden", 8)
			_gm.DebugSpawnEnemies("Sergeant", 4)
			_gm.DebugFillHorde(200)
		"B08":
			_equip(OMA_BUILD)
			_gm.DebugMaintainFinalBossTrio()
			_gm.DebugFillHorde(200)

func _equip(paths: Array) -> void:
	var typed: Array[String] = []
	for path in paths:
		typed.append(str(path))
	_gm.DebugEquipWeapons(typed, 10, 3)

func _on_process_frame() -> void:
	if not _started or _finished or _gm == null:
		return
	var now = Time.get_ticks_usec()
	var frame_ms = float(now - _last_frame_us) / 1000.0
	_last_frame_us = now
	_tick_maintenance(now)
	if _scenario == "B06" and float(now - _last_fx_us) / 1000000.0 >= 0.25:
		_last_fx_us = now
		_gm.DebugSpawnFxPulse(6, 18, 4)
	if not _measuring:
		if float(now - _warmup_started_us) / 1000000.0 < _warmup_sec:
			return
		_begin_measurement(now)
	if _finished:
		return
	var elapsed = float(now - _measure_started_us) / 1000000.0
	_record_frame(elapsed, frame_ms)
	_tick_scenario(elapsed, now)
	if _finished:
		return
	if elapsed >= _next_sample_sec:
		_take_sample(elapsed)
		_next_sample_sec = elapsed + 1.0
	if elapsed >= _measure_sec and not _transition_pending:
		_finish()

func _begin_measurement(now: int) -> void:
	_measuring = true
	_measure_started_us = now
	_next_sample_sec = 0.0
	_gm.DebugResetPerformanceCounters()
	_frames_file = FileAccess.open(_base_path + "_frames.csv", FileAccess.WRITE)
	_samples_file = FileAccess.open(_base_path + "_samples.csv", FileAccess.WRITE)
	if _frames_file == null or _samples_file == null:
		_fail("Не удалось открыть CSV отчёты в " + _output_dir)
		return
	_frames_file.store_string("frame,elapsed_sec,frame_ms,process_ms,physics_ms,draw_calls,primitives\n")
	print("[PERF] measurement started: " + _base_path)

func _record_frame(elapsed: float, frame_ms: float) -> void:
	var process_ms = Performance.get_monitor(Performance.TIME_PROCESS) * 1000.0
	var physics_ms = Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000.0
	var draws = Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
	var primitives = Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME)
	_frame_ms.append(frame_ms)
	_process_ms.append(process_ms)
	_physics_ms.append(physics_ms)
	_draw_calls.append(draws)
	_primitives.append(primitives)
	_frames_file.store_string("%d,%.4f,%.4f,%.4f,%.4f,%d,%d\n" % [
		_frame_ms.size(), elapsed, frame_ms, process_ms, physics_ms, int(draws), int(primitives)])

func _tick_maintenance(now: int) -> void:
	if float(now - _last_maintenance_us) / 1000000.0 < 1.0:
		return
	_last_maintenance_us = now
	match _scenario:
		"B01", "B02", "B04", "B05", "B06", "B07", "B08":
			_gm.DebugFillHorde(200)
		"B09":
			if _b09_stage >= 0:
				_gm.DebugSetDiagnosticCoinCount(COIN_LADDER[_b09_stage])
	if _scenario == "B08":
		_gm.DebugMaintainFinalBossTrio()

func _tick_scenario(elapsed: float, now: int) -> void:
	if _transition_pending:
		if current_scene != null and current_scene.get_instance_id() != _transition_old_scene:
			_prepare_after_reload("transition_complete")
			_transition_pending = false
		elif now > _transition_deadline_us:
			_fail("%s: новая сцена не появилась за 10 с" % _scenario)
		return
	match _scenario:
		"B09":
			var stage_duration = _measure_sec / COIN_LADDER.size()
			var stage = mini(int(elapsed / stage_duration), COIN_LADDER.size() - 1)
			if stage != _b09_stage:
				_b09_stage = stage
				_gm.DebugSetDiagnosticCoinCount(COIN_LADDER[stage])
				_events.append({"event": "coin_stage", "elapsed_sec": elapsed,
					"stage": stage, "target_coins": COIN_LADDER[stage]})
		"B10":
			if _b10_step < B10_LEVELS.size() and elapsed >= 20.0 * (_b10_step + 1):
				var target_level = B10_LEVELS[_b10_step]
				_b10_step += 1
				_begin_transition("level_%d" % target_level, now)
				_gm.DebugJumpToLevel(target_level)
		"B11":
			if elapsed >= 15.0 * (_b11_step + 1):
				_b11_step += 1
				if _b11_step % 2 == 1:
					_begin_transition("victory", now)
					_gm.DebugVictoryAndReloadForDiagnostics()
				else:
					_begin_transition("death", now)
					_gm.DebugKillPlayerForDiagnostics()

func _begin_transition(event_name: String, now: int) -> void:
	_transition_pending = true
	_transition_old_scene = current_scene.get_instance_id() if current_scene != null else 0
	_transition_deadline_us = now + 10000000
	_events.append({"event": event_name + "_requested",
		"elapsed_sec": float(now - _measure_started_us) / 1000000.0,
		"old_scene": _transition_old_scene})

func _prepare_after_reload(reason: String) -> void:
	_gm.DebugPreparePerformanceScene()
	_gm.DebugRemoveWeapons()
	_events.append({"event": reason, "scene": current_scene.get_instance_id(),
		"elapsed_sec": _elapsed_now()})
	print("[PERF] scene ready event=%s instance=%d" % [reason, current_scene.get_instance_id()])

func _wait_for_scene_change(old_scene: int) -> bool:
	var deadline = Time.get_ticks_usec() + 10000000
	while current_scene == null or current_scene.get_instance_id() == old_scene:
		if Time.get_ticks_usec() > deadline:
			return false
		await process_frame
	await process_frame
	return true

func _take_sample(elapsed: float) -> void:
	var snapshot: Dictionary = _gm.DebugGetPerformanceSnapshot()
	var sample: Dictionary = {
		"elapsed_sec": elapsed,
		"video_mem_mb": Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED) / 1048576.0,
		"static_mem_mb": Performance.get_monitor(Performance.MEMORY_STATIC) / 1048576.0,
		"static_mem_max_mb": Performance.get_monitor(Performance.MEMORY_STATIC_MAX) / 1048576.0,
		"nodes": Performance.get_monitor(Performance.OBJECT_NODE_COUNT),
		"objects": Performance.get_monitor(Performance.OBJECT_COUNT),
		"physics_3d_active": Performance.get_monitor(Performance.PHYSICS_3D_ACTIVE_OBJECTS),
	}
	for key in snapshot:
		var value = snapshot[key]
		if typeof(value) == TYPE_DICTIONARY or typeof(value) == TYPE_ARRAY:
			sample[str(key)] = JSON.stringify(value)
		else:
			sample[str(key)] = value
	_samples.append(sample)
	if _sample_columns.is_empty():
		for key in sample:
			_sample_columns.append(str(key))
		_samples_file.store_string(_csv_line(_sample_columns) + "\n")
	var row: Array = []
	for column in _sample_columns:
		row.append(sample.get(column, ""))
	_samples_file.store_string(_csv_line(row) + "\n")

func _finish() -> void:
	if _finished:
		return
	_finished = true
	_take_sample(_elapsed_now())
	var final_snapshot: Dictionary = _gm.DebugGetPerformanceSnapshot()
	var actual_measure_sec = _elapsed_now()
	var frame_stats = _stats(_frame_ms)
	var process_stats = _stats(_process_ms)
	var physics_stats = _stats(_physics_ms)
	var draw_stats = _stats(_draw_calls)
	var primitive_stats = _stats(_primitives)
	var quality_manager = root.get_node_or_null("QualityManager")
	_metadata["quality_current"] = int(quality_manager.get("Current")) if quality_manager != null else -1
	_metadata["resolution_actual"] = [root.size.x, root.size.y]
	var report = {
		"schema": "superhero_survivors_perf_p0_v1",
		"metadata": _metadata,
		"actual_measure_sec": actual_measure_sec,
		"frames": _frame_ms.size(),
		"frame_time_ms": frame_stats,
		"process_time_ms": process_stats,
		"physics_time_ms": physics_stats,
		"draw_calls": draw_stats,
		"primitives": primitive_stats,
		"events": _events,
		"samples": _samples,
		"final_snapshot": final_snapshot,
		"notes": [
			"TIME_PROCESS/TIME_PHYSICS_PROCESS — мониторы Godot, секунды переведены в мс.",
			"Draw calls/primitives не измеряют прозрачный overdraw и не доказывают CPU/GPU-bound.",
			"Общий gameplay/FX RNG не даёт lockstep-identical replay при разном FPS.",
		],
	}
	var text = _format_report(report)
	_write_file(_base_path + ".json", JSON.stringify(report, "\t"))
	_write_file(_base_path + ".txt", text)
	if _frames_file != null:
		_frames_file.flush()
		_frames_file.close()
	if _samples_file != null:
		_samples_file.flush()
		_samples_file.close()
	_gm.DebugEndPerformanceScenario()
	print(text)
	print("[PERF] report=" + _base_path + ".json")
	quit(0)

func _format_report(report: Dictionary) -> String:
	var ft: Dictionary = report["frame_time_ms"]
	var proc: Dictionary = report["process_time_ms"]
	var phys: Dictionary = report["physics_time_ms"]
	var draws: Dictionary = report["draw_calls"]
	var prims: Dictionary = report["primitives"]
	var text = "=== PERF P0 %s ===\n" % _scenario
	text += "commit=%s dirty=%s quality=%s(current=%d) resolution=%dx%d seed=%d repetition=%d\n" % [
		_metadata["commit"], str(_metadata["working_tree_dirty"]), _quality,
		_metadata["quality_current"], root.size.x, root.size.y, _seed, _repetition]
	text += "frames=%d actual_time=%.3fs avg=%.3fms (%.2f FPS) p50=%.3f p95=%.3f p99=%.3f max=%.3f\n" % [
		_frame_ms.size(), report["actual_measure_sec"], ft["avg"], ft["fps"],
		ft["p50"], ft["p95"], ft["p99"], ft["max"]]
	text += "spikes: >16.7ms=%.3f%% >33.3ms=%.3f%% >50ms=%.3f%%\n" % [
		ft["over_16_7_pct"], ft["over_33_3_pct"], ft["over_50_pct"]]
	text += "process_ms avg=%.3f p95=%.3f p99=%.3f max=%.3f\n" % [proc["avg"], proc["p95"], proc["p99"], proc["max"]]
	text += "physics_ms avg=%.3f p95=%.3f p99=%.3f max=%.3f\n" % [phys["avg"], phys["p95"], phys["p99"], phys["max"]]
	text += "draw_calls avg=%.1f p95=%.0f max=%.0f\n" % [draws["avg"], draws["p95"], draws["max"]]
	text += "primitives avg=%.0f p95=%.0f max=%.0f\n" % [prims["avg"], prims["p95"], prims["max"]]
	if not _samples.is_empty():
		var last = _samples[-1]
		text += "memory: VRAM=%.1fMB static=%.1fMB nodes=%d objects=%d physics_active=%d\n" % [
			last["video_mem_mb"], last["static_mem_mb"], int(last["nodes"]),
			int(last["objects"]), int(last["physics_3d_active"])]
	var snapshot: Dictionary = report["final_snapshot"]
	text += "gauges: enemies=%s pool_active=%s pool_cached=%s fx_bursts=%s fx_ribbons=%s particles=%s lights=%s labels=%s coins=%s\n" % [
		str(snapshot.get("enemies_alive", 0)), str(snapshot.get("pool_active", 0)),
		str(snapshot.get("pool_cached", 0)), str(snapshot.get("fx_bursts", 0)),
		str(snapshot.get("fx_ribbons", 0)), str(snapshot.get("gpu_particles", 0)),
		str(snapshot.get("omni_lights", 0)), str(snapshot.get("damage_labels", 0)),
		str(snapshot.get("gold_coins", 0))]
	text += "vfx: quality=%s short_light_leases=%s active=%s cached=%s scene_generation=%s\n" % [
		str(snapshot.get("vfx_quality", "unknown")), str(snapshot.get("vfx_short_lights_active", 0)),
		str(snapshot.get("vfx_pool_active", 0)), str(snapshot.get("vfx_pool_cached", 0)),
		str(snapshot.get("vfx_scene_generation", 0))]
	var total_keys = ["separation_pairs", "separation_candidates", "hits", "raycasts",
		"enemies_spawned", "enemies_freed", "pool_acquires", "pool_created",
		"pool_release_requests", "pool_stored", "fx_bursts_created", "fx_bursts_freed",
		"fx_ribbons_created", "fx_ribbons_freed", "labels_shown", "labels_returned",
		"elem_projectiles_created", "elem_projectiles_freed", "coins_created", "coins_freed",
		"pooled_shot_timers", "synthetic_fx_pulses", "vfx_light_requests",
		"vfx_light_admitted", "vfx_light_rejected", "vfx_particle_layer_requests",
		"vfx_particle_layers_skipped", "vfx_gpu_trail_requests", "vfx_gpu_trails_skipped",
		"vfx_pool_acquires", "vfx_pool_created", "vfx_pool_releases", "vfx_pool_stored",
		"vfx_pool_dropped", "vfx_pool_generation_rejects"]
	text += "counters (total; per second):\n"
	for key in total_keys:
		var total = float(snapshot.get(key, 0))
		text += "  %s=%d; %.3f/s\n" % [key, int(total), total / maxf(report["actual_measure_sec"], 0.001)]
	text += "pools_by_key=" + JSON.stringify(snapshot.get("pools_by_key", {})) + "\n"
	text += "events=" + JSON.stringify(_events) + "\n"
	text += "Ограничение: fixed seed не обещает lockstep replay при разном FPS (общий gameplay/FX RNG).\n"
	return text

func _stats(values: Array[float]) -> Dictionary:
	if values.is_empty():
		return {"avg": 0.0, "fps": 0.0, "p50": 0.0, "p95": 0.0, "p99": 0.0, "max": 0.0,
			"over_16_7_pct": 0.0, "over_33_3_pct": 0.0, "over_50_pct": 0.0}
	var sorted = values.duplicate()
	sorted.sort()
	var sum = 0.0
	var over_16 = 0
	var over_33 = 0
	var over_50 = 0
	for value in values:
		sum += value
		if value > 16.7: over_16 += 1
		if value > 33.3: over_33 += 1
		if value > 50.0: over_50 += 1
	var avg = sum / values.size()
	return {
		"avg": avg, "fps": 1000.0 / avg if avg > 0.0 else 0.0,
		"p50": _percentile(sorted, 0.50), "p95": _percentile(sorted, 0.95),
		"p99": _percentile(sorted, 0.99), "max": sorted[-1],
		"over_16_7_pct": over_16 * 100.0 / values.size(),
		"over_33_3_pct": over_33 * 100.0 / values.size(),
		"over_50_pct": over_50 * 100.0 / values.size(),
	}

func _percentile(sorted: Array, quantile: float) -> float:
	if sorted.is_empty():
		return 0.0
	var index = clampi(int(ceil(sorted.size() * quantile)) - 1, 0, sorted.size() - 1)
	return float(sorted[index])

func _csv_line(values: Array) -> String:
	var cells: Array[String] = []
	for value in values:
		var text = str(value)
		if text.contains(",") or text.contains("\"") or text.contains("\n") or text.contains("\r"):
			text = "\"" + text.replace("\"", "\"\"") + "\""
		cells.append(text)
	return ",".join(cells)

func _write_file(path: String, content: String) -> void:
	var file = FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		push_error("[PERF] Не удалось записать " + path)
		return
	file.store_string(content)
	file.close()

func _elapsed_now() -> float:
	return float(Time.get_ticks_usec() - _measure_started_us) / 1000000.0 if _measuring else 0.0

func _fail(message: String) -> void:
	if _finished:
		return
	_finished = true
	push_error("[PERF] " + message)
	if _frames_file != null: _frames_file.close()
	if _samples_file != null: _samples_file.close()
	if _gm != null:
		_gm.DebugEndPerformanceScenario()
	quit(2)
