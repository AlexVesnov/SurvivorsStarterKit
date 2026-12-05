# Печатает параметры материалов GLB (для перекраски).
# Использование: Godot --headless -s Tools/inspect_material.gd -- <glb>

extends SceneTree

func _initialize():
	var args: Array = OS.get_cmdline_user_args()
	if args.is_empty():
		print("usage: inspect_material.gd <glb>")
		quit(1)
		return
	var packed: PackedScene = load(args[0])
	if packed == null:
		print("ERR load ", args[0])
		quit(1)
		return
	var node: Node = packed.instantiate()
	_collect(node)
	node.queue_free()
	quit(0)

func _collect(node: Node) -> void:
	if node is MeshInstance3D:
		var mi: MeshInstance3D = node
		for s in range(mi.mesh.get_surface_count()):
			var mat: Material = mi.mesh.surface_get_material(s)
			if mat is StandardMaterial3D:
				var m: StandardMaterial3D = mat
				print("surface ", s, " albedo=", m.albedo_color,
					" tex=", m.albedo_texture != null,
					" rough=", m.roughness, " metal=", m.metallic)
	for child in node.get_children():
		_collect(child)
