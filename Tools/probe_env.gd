extends SceneTree
# Диагностика окружения: печатаем параметры активного Environment и
# количество/позицию источников света в блоке 2. Скрин центра арены.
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
	if _frames == 30:
		var we = get_root().find_child("WorldEnvironment", true, false)
		var env = we.get("environment")
		print("PROBE env=", env.resource_path if env else "null")
		print("PROBE ambient_src=", env.get("ambient_light_source"),
			" color=", env.get("ambient_light_color"),
			" energy=", env.get("ambient_light_energy"))
		print("PROBE tonemap=", env.get("tonemap_mode"),
			" exposure=", env.get("tonemap_exposure"))
		print("PROBE sdfgi=", env.get("sdfgi_enabled"))
		var b2 = get_root().find_child("ArenaBlock2", true, false)
		var lights = b2.find_children("*", "Light3D", true, false) if b2 else []
		print("PROBE lights in block2: ", lights.size())
		for l in lights:
			print("   ", l.name, " type=", l.get_class(),
				" energy=", l.get("light_energy"),
				" pos=", (l as Node3D).global_position)
	if _frames == 40:
		quit()
	return false
