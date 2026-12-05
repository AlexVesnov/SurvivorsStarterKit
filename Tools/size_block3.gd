extends SceneTree
# Замер AABB всех GLB блока 3 -> C:/Temp/b3_sizes.txt

func _initialize() -> void:
	var dir := DirAccess.open("res://Objects/Models/Environment/Villain_Base_Block3")
	var out := ""
	for f in dir.get_files():
		if not f.ends_with(".glb"):
			continue
		var ps = load("res://Objects/Models/Environment/Villain_Base_Block3/" + f)
		if ps == null:
			out += f + " LOAD_FAIL\n"
			continue
		var inst = ps.instantiate()
		var wrapper := Node3D.new()
		get_root().add_child(wrapper)
		wrapper.add_child(inst)
		inst.owner = wrapper
		var aabb := _calc_aabb(inst)
		out += "%s size=(%.2f, %.2f, %.2f) min=(%.2f, %.2f, %.2f)\n" % [
			f, aabb.size.x, aabb.size.y, aabb.size.z,
			aabb.position.x, aabb.position.y, aabb.position.z]
		wrapper.queue_free()
	var fa := FileAccess.open("C:/Temp/b3_sizes.txt", FileAccess.WRITE)
	fa.store_string(out)
	fa.close()
	print(out)
	quit()

func _calc_aabb(n: Node) -> AABB:
	var result := AABB()
	var first := true
	for mi in _find_meshes(n):
		var mesh: Mesh = mi.mesh
		if mesh == null:
			continue
		for i in mesh.get_surface_count():
			var a := mesh.get_aabb()
			var corners: Array[Vector3] = []
			for x in [a.position.x, a.position.x + a.size.x]:
				for y in [a.position.y, a.position.y + a.size.y]:
					for z in [a.position.z, a.position.z + a.size.z]:
						corners.append(mi.global_transform * Vector3(x, y, z))
			for c in corners:
				if first:
					result = AABB(c, Vector3.ZERO)
					first = false
				else:
					result = result.expand(c)
	return result

func _find_meshes(n: Node) -> Array[MeshInstance3D]:
	var out: Array[MeshInstance3D] = []
	if n is MeshInstance3D:
		out.append(n)
	for c in n.get_children():
		out.append_array(_find_meshes(c))
	return out
