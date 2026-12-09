extends SceneTree
# Проверка фикса SDFGI-ребейка: реальный переход на уровень 2 через
# DebugJumpToLevel (тот же механизм, что FinishLevelExit → ReloadCurrentScene),
# наблюдение без вмешательства. GameManager сам зовёт ApplyArenaBlock + ребейк.
#   Godot -s Tools/arena_game_shot.gd -- --jump=1
var _frames := 0
var _setup_done := false
var _scene: Node
var _jump := -1
var _jumped := false

func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--jump="):
			_jump = int(a.trim_prefix("--jump="))
	_scene = load("res://Scenes/main_scene.tscn").instantiate()
	get_root().add_child(_scene)
	_scene.set("name", "MainScene")
	current_scene = _scene # иначе ReloadCurrentScene (DebugJumpToLevel) не работает
	print("ARENA: main loaded, jump=", _jump)

func _process(_dt: float) -> bool:
	_frames += 1
	if not _setup_done:
		_setup_done = true
		var cam := Camera3D.new()
		get_root().add_child(cam)
		cam.set("global_position", Vector3(0, 28, 16))
		cam.set("rotation_degrees", Vector3(-55, 0, 0))
		cam.set("current", true)
	if _frames == 120 and _jump >= 0 and not _jumped:
		_jumped = true
		var gm = get_root().get_node_or_null("GameManager")
		if gm:
			gm.call("DebugJumpToLevel", _jump)
			print("ARENA: jumped to level index ", _jump)
	if _frames > 120 and not is_instance_valid(_scene):
		_scene = get_root().get_node_or_null("MainScene")
	# даём SDFGI пересоздаться и прогреться ~2 секунды
	if _frames == 260 and is_instance_valid(_scene):
		get_root().get_texture().get_image().save_png("C:/Temp/arena_fix_check.png")
		print("ARENA: fix-check saved")
		quit()
	return false
