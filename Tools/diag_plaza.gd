extends SceneTree
# Диагностика: какие меши пересекают район плазы парка (мир ~(10, 0, 18)).
func _initialize():
	var ps = load("res://Prefabs/Arena/arena_block1.tscn")
	var root = ps.instantiate()
	get_root().add_child(root)
	var probe := Vector3(10.0, 0.5, 18.0)
	_scan(root, probe, root.transform)

func _scan(n: Node, probe: Vector3, base: Transform3D) -> void:
	if n is Node3D:
		base = base * n.transform
	if n is MeshInstance3D and n.mesh:
		var gt := base
		var aabb: AABB = n.mesh.get_aabb()
		# растим AABB на случай больших плоскостей
		var p := gt.affine_inverse() * probe
		if aabb.grow(0.05).has_point(p):
			var size := aabb.size
			print("HIT ", n.get_path(), " mesh_size=", size, " node_world=", gt.origin)
	for c in n.get_children():
		_scan(c, probe, base)
	if n.get_child_count() == 0:
		return

func _process(_dt: float) -> bool:
	quit()
	return false
