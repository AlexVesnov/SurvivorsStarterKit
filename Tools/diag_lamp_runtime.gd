extends SceneTree
## Проверка поворота фонарей в РАБОЧЕЙ сцене после N кадров:
##   godot -s Tools/diag_lamp_runtime.gd -- [--wait N]
## Печатает euler-углы каждого env_streetlamp_* в главной сцене.

var _wait := 40

func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	var i := 0
	while i < args.size():
		if args[i] == "--wait":
			_wait = int(args[i + 1]); i += 2
		else:
			i += 1
	call_deferred("_run")

func _run() -> void:
	var packed: PackedScene = load("res://Scenes/main_scene.tscn")
	var scene := packed.instantiate()
	root.add_child(scene)
	for k in range(_wait + 5):
		paused = false
		await process_frame
	var lamps := scene.find_children("env_streetlamp_*", "Node3D", true, false)
	print("НАЙДЕНО ФОНАРЕЙ: ", lamps.size())
	for lamp in lamps:
		var gt: Transform3D = lamp.global_transform
		var e := gt.basis.get_euler()
		var up := gt.basis.y
		print("%s pos=(%.1f, %.1f) euler=(%.2f, %.2f, %.2f) up=(%.2f, %.2f, %.2f)" % [
			lamp.name, gt.origin.x, gt.origin.z,
			rad_to_deg(e.x), rad_to_deg(e.y), rad_to_deg(e.z),
			up.x, up.y, up.z])
		for ch in lamp.get_children():
			var cgt: Transform3D = ch.global_transform
			var ce := cgt.basis.get_euler()
			var cup := cgt.basis.y
			var script_name: String = ch.get_script().resource_path if ch.get_script() else "нет"
			print("   дочерний %-8s %-14s euler=(%.2f, %.2f, %.2f) up=(%.2f, %.2f, %.2f) script=%s" % [
				ch.name, ch.get_class(),
				rad_to_deg(ce.x), rad_to_deg(ce.y), rad_to_deg(ce.z),
				cup.x, cup.y, cup.z, script_name])
	quit(0)
