extends SceneTree

## Интеграционный харнесс переходов. Не исправляет и не подменяет RunState:
## если SourceId теряется или модификаторы дублируются, завершается ошибкой.
## Запуск (после сборки): godot --headless --path . -s Tools/check_run_state_transitions.gd

var _errors: Array[String] = []

func _initialize() -> void:
	call_deferred("_run")

func _settle_frames(count: int = 4) -> void:
	for _i in range(count):
		await process_frame

func _stat_values(snapshot: Dictionary) -> Array:
	var result: Array = []
	for stat in snapshot.get("stats", []):
		result.append({"stat": stat["stat"], "additive": stat["additive"], "multiplicative": stat["multiplicative"]})
	result.sort_custom(func(a, b): return str(a) < str(b))
	return result

func _expect(label: String, condition: bool, detail: String = "") -> void:
	if condition:
		print("OK: ", label)
	else:
		_errors.append(label + (": " + detail if not detail.is_empty() else ""))
		printerr("FAIL: ", _errors.back())

func _compare_transition(before: Dictionary, after: Dictionary, target: int) -> void:
	_expect("индекс уровня %d" % target, after.get("level_index") == target,
		"ожидался %d, получен %s" % [target, after.get("level_index")])
	_expect("создан новый экземпляр сцены", before.get("scene_instance_id") != after.get("scene_instance_id"),
		"%s → %s" % [before.get("scene_instance_id"), after.get("scene_instance_id")])
	_expect("оружие, уровни, грейды, вложения и Current сохранены",
		before.get("weapons") == after.get("weapons"),
		"до=%s после=%s" % [before.get("weapons"), after.get("weapons")])
	_expect("значения модификаторов не дублируются", _stat_values(before) == _stat_values(after),
		"до=%s после=%s" % [_stat_values(before), _stat_values(after)])
	_expect("SourceId модификаторов сохраняют идентичность",
		before.get("stats") == after.get("stats"),
		"до=%s после=%s" % [before.get("stats"), after.get("stats")])
	_expect("итоговые характеристики сохранены", before.get("final_stats") == after.get("final_stats"),
		"до=%s после=%s" % [before.get("final_stats"), after.get("final_stats")])
	_expect("уровень героя и золото сохранены",
		before.get("player_level") == after.get("player_level") and before.get("gold") == after.get("gold"),
		"до=%s/%s после=%s/%s" % [before.get("player_level"), before.get("gold"), after.get("player_level"), after.get("gold")])

func _run() -> void:
	var change_error := change_scene_to_file("res://Scenes/main_scene.tscn")
	_expect("загрузка main_scene.tscn", change_error == OK, "код %d" % change_error)
	if change_error != OK:
		quit(1)
		return
	await _settle_frames()
	paused = true # не даём бою менять HP/золото между диагностическими снимками
	var game := root.get_node_or_null("GameManager")
	_expect("autoload GameManager доступен", game != null)
	if game == null:
		quit(1)
		return
	game.DebugPrepareTransitionBaseline("res://Resources/Weapons/grom.tres", 1, 1, 25)
	var before: Dictionary = game.GetRunStateSnapshot()
	_expect("детерминированное оружие создано", before.get("weapons", []).size() >= 1)
	for target in [1, 2, 3, 2]:
		game.DebugJumpToLevel(target)
		await _settle_frames(6)
		var after: Dictionary = game.GetRunStateSnapshot()
		_compare_transition(before, after, target)
		before = after
	paused = false
	print("TRANSITION CHECK: ", "OK" if _errors.is_empty() else "%d ошибок" % _errors.size())
	quit(0 if _errors.is_empty() else 1)
