extends SceneTree
## Сравниваем трансформ оружия ОТНОСИТЕЛЬНО запястья: игра vs сцена.
## Если относительные трансформы совпадают — крепление жёсткое и ротация в игре
## обязана повторять сцену; тогда «неверная ротация» = боевой pitch (ожидаемо).
## Если НЕ совпадают — есть системный баг в цепочке крепления.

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

func _find_by_name(n: Node, frag: String) -> Node:
	if frag.to_lower() in n.name.to_lower():
		return n
	for c in n.get_children():
		var f := _find_by_name(c, frag)
		if f:
			return f
	return null

func _run() -> void:
	# --- игра ---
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
	# SlotInstance считается по порядку среди соседей одного слота:
	# первый = 1 (левая), второй = 2 (правая). Добавляем два — правый нам нужен.
	var w1: Node = load(cfg.WeaponScenePath).instantiate()
	w1.Config = cfg
	player.add_child(w1)
	var w: Node = load(cfg.WeaponScenePath).instantiate()
	w.Config = cfg
	player.add_child(w)
	var gskel := _find_skel(player.get_node("Visual"))
	var gatt := BoneAttachment3D.new()
	gatt.bone_name = "mixamorig_RightHand"
	gatt.override_pose = false
	gskel.add_child(gatt)
	# --- сцена ---
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	root.add_child(sc)
	var sskel := _find_skel(sc.get_node("Hero"))
	var satt := BoneAttachment3D.new()
	satt.bone_name = "mixamorig_RightHand"
	satt.override_pose = false
	sskel.add_child(satt)
	var s_model := sc.get_node("Sockets/HandR/myasorubka_R")
	for k in 150:
		await process_frame
	# ищем модель оружия в игре: узел, у которого в родителях BoneAttachment3D
	var g_model: Node3D = null
	var stack: Array = [player]
	while stack.size() > 0:
		var n: Node = stack.pop_back()
		if n is BoneAttachment3D and n.name == "Socket_mixamorig_RightHand":
			var sc2 := n.get_node_or_null("ScaleComp")
			if sc2:
				for c in sc2.get_children():
					if c is Node3D:
						g_model = c
			break
		for c in n.get_children():
			stack.append(c)
	if g_model == null:
		print("FATAL: модель оружия не найдена под BoneAttachment3D в игре")
		quit(1)
	print("game weapon node: ", g_model.get_path())
	# относительные трансформы
	var g_rel: Transform3D = gatt.global_transform.affine_inverse() * g_model.global_transform
	var s_rel: Transform3D = satt.global_transform.affine_inverse() * s_model.global_transform
	var qg: Quaternion = g_rel.basis.orthonormalized().get_rotation_quaternion()
	var qs: Quaternion = s_rel.basis.orthonormalized().get_rotation_quaternion()
	print("REL rot diff (deg): ", qg.angle_to(qs) * 180.0 / PI)
	print("REL pos diff (m): ", (g_rel.origin - s_rel.origin).length())
	print("REL pos game: ", g_rel.origin, " scene: ", s_rel.origin)
	print("REL scale game: ", g_rel.basis.get_scale(), " scene: ", s_rel.basis.get_scale())
	print("game weapon global scale: ", g_model.global_transform.basis.get_scale())
	quit(0)
