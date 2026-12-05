# Измеряет реальные AABB-размеры пропсов в сцене окружения.
# Использование: Godot --headless -s Tools/measure_scene.gd -- <tscn> [фильтр1,фильтр2]

extends SceneTree

func _initialize():
	var args: Array = OS.get_cmdline_user_args()
	if args.is_empty():
		print("usage: measure_scene.gd <tscn> [filter]")
		quit(1)
		return
	var packed: PackedScene = load(args[0])
	if packed == null:
		print("ERR load ", args[0])
		quit(1)
		return
	var root: Node = packed.instantiate()
	var filter: Array = []
	if args.size() > 1:
		filter = args[1].split(",")
	_measure(root, Transform3D.IDENTITY, String(root.name), filter)
	root.queue_free()
	quit(0)

func _measure(node: Node, parent_xform: Transform3D, path: String, filter: Array) -> void:
	var xform: Transform3D = parent_xform
	if node is Node3D:
		xform = parent_xform * (node as Node3D).transform
	if node is VisualInstance3D:
		var vi: VisualInstance3D = node
		var ok: bool = filter.is_empty()
		for f in filter:
			if path.contains(f):
				ok = true
		if ok:
			var aabb: AABB = vi.get_aabb()
			var mn: Vector3 = xform * aabb.position
			var mx: Vector3 = mn
			for i in range(8):
				var c: Vector3 = xform * aabb.get_endpoint(i)
				mn = mn.min(c)
				mx = mx.max(c)
			var size: Vector3 = mx - mn
			print("%s: size=(%.2f, %.2f, %.2f) ymin=%.2f ymax=%.2f" % [
				path, size.x, size.y, size.z, mn.y, mx.y])
	for child in node.get_children():
		_measure(child, xform, path + "/" + String(child.name), filter)
