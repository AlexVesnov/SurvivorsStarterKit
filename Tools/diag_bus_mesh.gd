extends SceneTree
func _initialize() -> void:
	call_deferred("_run")
func _run() -> void:
	var packed: PackedScene = load("res://Prefabs/Arena/environment_block1.tscn")
	var n := packed.instantiate()
	root.add_child(n)
	await process_frame
	var bus := n.find_child("env_bus_1", true, false)
	if bus == null:
		print("bus not found"); quit(1); return
	var model := bus.find_child("Model", true, false)
	var mn := Vector3(1e9, 1e9, 1e9); var mx := Vector3(-1e9, -1e9, -1e9)
	var stack: Array = [model]
	while stack.size():
		var node: Node = stack.pop_back()
		for c in node.get_children(): stack.append(c)
		if node is MeshInstance3D:
			var mi := node as MeshInstance3D
			var aabb: AABB = mi.get_aabb()
			for cx in [aabb.position.x, aabb.position.x + aabb.size.x]:
				for cy in [aabb.position.y, aabb.position.y + aabb.size.y]:
					for cz in [aabb.position.z, aabb.position.z + aabb.size.z]:
						var w: Vector3 = mi.global_transform * Vector3(cx, cy, cz)
						mn = Vector3(min(mn.x, w.x), min(mn.y, w.y), min(mn.z, w.z))
						mx = Vector3(max(mx.x, w.x), max(mx.y, w.y), max(mx.z, w.z))
	var s := mx - mn
	print("BUS MESH world size = (%.2f, %.2f, %.2f)" % [s.x, s.y, s.z])
	print("BUS MESH min=(%.2f,%.2f,%.2f) max=(%.2f,%.2f,%.2f)" % [mn.x,mn.y,mn.z,mx.x,mx.y,mx.z])
	print("BUS model scale=", model.scale, " rot=", model.rotation)
	quit(0)
