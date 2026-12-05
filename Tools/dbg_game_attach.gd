extends SceneTree
## Репродьюс + диагностика: где игрок, сокеты, видимость.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var packed: PackedScene = load("res://Prefabs/player.tscn")
	var player := packed.instantiate()
	player.get_node("Visual").set("AimArms", false)
	root.add_child(player)

	var cfg = load("res://Resources/Weapons/grom.tres")
	for i in 2:
		var wscene: PackedScene = load(cfg.WeaponScenePath)
		var w = wscene.instantiate()
		w.Config = cfg
		player.add_child(w)

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -30, 0)
	sun.light_energy = 1.6
	root.add_child(sun)
	# пол, чтобы игрок не падал
	var floor_body := StaticBody3D.new()
	var floor_col := CollisionShape3D.new()
	var floor_shape := BoxShape3D.new()
	floor_shape.size = Vector3(60, 1, 60)
	floor_col.shape = floor_shape
	floor_col.position = Vector3(0, -0.5, 0)
	floor_body.add_child(floor_col)
	root.add_child(floor_body)
	var env := WorldEnvironment.new()
	var e := Environment.new()
	e.background_mode = Environment.BG_COLOR
	e.background_color = Color(0.3, 0.32, 0.35)
	e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color = Color(0.55, 0.57, 0.6)
	e.ambient_light_energy = 1.0
	env.environment = e
	root.add_child(env)

	for k in 60:
		await process_frame
	for k in 40:
		await physics_frame
	# стабилизируем: игрок на полу, без скорости, камера следом
	player.global_position = Vector3.ZERO
	if player is CharacterBody3D:
		player.velocity = Vector3.ZERO

	print("DIAG player pos=", player.global_position)
	var visual = player.get_node("Visual")
	print("DIAG visual visible=", visual.visible, " pos=", visual.global_position)
	var skel: Skeleton3D = null
	var stack: Array = [visual]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		if n is Skeleton3D:
			skel = n
			break
		for c in n.get_children():
			stack.append(c)
	print("DIAG skel=", skel != null)
	if skel:
		var i_l = skel.find_bone("mixamorig_LeftHand")
		var gp_l = skel.global_transform * skel.get_bone_global_pose(i_l)
		print("DIAG handL world=", gp_l.origin)
	for child in player.get_children():
		if child.name.begins_with("Socket_"):
			print("DIAG socket ", child.name, " pos=", child.global_position,
				" children=", child.get_child_count())
			for m in child.get_children():
				print("   model ", m.name, " pos=", m.global_position, " visible=", m.visible)

	var close := Camera3D.new()
	root.add_child(close)
	close.position = player.global_position + Vector3(0, 2.4, 3.2)
	close.look_at(player.global_position + Vector3(0, 1.3, 0), Vector3.UP)
	close.current = true
	for k in 8:
		await process_frame
	root.get_texture().get_image().save_png("C:/tmp/loadout/game_close.png")
	print("SHOT game_close")
	quit(0)
