extends SceneTree
## AABB предметов окружения С УЧЁТОМ трансформов нод GLB:
##   godot --headless -s Tools/diag_prop_orient.gd

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var names := ["env_streetlamp.glb", "env_bench.glb", "env_hydrant.glb",
		"env_fence.glb", "env_bus_stop.glb", "env_kiosk.glb", "env_fountain.glb",
		"env_statue.glb", "env_tree1.fbx", "env_barrier.glb"]
	for n in names:
		var packed: PackedScene = load("res://Objects/Models/Environment/City_Block1/" + n)
		if packed == null:
			print(n, ": НЕ ЗАГРУЖЕН")
			continue
		var node := packed.instantiate()
		var t := Transform3D.IDENTITY
		var aabb := _scan(node, t)
		if aabb.size == Vector3.ZERO:
			print(n, ": нет меша")
		else:
			print("%s: size=(%.2f, %.2f, %.2f) min=(%.2f, %.2f, %.2f)" %
				[n, aabb.size.x, aabb.size.y, aabb.size.z, aabb.position.x, aabb.position.y, aabb.position.z])
		node.free()
	quit(0)

func _scan(n: Node, parent: Transform3D) -> AABB:
	var t: Transform3D = parent * n.transform
	var result := AABB()
	var has := false
	if n is MeshInstance3D:
		var local: AABB = n.mesh.get_aabb()
		var corners := _corners(local)
		var world := AABB()
		for c in corners:
			var p: Vector3 = t * c
			if has:
				world = world.expand(p)
			else:
				world = AABB(p, Vector3.ZERO)
				has = true
		result = world
	for c in n.get_children():
		var sub := _scan(c, t)
		if sub.size != Vector3.ZERO or sub.position != Vector3.ZERO:
			if has:
				result = result.merge(sub)
			else:
				result = sub
				has = true
	return result

func _corners(a: AABB) -> Array:
	var out := []
	for i in 8:
		out.append(a.position + Vector3(
			a.size.x if i & 1 else 0.0,
			a.size.y if i & 2 else 0.0,
			a.size.z if i & 4 else 0.0))
	return out
