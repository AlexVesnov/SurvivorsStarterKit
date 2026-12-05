extends SceneTree
# Печатает глобальные позиции ключевых объектов парка.
func _initialize() -> void:
	var ps = load("res://Prefabs/Arena/arena_block1.tscn")
	var root = ps.instantiate()
	get_root().add_child(root)
	await process_frame
	var names := ["env_arch_1", "ParkPondRound", "ParkFountain", "Fountain", "Statue", "env_statue", "env_park_fence_1", "env_park_fence_2", "ParkPond1", "ParkPond2"]
	for n in names:
		var node = find_node(root, n)
		if node:
			print("POS ", n, " global=", (node as Node3D).global_position)
		else:
			print("POS ", n, " NOT FOUND")
	quit()

func find_node(n: Node, target: String) -> Node:
	if n.name == target:
		return n
	for c in n.get_children():
		var r = find_node(c, target)
		if r:
			return r
	return null
