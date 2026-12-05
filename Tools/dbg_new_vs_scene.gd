extends SceneTree
## Игра (новая сборка C#) vs сцена, ОДНА фаза клипа (freeze 0.4 с обеих сторон
## недоступна для игры — поэтому сравниваем живой бег, усреднённо по кадрам):
## базис крепления оружия в игре vs сокет сцены. Если ротации совпадают,
## проблема ротации — в pitch (враги), а размер — перспектива камеры.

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
	# игра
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
	var w = load(cfg.WeaponScenePath).instantiate()
	w.Config = cfg
	player.add_child(w)
	var gskel := _find_skel(player.get_node("Visual"))
	var gatt := BoneAttachment3D.new()
	gatt.bone_name = "mixamorig_RightHand"
	gatt.override_pose = false
	gskel.add_child(gatt)
	# сцена
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	root.add_child(sc)
	var sskel := _find_skel(sc.get_node("Hero"))
	var satt := BoneAttachment3D.new()
	satt.bone_name = "mixamorig_RightHand"
	satt.override_pose = false
	sskel.add_child(satt)
	for k in 120:
		await process_frame
	# серия замеров: синхронизируемся по фазе через время
	var max_rot := 0.0
	var max_pos := 0.0
	for k in 30:
		await process_frame
		var qg: Quaternion = gatt.global_transform.basis.get_rotation_quaternion()
		var qs: Quaternion = satt.global_transform.basis.get_rotation_quaternion()
		# локальные позы: у обоих скелетов в origin — разворачиваем относительно корня
		max_rot = max(max_rot, qg.angle_to(qs) * 180.0 / PI)
		max_pos = max(max_pos, (gatt.global_position - satt.global_position).length())
	print("GAME  wrist ", gatt.global_position)
	print("SCENE wrist ", satt.global_position)
	print("max rot diff over 30 frames (deg): ", max_rot)
	print("max pos diff over 30 frames (m): ", max_pos)
	quit(0)
