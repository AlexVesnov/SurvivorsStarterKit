extends SceneTree
# Скрины ДО включения SDFGI (EnableSdfgiLate срабатывает на ~90 кадре
# после загрузки сцены): вид арены при ручном освещении без GI —
# базовая линия варианта B. Прыжок на --jump=N, скрины на 25/45/65 кадре.
#   Godot -s Tools/shot_nosdfgi.gd -- --jump=1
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
	print("NOGI: main loaded, jump=", _jump)

func _process(_dt: float) -> bool:
	_frames += 1
	if not _setup_done:
		_setup_done = true
		var cam := Camera3D.new()
		get_root().add_child(cam)
		cam.set("global_position", Vector3(0, 28, 16))
		cam.set("rotation_degrees", Vector3(-55, 0, 0))
		cam.set("current", true)
	if _frames in [30, 50] and _saved < 1:
		# блок 1 ДО SDFGI (если прыжок случится позже)
		var shop0 = get_root().find_child("ShopView", true, false)
		if shop0:
			shop0.visible = false
		get_root().get_texture().get_image().save_png("C:/Temp/nogi_b1_%d.png" % _frames)
		if shop0:
			shop0.visible = true
		_saved += 1
	if _frames == 70 and not _jumped:
		_jumped = true
		var gm = get_root().get_node_or_null("GameManager")
		if gm:
			gm.call("DebugJumpToLevel", _jump)
			print("NOGI: jumped to level index ", _jump)
	# после перезагрузки кадры идут снова с малых чисел? нет — SceneTree
	# тот же, _frames продолжает расти; перезагрузка занимает ~5-10 кадров,
	# enable на ~90 ПОСЛЕ перезагрузки. Скрины: 95/115/135 (до enable).
	if _jumped and _frames in [95, 115, 135]:
		var shop = get_root().find_child("ShopView", true, false)
		if shop:
			shop.visible = false
		get_root().get_texture().get_image().save_png(
			"C:/Temp/nogi_j%d_%d.png" % [_jump, _frames])
		print("NOGI: saved jump=", _jump, " frame=", _frames)
	if _frames > 160:
		quit()
	return false
