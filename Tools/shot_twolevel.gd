extends SceneTree
# Двухуровневый прогон: блок 1 с кадра 0 (SDFGI включится сам на ~90),
# затем DebugJumpToLevel -> блок 2, скрины после. Проверка чистоты пола порта.
#   Godot -s Tools/shot_twolevel.gd -- --jump=1
var _frames := 0
var _setup_done := false
var _scene: Node
var _jump := 1
var _jumped := false
var _saved := 0

func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--jump="):
			_jump = int(a.trim_prefix("--jump="))
	_scene = load("res://Scenes/main_scene.tscn").instantiate()
	get_root().add_child(_scene)
	_scene.set("name", "MainScene")
	current_scene = _scene
	print("TWO: main loaded, jump=", _jump)

func _process(_dt: float) -> bool:
	_frames += 1
	if not _setup_done:
		_setup_done = true
		var cam := Camera3D.new()
		get_root().add_child(cam)
		cam.set("global_position", Vector3(0, 28, 16))
		cam.set("rotation_degrees", Vector3(-55, 0, 0))
		cam.set("current", true)
	if _frames == 500 and not _jumped:
		_jumped = true
		var gm = get_root().get_node_or_null("GameManager")
		if gm:
			gm.call("DebugJumpToLevel", _jump)
			print("TWO: jumped to level index ", _jump)
	if _frames in [900, 1100, 1300] and _saved < 3:
		var shop = get_root().find_child("ShopView", true, false)
		if shop:
			shop.visible = false
		get_root().get_texture().get_image().save_png("C:/Temp/two_%d.png" % _saved)
		print("TWO: saved idx ", _saved)
		if shop:
			shop.visible = true
		_saved += 1
	if _frames > 1360:
		quit()
	return false
