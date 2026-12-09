extends SceneTree
# Дихотомия тёмного пола блока 2: 1) база 2) без тени солнца 3) белый материал пола.
var _frames := 0
var _setup_done := false
var _scene: Node
var _env: Environment
var _dl: DirectionalLight3D
var _ground: MeshInstance3D
var _stage := -1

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
	if _frames == 320:
		_stage = 0
		_shot("bisect_0_base")
	if _frames == 420:
		_stage = 1
		if _dl:
			_dl.shadow_enabled = false
		_shot("bisect_1_noshadow")
	if _frames == 520:
		_stage = 2
		if _dl:
			_dl.shadow_enabled = true
		var g = get_root().find_child("Surface", true, false)
		if g and g is MeshInstance3D:
			_ground = g
			var white := StandardMaterial3D.new()
			white.albedo_color = Color(0.8, 0.8, 0.8)
			_ground.set_surface_override_material(0, white)
		_shot("bisect_2_whitemat")
	if _frames > 620:
		quit()
	return false

func _shot(name: String) -> void:
	var shop = get_root().find_child("ShopView", true, false)
	if shop:
		shop.visible = false
	get_root().get_texture().get_image().save_png("C:/Temp/%s.png" % name)
	print("BISECT: saved ", name)
	if shop:
		shop.visible = true
