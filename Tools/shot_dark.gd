extends SceneTree
# Рендер арены в реальной игровой сцене (quality-пресеты, свет main_scene)
# с проходом через магазин: магазин прячем, кадры после него.
#   Godot -s Tools/shot_dark.gd -- --jump=1
var _frames := 0
var _setup_done := false
var _scene: Node
var _jump := -1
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
	print("SHOT: main loaded, jump=", _jump)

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
			print("SHOT: jumped to level index ", _jump)
	if _frames in [400, 700, 1000] and _saved < 3:
		var shop = get_root().find_child("ShopView", true, false)
		if shop:
			shop.visible = false
		get_root().get_texture().get_image().save_png("C:/Temp/dark_shot_%d_%d.png" % [_jump, _saved])
		print("SHOT: saved ", _jump, " idx ", _saved)
		if shop:
			shop.visible = true
		_saved += 1
	if _frames > 1060:
		quit()
	return false
