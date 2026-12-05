extends SceneTree
## Численная проверка: расстояние основания модели оружия до кости запястья.
## Игра (player.tscn + 2 грома) и сцена (calib_loadout.tscn, freeze) должны дать одинаковые числа.

func _initialize() -> void:
	call_deferred("_run")

func _find(n: Node, found: Dictionary) -> void:
	if n is Skeleton3D and not found.has("skel"):
		found["skel"] = n
	if n is Node3D:
		var nm: String = n.name
		if nm.begins_with("grom_") or nm.begins_with("wpn_"):
			found[nm] = n
	for c in n.get_children():
		_find(c, found)

func _distances_for(node: Node, tag: String) -> void:
	var found := {}
	_find(node, found)
	var skel: Skeleton3D = found.get("skel")
	if skel == null:
		print("NO SKEL ", tag)
		return
	var lhand := skel.find_bone("mixamorig_LeftHand")
	var rhand := skel.find_bone("mixamorig_RightHand")
	# угол разворота предплечья относительно анимационной позы (диагностика
	# накопления разводки: 28° — одно применение, ~56° — двойное)
	for arm_name in ["mixamorig_LeftArm", "mixamorig_RightArm"]:
		var ai := skel.find_bone(arm_name)
		if ai >= 0:
			var q: Quaternion = skel.get_bone_pose(ai).basis.get_rotation_quaternion()
			print("%s %s pose_euler=%s" % [tag, arm_name, q.get_euler() * 180.0 / PI])
	for id in found:
		if id == "skel":
			continue
		var m: Node3D = found[id]
		var bone := lhand if id.ends_with("L") else rhand
		var wrist: Vector3 = skel.global_transform * skel.get_bone_global_pose(bone).origin
		print("%s %s: dist=%.4f  gun=%s  wrist=%s" % [tag, id, m.global_position.distance_to(wrist), m.global_position, wrist])

func _run() -> void:
	# игра
	var player: Node = load("res://Prefabs/player.tscn").instantiate()
	player.get_node("Visual").set("AimArms", true)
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
	for i in 2:
		var w = load(cfg.WeaponScenePath).instantiate()
		w.Config = cfg
		player.add_child(w)
	for k in 90:
		await process_frame
	_distances_for(player, "GAME")
	player.queue_free()
	for k in 3:
		await process_frame

	# сцена
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	sc.set("pose_anim", "run_fwd")
	sc.set("freeze", true)
	root.add_child(sc)
	for k in 30:
		await process_frame
	_distances_for(sc, "SCENE")
	quit(0)
