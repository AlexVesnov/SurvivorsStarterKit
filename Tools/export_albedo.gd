# Выгружает альбедо-текстуру(и) первого материала GLB в PNG.
# Использование: Godot --headless -s Tools/export_albedo.gd -- <glb> <out_dir>

extends SceneTree

func _initialize():
	var args: Array = OS.get_cmdline_user_args()
	if args.size() < 2:
		print("usage: export_albedo.gd <glb> <out_dir>")
		quit(1)
		return
	var path: String = args[0]
	var out_dir: String = args[1]
	var packed: PackedScene = load(path)
	if packed == null:
		print("ERR load ", path)
		quit(1)
		return
	var node: Node = packed.instantiate()
	var n: int = 0
	_collect(node, out_dir, n)
	node.queue_free()
	quit(0)

func _collect(node: Node, out_dir: String, n: int) -> void:
	if node is MeshInstance3D:
		var mi: MeshInstance3D = node
		for s in range(mi.mesh.get_surface_count()):
			var mat: Material = mi.mesh.surface_get_material(s)
			if mat == null and mi.get_surface_override_material(s) != null:
				mat = mi.get_surface_override_material(s)
			if mat is StandardMaterial3D:
				var tex: Texture2D = (mat as StandardMaterial3D).albedo_texture
				if tex != null:
					var img: Image = tex.get_image()
					var out: String = "%s/albedo_%d.png" % [out_dir, n]
					img.save_png(out)
					print("saved ", out, " ", img.get_size())
					n += 1
	for child in node.get_children():
		_collect(child, out_dir, n)
