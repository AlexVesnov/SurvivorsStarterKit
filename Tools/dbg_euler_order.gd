extends SceneTree
## Кто врёт: C# RotationDegrees (YXZ?) или моя декомпозиция матрицы сцены?
## Печатаем локальные базисы модели оружия в игре и в сцене + обе попытки
## собрать калибровочный эйлер (20.363, -65.71, 19.82) разными порядками.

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

func _run() -> void:
	# --- сцена: локальный базис модели ---
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	root.add_child(sc)
	var s_model: Node3D = sc.get_node("Sockets/HandR/myasorubka_R")
	var sb: Basis = s_model.transform.basis
	var qs: Quaternion = sb.orthonormalized().get_rotation_quaternion()
	print("SCENE local basis rows:")
	print(sb.x, " | ", sb.y, " | ", sb.z)
	# --- игра: локальный базис модели (правая рука, два экземпляра) ---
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
	var cfg = load("res://Resources/Weapons/myasorubka.tres")
	var w1: Node = load(cfg.WeaponScenePath).instantiate()
	w1.Config = cfg
	player.add_child(w1)
	var w: Node = load(cfg.WeaponScenePath).instantiate()
	w.Config = cfg
	player.add_child(w)
	for k in 150:
		await process_frame
	var g_model: Node3D = player.get_node("Visual/Armature/Skeleton3D/Socket_mixamorig_RightHand/ScaleComp/wpn_myasorubka_R")
	var gb: Basis = g_model.transform.basis
	var qg: Quaternion = gb.orthonormalized().get_rotation_quaternion()
	print("GAME local basis rows:")
	print(gb.x, " | ", gb.y, " | ", gb.z)
	print("local rot diff game-vs-scene (deg): ", qg.angle_to(qs) * 180.0 / PI)
	# --- эйлер из кода: какой порядок даёт базис сцены? ---
	var e: Vector3 = Vector3(20.363, -65.71, 19.82)
	var n_yxz := Node3D.new()
	root.add_child(n_yxz)
	n_yxz.RotationDegrees = e
	print("RotationDegrees basis rows:")
	print(n_yxz.transform.basis.x, " | ", n_yxz.transform.basis.y, " | ", n_yxz.transform.basis.z)
	print("YXZ match scene? rot diff (deg): ",
		n_yxz.transform.basis.orthonormalized().get_rotation_quaternion().angle_to(qs) * 180.0 / PI)
	print("YXZ match game?  rot diff (deg): ",
		n_yxz.transform.basis.orthonormalized().get_rotation_quaternion().angle_to(qg) * 180.0 / PI)
	quit(0)
