extends SceneTree

# Выгружает меш дерева из FBX в standalone .res, чтобы использовать его
# напрямую (без вложенных инстансов, которые теряют оверрайды материала).

func _init() -> void:
	var ps: PackedScene = load("res://Objects/Models/Environment/City_Block1/env_tree1.fbx")
	if ps == null:
		print("EXPORT_MESH FAIL: cannot load fbx")
		quit(1)
		return
	var inst := ps.instantiate()
	var mi := _find_mesh_instance(inst)
	if mi == null:
		print("EXPORT_MESH FAIL: no MeshInstance3D")
		quit(1)
		return
	var mesh: Mesh = mi.mesh
	var err := ResourceSaver.save(mesh, "res://Prefabs/Environment/env_tree1_mesh.res")
	print("EXPORT_MESH save err=", err, " surfaces=", mesh.get_surface_count(),
		" aabb=", mesh.get_aabb())
	quit(0)

func _find_mesh_instance(n: Node) -> MeshInstance3D:
	if n is MeshInstance3D:
		return n
	for c in n.get_children():
		var r := _find_mesh_instance(c)
		if r != null:
			return r
	return null
