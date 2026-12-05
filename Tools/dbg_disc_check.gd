extends SceneTree
## Проверка: сцена парсится, диски на месте.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	root.add_child(sc)
	await process_frame
	var dl := sc.get_node_or_null("Sockets/ShoulderL/chain_blades_L/chain_blades_disc_L")
	var dr := sc.get_node_or_null("Sockets/ShoulderR/chain_blades_R/chain_blades_disc_R")
	print("disc L: ", dl != null, "  disc R: ", dr != null)
	quit(0)
