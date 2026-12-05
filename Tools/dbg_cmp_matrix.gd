extends SceneTree
## Сравнение socket basis: игра (pistol_idle) против сцены (pistol_idle).
func _initialize() -> void:
	call_deferred("_run")

func _game() -> void:
	var packed: PackedScene = load("res://Prefabs/player.tscn")
	var player := packed.instantiate()
	player.get_node("Visual").set("AimArms", false)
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
	for i in 2:
		var w = load(cfg.WeaponScenePath).instantiate()
		w.Config = cfg
		player.add_child(w)
	for k in 80:
		await process_frame
	for k in 30:
		await physics_frame
	print("=== GAME (pistol_idle) ===")
	_dump(player)
	player.queue_free()
	await process_frame

func _scene() -> void:
	var packed: PackedScene = load("res://Tools/calib_loadout.tscn")
	var sc := packed.instantiate()
	sc.set("pose_anim", "pistol_idle")
	sc.set("freeze", true)
	root.add_child(sc)
	for k in 80:
		await process_frame
	print("=== SCENE (pistol_idle, freeze) ===")
	_dump(sc)

func _dump(rootn: Node) -> void:
	var skel: Skeleton3D = null
	var stack: Array = [rootn]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		if n is Skeleton3D and skel == null:
			skel = n
		for c in n.get_children():
			stack.append(c)
	if skel == null:
		print("no skel")
		return
	var i_l = skel.find_bone("mixamorig_LeftHand")
	var gp = skel.global_transform * skel.get_bone_global_pose(i_l)
	print("bone basis x=", gp.basis.x.round(), " y=", gp.basis.y.round(), " z=", gp.basis.z.round())
	# сокеты/модели
	for node in rootn.find_children("*", "Node3D", true, false):
		var nm: String = node.name
		if nm.begins_with("Socket_mixamorig_LeftHand") or nm == "HandL":
			print("socket ", nm, " x=", node.global_transform.basis.x.round(),
				" y=", node.global_transform.basis.y.round(), " z=", node.global_transform.basis.z.round(),
				" pos=", node.global_position.round())
			for m in node.get_children():
				print("  model ", m.name, " gt pos=", m.global_position.round())

func _run() -> void:
	await _game()
	await _scene()
	quit(0)
