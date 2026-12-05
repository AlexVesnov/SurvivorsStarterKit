extends SceneTree
## Мировая ориентация откалиброванного диска в сцене (для горизонтального
## полёта снаряда: повторяем её у запасных дисков).

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	root.add_child(sc)
	await process_frame
	await process_frame
	for p in ["Sockets/ShoulderL/chain_blades_L/chain_blades_disc_L",
			"Sockets/ShoulderR/chain_blades_R/chain_blades_disc_R"]:
		var m: Node3D = sc.get_node(p)
		var g: Basis = m.global_transform.basis.orthonormalized()
		print(p, " global euler=", g.get_euler() * 180.0 / PI)
		# локальная ось, которая указывает вверх в мире (ось вращения диска)
		print("  localY in world: ", g.y, "  localZ in world: ", g.z)
	quit(0)
