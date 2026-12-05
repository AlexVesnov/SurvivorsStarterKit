extends SceneTree
var _f: FileAccess

func _initialize() -> void:
	_f = FileAccess.open("C:/Temp/meshes.txt", FileAccess.WRITE)
	var ps = load("res://Prefabs/Arena/arena_block1.tscn")
	var root = ps.instantiate()
	get_root().add_child(root)
	await process_frame
	_walk(root)
	_f.close()
	quit()

func _walk(n: Node) -> void:
	if n is MeshInstance3D and n.mesh:
		var mi := n as MeshInstance3D
		var gt := mi.global_transform
		var aabb: AABB = mi.get_aabb()
		var corners := [
			aabb.position, aabb.position + Vector3(aabb.size.x, 0, 0),
			aabb.position + Vector3(0, 0, aabb.size.z), aabb.position + aabb.size]
		var mn := Vector3(1e9, 1e9, 1e9)
		var mx := Vector3(-1e9, -1e9, -1e9)
		for c in corners:
			var w: Vector3 = gt * c
			mn.x = min(mn.x, w.x); mn.z = min(mn.z, w.z)
			mx.x = max(mx.x, w.x); mx.z = max(mx.z, w.z)
			mn.y = min(mn.y, w.y); mx.y = max(mx.y, w.y)
		if mx.x > -15.0 and mn.x < 25.0 and mx.z > 10.0 and mn.z < 40.0 and mn.y < 2.0:
			_f.store_string("MESH %s xz=[%.1f,%.1f .. %.1f,%.1f] y=[%.2f..%.2f]\n" % [
				str(n.get_path()).trim_prefix("/root/@Node@2/"),
				mn.x, mn.z, mx.x, mx.z, mn.y, mx.y])
	for c in n.get_children():
		_walk(c)
