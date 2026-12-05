extends SceneTree
## Рендер одного предмета окружения свободной камерой (ОКОННЫЙ запуск):
##   godot -s Tools/shot_props.gd -- --model env_bus.glb --out C:/tmp/bus.png
##   godot -s Tools/shot_props.gd -- --scene --target -30,7.5 --dist 25 --out C:/tmp/lamp.png
## --scene — рендер environment_block1.tscn вокруг --target x,z.

var _out := "C:\\tmp\\prop.png"
var _model := ""
var _scene_mode := false
var _target := Vector3.ZERO
var _dist := 12.0
var _pitch_deg := 0.0  # >0 — камера как в игре (кабанчик сверху)

func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	var i := 0
	while i < args.size():
		match args[i]:
			"--out": _out = args[i + 1]; i += 2
			"--model": _model = args[i + 1]; i += 2
			"--scene": _scene_mode = true; i += 1
			"--target":
				var p := args[i + 1].split(",")
				_target = Vector3(float(p[0]), 0.0, float(p[1]))
				i += 2
			"--dist": _dist = float(args[i + 1]); i += 2
			"--pitch": _pitch_deg = float(args[i + 1]); i += 2
			_: i += 1
	call_deferred("_run")

func _run() -> void:
	if _scene_mode:
		var packed: PackedScene = load("res://Prefabs/Arena/environment_block1.tscn")
		var n := packed.instantiate()
		root.add_child(n)
	else:
		if _model == "":
			print("ERROR: укажи --model или --scene")
			quit(1)
			return
		var path: String = _model if _model.begins_with("res://") \
			else "res://Objects/Models/Environment/City_Block1/" + _model
		var packed: PackedScene = load(path)
		if packed == null:
			print("ERROR: не загрузился ", _model)
			quit(1)
			return
		root.add_child(packed.instantiate())

	var cam := Camera3D.new()
	root.add_child(cam)
	if _pitch_deg > 0.0:
		# камера как у игрока: наклон сверху, высота ~ dist·sin(pitch)
		var h: float = _dist * sin(deg_to_rad(_pitch_deg))
		var r: float = _dist * cos(deg_to_rad(_pitch_deg))
		cam.position = _target + Vector3(0, h, r)
		cam.fov = 75.0
	else:
		cam.position = _target + Vector3(_dist, _dist * 0.9, _dist)
	cam.look_at(_target + Vector3(0, 1, 0), Vector3.UP)
	cam.current = true

	# Освещение для контрольных рендеров (трипо-модели с эмиссией/текстурами)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -30, 0)
	sun.light_energy = 1.6
	root.add_child(sun)
	var fill := DirectionalLight3D.new()
	fill.rotation_degrees = Vector3(-20, 140, 0)
	fill.light_energy = 0.7
	root.add_child(fill)
	var env := WorldEnvironment.new()
	var e := Environment.new()
	e.background_mode = Environment.BG_COLOR
	e.background_color = Color(0.35, 0.37, 0.4)
	e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color = Color(0.55, 0.57, 0.6)
	e.ambient_light_energy = 1.0
	env.environment = e
	root.add_child(env)

	for k in 30:
		await process_frame
	var img := root.get_texture().get_image()
	var err := img.save_png(_out)
	print("SHOT saved=%s err=%s" % [_out, err])
	quit(0 if err == OK else 1)
