extends SceneTree
# Принудительный ambient кодом: новый Environment COLOR x 2.0 -> WorldEnvironment.
var _frames := 0
var _scene: Node
var _setup := false

func _initialize() -> void:
	_scene = load("res://Scenes/main_scene.tscn").instantiate()
	get_root().add_child(_scene)
	_scene.set("name", "MainScene")
	current_scene = _scene

func _process(_d: float) -> bool:
	_frames += 1
	if not _setup:
		_setup = true
		var cam := Camera3D.new()
		get_root().add_child(cam)
		cam.set("global_position", Vector3(0, 28, 16))
		cam.set("rotation_degrees", Vector3(-55, 0, 0))
		cam.set("current", true)
	if _frames == 20:
		var we = get_root().find_child("WorldEnvironment", true, false)
		var env = Environment.new()
		env.set("ambient_light_source", 2) # COLOR
		env.set("ambient_light_color", Color(0.42, 0.46, 0.54))
		env.set("ambient_light_energy", 2.0)
		env.set("tonemap_mode", 3)
		we.set("environment", env)
		print("PROBE2 set runtime env, source=", env.get("ambient_light_source"))
	if _frames == 45:
		var shop = get_root().find_child("ShopView", true, false)
		if shop:
			shop.visible = false
		get_root().get_texture().get_image().save_png("C:/Temp/probe_env2.png")
		var im = Image.load_from_file("C:/Temp/probe_env2.png")
		var sum := 0.0
		var cnt := 0
		for x in range(150, 450, 4):
			for y in range(400, 600, 4):
				sum += im.get_pixel(x, y).get_luminance()
				cnt += 1
		print("PROBE2 floor mean=", sum / cnt)
		quit()
	return false
