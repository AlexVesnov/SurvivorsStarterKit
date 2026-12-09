extends SceneTree
# Скриншот пола арены: загружает сцену арены напрямую, камера сверху.
#   Godot -s Tools/arena_shot.gd -- --block=2
# Настройка — в первом _process: в _initialize дерево ещё не готово
# (Position/GlobalPosition на свежие ноды не ставятся).
var _frames := 0
var _setup_done := false
var _target: String
var _scene: Node

func _initialize() -> void:
	var block := "1"
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--block="):
			block = a.trim_prefix("--block=")
	_target = "res://Prefabs/Arena/arena_block%s.tscn" % block
	_scene = load(_target).instantiate()
	get_root().add_child(_scene)
	print("ARENA: loaded ", _target)

func _process(_dt: float) -> bool:
	_frames += 1
	if not _setup_done:
		_setup_done = true
		var cam := Camera3D.new()
		print("ARENA: root=", get_root(), " cam valid pre-add=", is_instance_valid(cam))
		get_root().add_child(cam)
		print("ARENA: cam parent=", cam.get_parent(), " inside=", cam.is_inside_tree(), " valid=", is_instance_valid(cam))
		cam.set("global_position", Vector3(0, 95, 0.1))
		cam.set("rotation_degrees", Vector3(-90, 0, 0))
		cam.set("current", true)
		# Света в сцене нет — без него текстуры не прочитать.
		var sun := DirectionalLight3D.new()
		get_root().add_child(sun)
		sun.set("global_rotation_degrees", Vector3(-50, -30, 0))
		sun.set("light_energy", 1.0)
		var env := WorldEnvironment.new()
		var e := Environment.new()
		e.set("background_mode", Environment.BG_COLOR)
		e.set("background_color", Color(0.35, 0.45, 0.6))
		e.set("ambient_light_source", Environment.AMBIENT_SOURCE_COLOR)
		e.set("ambient_light_color", Color(0.8, 0.8, 0.85))
		e.set("ambient_light_energy", 0.55)
		env.set("environment", e)
		get_root().add_child(env)
	if _frames == 30:
		var img := get_root().get_texture().get_image()
		img.save_png("C:/Temp/arena_%s.png" % _target.get_file().get_basename())
		print("ARENA: saved")
		quit()
	return false
