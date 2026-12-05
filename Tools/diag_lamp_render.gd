extends SceneTree
## Проекция базы/вершины каждого фонаря через игровую камеру + снимок.
## ОКОННЫЙ запуск (headless не рендерит):
##   godot -s Tools/diag_lamp_render.gd -- [--wait N] [--out C:/tmp/lamps.png]

var _wait := 60
var _out := "C:\\tmp\\lamps_diag.png"

func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	var i := 0
	while i < args.size():
		match args[i]:
			"--wait": _wait = int(args[i + 1]); i += 2
			"--out": _out = args[i + 1]; i += 2
			_: i += 1
	call_deferred("_run")

func _run() -> void:
	var packed: PackedScene = load("res://Scenes/main_scene.tscn")
	var scene := packed.instantiate()
	root.add_child(scene)
	var hud: Node = scene.get_node_or_null("HUD")
	for k in range(_wait + 10):
		paused = false
		if hud != null:
			hud.set("visible", false)
		await process_frame

	var cam: Camera3D = scene.get_node_or_null("Player/Camera3D")
	if cam == null:
		print("ERROR: камера не найдена")
		quit(1)
		return
	var vp := root.get_viewport()
	print("камера pos=", cam.global_position, " rot=", cam.global_rotation)
	var lamps := scene.find_children("env_streetlamp_*", "Node3D", true, false)
	for lamp in lamps:
		var gt: Transform3D = lamp.global_transform
		var base := cam.unproject_position(gt.origin)
		var top := cam.unproject_position(gt.origin + Vector3(0, 6, 0))
		print("%s world=(%.1f, %.1f) base_px=(%.0f, %.0f) top_px=(%.0f, %.0f) delta_top-base=(%.0f, %.0f)" % [
			lamp.name, gt.origin.x, gt.origin.z,
			base.x, base.y, top.x, top.y, top.x - base.x, top.y - base.y])

	var img := root.get_texture().get_image()
	img.save_png(_out)
	print("saved ", _out)
	quit(0)
