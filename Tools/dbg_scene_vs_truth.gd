extends SceneTree
## Прямой тест В СЦЕНЕ: сокет Sockets/HandL (формула сцены) против
## BoneAttachment3D на той же кости (истина рендера). Если расходятся —
## калибровка в сцене сделана против неверной позы и в игре не срабатывает.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	root.add_child(sc)
	# живой режим (без freeze): анимация крутится, скрипт сцены разводит руки
	for k in 40:
		await process_frame
	var skel: Skeleton3D = _find_skel(sc.get_node("Hero"))
	var sock: Node3D = sc.get_node("Sockets/HandL")
	var att := BoneAttachment3D.new()
	att.bone_name = "mixamorig_LeftHand"
	att.override_pose = false
	skel.add_child(att)
	for k in 6:
		await process_frame
		var qs: Quaternion = sock.global_transform.basis.get_rotation_quaternion()
		var qa: Quaternion = att.global_transform.basis.get_rotation_quaternion()
		print("f", k,
			" pos_diff ", sock.global_position.distance_to(att.global_position),
			" rot_diff_deg ", qs.angle_to(qa) * 180.0 / PI,
			" sock_scale ", sock.global_transform.basis.get_scale(),
			" att_scale ", att.global_transform.basis.get_scale())
	quit(0)

func _find_skel(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skel(c)
		if s:
			return s
	return null
