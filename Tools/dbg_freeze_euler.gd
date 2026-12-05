extends SceneTree
func _initialize() -> void:
	call_deferred("_run")
func _run() -> void:
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	root.add_child(sc)
	for k in 20:
		await process_frame
	sc.set("freeze", true)
	for k in 10:
		await process_frame
	var skel: Skeleton3D = _fs(sc.get_node("Hero"))
	for bn in ["mixamorig_LeftArm", "mixamorig_RightArm"]:
		var i := skel.find_bone(bn)
		var q: Quaternion = skel.get_bone_pose(i).basis.get_rotation_quaternion()
		print(bn, " euler=", q.get_euler() * 180.0 / PI)
	quit(0)
func _fs(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _fs(c)
		if s:
			return s
	return null
