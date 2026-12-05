extends SceneTree
## Проверка починки: сокет оружия (BoneAttachment3D от WeaponVisuals) должен
## совпадать с эталонным BoneAttachment3D на той же кости (оба — после модификатора).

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
	var cfg = load("res://Resources/Weapons/grom.tres")
	var w = load(cfg.WeaponScenePath).instantiate()
	w.Config = cfg
	player.add_child(w)
	for k in 90:
		await process_frame
	var skel: Skeleton3D = _find_skel(player.get_node("Visual"))
	var ref := BoneAttachment3D.new()
	ref.bone_name = "mixamorig_LeftHand"
	ref.override_pose = false
	skel.add_child(ref)
	for k in 5:
		await process_frame
	# сокет оружия — родитель модели wpn_grom_L
	var model := _find_model(player, "wpn_grom_L")
	if model == null:
		print("NO MODEL")
		quit(1)
		return
	var sock: Node3D = model.get_parent()
	print("socket ", sock.name, " ", sock.global_position)
	print("ref    ", ref.global_position)
	print("DIST ", sock.global_position.distance_to(ref.global_position))
	quit(0)

func _find_skel(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skel(c)
		if s:
			return s
	return null

func _find_model(n: Node, nm: String) -> Node3D:
	if n is Node3D and n.name == nm:
		return n
	for c in n.get_children():
		var r := _find_model(c, nm)
		if r:
			return r
	return null
