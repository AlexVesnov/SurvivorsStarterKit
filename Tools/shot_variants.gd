extends SceneTree
# 4 варианта освещения на блоке 2: база / SDFGI on / ambient 1.6 / без тени.
var _frames := 0
var _setup_done := false
var _scene: Node
var _env: Environment
var _dl: DirectionalLight3D
var _applied := -1

func _initialize() -> void:
	_scene = load("res://Scenes/main_scene.tscn").instantiate()
	get_root().add_child(_scene)
	_scene.set("name", "MainScene")
	current_scene = _scene

func _process(_dt: float) -> bool:
	_frames += 1
	if not _setup_done:
		_setup_done = true
		var cam := Camera3D.new()
		get_root().add_child(cam)
		cam.set("global_position", Vector3(0, 28, 16))
		cam.set("rotation_degrees", Vector3(-55, 0, 0))
		cam.set("current", true)
		var we: WorldEnvironment = _scene.find_child("WorldEnvironment", true, false)
		_env = we.environment
		_dl = _scene.find_child("DirectionalLight3D", true, false)
	if _frames == 120:
		var gm = get_root().get_node_or_null("GameManager")
		if gm:
			gm.call("DebugJumpToLevel", 1)
	var _stages = [300, 400, 500, 600]
	if _frames in _stages:
		_applied += 1
		match _applied:
			0:
				pass # база
			1:
				_env.sdfgi_enabled = true
			2:
				_env.sdfgi_enabled = false
				_env.ambient_light_energy = 1.6
			3:
				_env.ambient_light_energy = 0.55
				if _dl:
					_dl.shadow_enabled = false
		print("VAR: stage ", _applied, " at frame ", _frames)
	if _frames in [360, 460, 560, 660]:
		var idx := int((_frames - 360) / 100)
		var shop = get_root().find_child("ShopView", true, false)
		if shop:
			shop.visible = false
		get_root().get_texture().get_image().save_png("C:/Temp/var_%d.png" % idx)
		print("VAR: saved var_", idx)
		if shop:
			shop.visible = true
	if _frames > 700:
		quit()
	return false
