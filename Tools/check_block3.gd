extends SceneTree
# Фактические глобальные AABB объектов arena_block3.tscn -> C:/Temp/b3_check.txt
var _frames := 0
var _root: Node3D

func _initialize() -> void:
	var ps = load("res://Prefabs/Arena/arena_block3.tscn")
	_root = Node3D.new()
	get_root().add_child(_root)
	_root.add_child(ps.instantiate())

func _process(_dt: float) -> bool:
	_frames += 1
	if _frames < 3:
		return false
	var out := ""
	var env := _root.get_node("ArenaBlock3/EnvironmentBlock3")
	for w in env.get_children():
		var acc: Array[Vector3] = [Vector3(1e9, 1e9, 1e9), Vector3(-1e9, -1e9, -1e9)]
		_aabb(w, Transform3D.IDENTITY, acc)
		var mn: Vector3 = acc[0]
		var mx: Vector3 = acc[1]
		out += "%s size=(%.2f, %.2f, %.2f) @(%.1f, %.1f)\n" % [
			w.name, mx.x-mn.x, mx.y-mn.y, mx.z-mn.z,
			w.position.x, w.position.z]
	var fa := FileAccess.open("C:/Temp/b3_check.txt", FileAccess.WRITE)
	fa.store_string(out)
	fa.close()
	print(out)
	quit()
	return false

func _aabb(n: Node, parent: Transform3D, acc: Array[Vector3]) -> void:
	var gt: Transform3D = parent * (n as Node3D).transform
	if n is MeshInstance3D and n.mesh != null:
		var a: AABB = n.mesh.get_aabb()
		for cx in [a.position.x, a.position.x + a.size.x]:
			for cy in [a.position.y, a.position.y + a.size.y]:
				for cz in [a.position.z, a.position.z + a.size.z]:
					var p: Vector3 = gt * Vector3(cx, cy, cz)
					acc[0] = acc[0].min(p)
					acc[1] = acc[1].max(p)
	for c in n.get_children():
		if c is Node3D:
			_aabb(c, gt, acc)
