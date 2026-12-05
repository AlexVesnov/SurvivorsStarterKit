extends SceneTree
## Верификация: эйлеры, вшитые в код, должны давать 0.0° против сцены.

func _check(sc: Node, path: String, e_deg: Vector3) -> void:
	var m: Node3D = sc.get_node(path)
	var sb: Basis = m.transform.basis
	var q_scene: Quaternion = sb.orthonormalized().get_rotation_quaternion()
	var b: Basis = Basis.from_euler(e_deg * PI / 180.0)
	var q_new: Quaternion = b.get_rotation_quaternion()
	print(path, " rot diff (deg): ", q_scene.angle_to(q_new) * 180.0 / PI)

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	root.add_child(sc)
	await process_frame
	await process_frame
	_check(sc, "Sockets/HandL/grom_L", Vector3(-32.04861, -95.80743, 48.54356))
	_check(sc, "Sockets/HandR/grom_R", Vector3(-34.22388, -37.83885, 47.16749))
	_check(sc, "Sockets/HandL/myasorubka_L", Vector3(-41.54691, -33.35072, 107.9206))
	_check(sc, "Sockets/HandR/myasorubka_R", Vector3(-49.98189, 24.59652, -87.65407))
	_check(sc, "Sockets/HandL/titan_blades_L", Vector3(-50.93253, -42.35896, -76.42249))
	_check(sc, "Sockets/HandR/titan_blades_R", Vector3(-51.85723, 14.87723, -74.15683))
	quit(0)
