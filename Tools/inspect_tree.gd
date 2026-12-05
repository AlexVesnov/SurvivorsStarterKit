# Печатает дерево узлов GLB.
# Использование: Godot --headless -s Tools/inspect_tree.gd -- <glb>

extends SceneTree

func _initialize():
	var args: Array = OS.get_cmdline_user_args()
	if args.is_empty():
		print("usage: inspect_tree.gd <glb>")
		quit(1)
		return
	var packed: PackedScene = load(args[0])
	if packed == null:
		print("ERR load ", args[0])
		quit(1)
		return
	var node: Node = packed.instantiate()
	_print_tree(node, 0)
	node.queue_free()
	quit(0)

func _print_tree(node: Node, depth: int) -> void:
	var extra: String = ""
	if node is MeshInstance3D:
		extra = " [MeshInstance3D surfaces=%d]" % node.mesh.get_surface_count()
	print(" ".repeat(depth * 2) + node.name + " (" + node.get_class() + ")" + extra)
	for child in node.get_children():
		_print_tree(child, depth + 1)
