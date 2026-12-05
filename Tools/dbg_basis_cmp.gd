extends SceneTree
## Базис BoneAttachment3D vs ручная формула сцены (skel.global × bone_global_pose)
## на одном кадре, одна кость. Если кватернионы совпадают — ориентация идентична.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var player: Node = load("res://Prefabs/player.tscn").instantiate()
	player.get_node("Visual").set("MoveThresholdMps", -1.0)
	root.add_child(player)
	var floor_body := StaticBody3D.new()
	var floor_col := CollisionShape3D.new()
	var floor_shape := BoxShape3D.new()
	floor_shape.size = Vector3(60, 1, 60)
	floor_col.shape = floor_shape
	floor_col.position = Vector3(0, -0.5, 0)
	floor_body.add_child(floor_col)
	root.add_child(floor_body)
	for k in 90:
		await process_frame
	var skel: Skeleton3D = _find_skel(player.get_node("Visual"))
	var att := BoneAttachment3D.new()
	att.bone_name = "mixamorig_LeftHand"
	att.override_pose = false
	skel.add_child(att)
	for k in 3:
		await process_frame
	await process_frame
	var wl := skel.find_bone("mixamorig_LeftHand")
	var manual: Transform3D = skel.global_transform * skel.get_bone_global_pose(wl)
	var q_att: Quaternion = att.global_transform.basis.get_rotation_quaternion()
	var q_man: Quaternion = manual.basis.get_rotation_quaternion()
	print("att pos ", att.global_position, " manual pos ", manual.origin)
	print("q_att ", q_att)
	print("q_man ", q_man)
	print("angle_diff_deg ", q_att.angle_to(q_man) * 180.0 / PI)
	quit(0)

func _find_skel(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skel(c)
		if s:
			return s
	return null
