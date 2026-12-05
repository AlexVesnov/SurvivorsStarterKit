extends SceneTree
func _initialize() -> void:
	var ps = load("res://Prefabs/Arena/arena_block1.tscn")
	var root = ps.instantiate()
	get_root().add_child(root)
	await process_frame
	_walk(root)
	quit()

func _walk(n: Node) -> void:
	var nm := str(n.name).to_lower()
	if n is Node3D and (nm.contains("fence") or nm.contains("arch") or nm.contains("hedge") or nm.contains("bush")):
		print("FENCE ", n.name, " global=", (n as Node3D).global_position)
	for c in n.get_children():
		_walk(c)
