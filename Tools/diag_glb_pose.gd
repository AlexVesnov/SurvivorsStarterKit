extends SceneTree
## Диагностика позы импортированного GLB в Godot:
##   godot --headless -s Tools/diag_glb_pose.gd -- <res://path.glb>

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var args: Array = OS.get_cmdline_user_args()
	var path: String = "res://Objects/Models/Heroes/OneManArmy/oma_hero.glb"
	if args.size() > 0:
		path = args[0]
	var packed: PackedScene = load(path)
	if packed == null:
		print("ERROR: не загрузился ", path)
		quit(1)
		return
	var n: Node3D = packed.instantiate() as Node3D
	root.add_child(n)
	await process_frame
	_walk(n)
	quit(0)

func _walk(node: Node3D) -> void:
	var nm: String = String(node.name)
	var gt: Transform3D = node.global_transform
	if nm.contains("Armature") or nm.contains("tripo") or nm.contains("AuxScene"):
		var e: Vector3 = gt.basis.get_euler()
		var line: String = "%s pos=(%.2f, %.2f, %.2f) euler=(%.0f, %.0f, %.0f)" % [
			nm, gt.origin.x, gt.origin.y, gt.origin.z,
			rad_to_deg(e.x), rad_to_deg(e.y), rad_to_deg(e.z)]
		print(line)
	if node is Skeleton3D:
		var sk: Skeleton3D = node as Skeleton3D
		var nb: int = sk.get_bone_count()
		var first: String = ""
		if nb > 0:
			first = sk.get_bone_name(0)
		print("  Skeleton3D bones: ", nb, " first: ", first)
		var hips: int = sk.find_bone("mixamorig:Hips")
		if hips < 0:
			hips = sk.find_bone("mixamorig_Hips")
		if hips < 0:
			hips = sk.find_bone("Hips")
		if hips >= 0:
			var gp: Vector3 = sk.global_transform * sk.get_bone_global_pose(hips).origin
			print("  Hips global pos: (%.3f, %.3f, %.3f)" % [gp.x, gp.y, gp.z])
		var head: int = sk.find_bone("mixamorig:Head")
		if head >= 0:
			var gph: Vector3 = sk.global_transform * sk.get_bone_global_pose(head).origin
			print("  Head global pos: (%.3f, %.3f, %.3f)" % [gph.x, gph.y, gph.z])
	for c in node.get_children():
		if c is Node3D:
			_walk(c as Node3D)
