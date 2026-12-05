extends SceneTree
## Почему Mount/wpn_back_mount/cyclon_B/plazmagan_B не видны в сцене?

func _walk(n: Node, depth: int) -> void:
	var line := ""
	for i in depth:
		line += "  "
	line += str(n.name, " [", n.get_class(), "]")
	if n is Node3D:
		line += str(" visible=", n.visible,
			" gscale=", n.global_transform.basis.get_scale(),
			" gpos=", n.global_position)
	print(line)
	for c in n.get_children():
		_walk(c, depth + 1)

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	root.add_child(sc)
	await process_frame
	await process_frame
	# включаем всю цепочку
	sc.get_node("Sockets/Mount").visible = true
	sc.get_node("Sockets/Mount/wpn_back_mount").visible = true
	sc.get_node("Sockets/Mount/wpn_back_mount/cyclon_B").visible = true
	sc.get_node("Sockets/Mount/wpn_back_mount/plazmagan_B").visible = true
	await process_frame
	_walk(sc.get_node("Sockets/Mount"), 0)
	quit(0)
