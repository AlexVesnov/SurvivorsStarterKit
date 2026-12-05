extends SceneTree
## Эмуляция НОВОГО пути крепления (BoneAttachment3D) на чистом GDScript:
## крепление на LeftHand + модель grom с калибровкой из сцены. Крупный кадр
## кулака — проверяем позицию, поворот и МАСШТАБ (кость несёт scale Mixamo).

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
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -30, 0)
	root.add_child(sun)
	for k in 90:
		await process_frame
	var skel: Skeleton3D = _find_skel(player.get_node("Visual"))
	# крепление как в новом коде
	var att := BoneAttachment3D.new()
	att.bone_name = "mixamorig_LeftHand"
	att.override_pose = false
	skel.add_child(att)
	print("attach global basis scale: ", att.global_transform.basis.get_scale())
	# компенсатор масштаба кости (как в новом коде WeaponVisuals)
	var comp := Node3D.new()
	att.add_child(comp)
	var bs: Vector3 = att.global_transform.basis.get_scale()
	comp.scale = Vector3(1.0 / bs.x, 1.0 / bs.y, 1.0 / bs.z)
	# модель с калибровкой grom:L из WeaponVisuals.cs
	var model: Node3D = load("res://Objects/Models/Heroes/OneManArmy/weapon/wpn_grom.glb").instantiate()
	comp.add_child(model)
	model.position = Vector3(-0.17780185, -0.09974122, -0.1180011)
	model.rotation_degrees = Vector3(87.218, 37.519, 52.894)
	model.scale = Vector3(0.25, 0.25, 0.25)
	for k in 5:
		await process_frame
	print("attach pos ", att.global_position)
	# кадр крупно на левый кулак
	var fist: Vector3 = att.global_position
	var cam := Camera3D.new()
	root.add_child(cam)
	cam.position = fist + Vector3(-0.7, 0.25, 0.9)
	cam.look_at(fist, Vector3.UP)
	cam.current = true
	for k in 5:
		await process_frame
	root.get_texture().get_image().save_png("C:/tmp/loadout/newpath_fist.png")
	print("SHOT newpath_fist")
	quit(0)

func _find_skel(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skel(c)
		if s:
			return s
	return null
