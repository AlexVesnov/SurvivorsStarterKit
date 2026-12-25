extends SceneTree
## Полное воспроизведение: реальная главная сцена, покупка chain_blades,
## трекинг дисков. Печатаем позицию/родителя дисков L/R и свободных дисков.

var _printed := 0

func _initialize() -> void:
	call_deferred("_run")

func _collect_discs(n: Node, out: Array) -> void:
	if n.name.begins_with("disc_"):
		out.append(n)
	for c in n.get_children():
		_collect_discs(c, out)

func _run() -> void:
	change_scene_to_file("res://Scenes/main_scene.tscn")
	for k in 90:
		await process_frame
	var player := root.get_node_or_null("/root/MainScene/Player")
	if player == null:
		print("FATAL: Player не найден")
		quit(1)
	var cfg = load("res://Resources/Weapons/chain_blades.tres")
	var w1: Node = load(cfg.WeaponScenePath).instantiate()
	w1.Config = cfg
	player.add_child(w1)
	var w: Node = load(cfg.WeaponScenePath).instantiate()
	w.Config = cfg
	player.add_child(w)
	print("оружие добавлено")
	for k in 400:
		await process_frame
		if k % 25 != 0:
			continue
		var discs: Array = []
		_collect_discs(root, discs)
		var line := "f" + str(k) + " discs=" + str(discs.size())
		for d in discs:
			var n3 := d as Node3D
			line += str(" [", d.name, "<", d.get_parent().name, ">", n3.global_position)
		print(line)
	quit(0)
