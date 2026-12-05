extends SceneTree
## Насколько ориентация запястья отличается между pistol_idle и run_fwd
## (обе с разводкой 28° и pitch -30, как в игре). Оружие жёстко сидит
## на запястье, поэтому это и есть «съезд» модуля при смене позы.

func _initialize() -> void:
	call_deferred("_run")

func _find_skel(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skel(c)
		if s:
			return s
	return null

func _find_anim(n: Node) -> AnimationPlayer:
	if n is AnimationPlayer:
		return n
	for c in n.get_children():
		var s := _find_anim(c)
		if s:
			return s
	return null

func _wrist_basis(sc: Node, clip: String, phase: float) -> Basis:
	var skel := _find_skel(sc.get_node("Hero"))
	var anim := _find_anim(sc.get_node("Hero"))
	# сброс позы, чистый кадр анимации
	skel.clear_bones_global_pose_override()
	anim.play(clip)
	anim.seek(phase, true)
	await process_frame
	var idx := skel.find_bone("mixamorig_RightHand")
	var gp: Transform3D = skel.global_transform * skel.get_bone_global_pose(idx)
	return gp.basis.orthonormalized()

func _run() -> void:
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	root.add_child(sc)
	await process_frame
	await process_frame
	# разводка крутит LeftArm/RightArm (предплечья), а не кисти —
	# кисть получает её через иерархию. Сравниваем как есть: сцена
	# в обоих прогонах применит свою _process-разводку одинаково.
	var b_run := await _wrist_basis(sc, "run_fwd", 0.4)
	var b_idle := await _wrist_basis(sc, "pistol_idle", 0.4)
	var q_run: Quaternion = b_run.get_rotation_quaternion()
	var q_idle: Quaternion = b_idle.get_rotation_quaternion()
	var d := q_run.angle_to(q_idle) * 180.0 / PI
	print("wrist rot diff run_fwd vs pistol_idle (deg): ", d)
	# то же для левой кисти
	var skel := _find_skel(sc.get_node("Hero"))
	var anim := _find_anim(sc.get_node("Hero"))
	anim.play("run_fwd"); anim.seek(0.4, true); await process_frame
	var bl_run: Basis = (skel.global_transform * skel.get_bone_global_pose(skel.find_bone("mixamorig_LeftHand"))).basis.orthonormalized()
	anim.play("pistol_idle"); anim.seek(0.4, true); await process_frame
	var bl_idle: Basis = (skel.global_transform * skel.get_bone_global_pose(skel.find_bone("mixamorig_LeftHand"))).basis.orthonormalized()
	print("LEFT wrist rot diff (deg): ", bl_run.get_rotation_quaternion().angle_to(bl_idle.get_rotation_quaternion()) * 180.0 / PI)
	quit(0)
