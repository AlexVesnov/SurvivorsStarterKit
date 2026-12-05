extends SceneTree
## Текущий боевой комплект игрока: Гром (правая) + Мясорубка (левая). Крупный кадр.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var player: Node = load("res://Prefabs/player.tscn").instantiate()
	player.get_node("Visual").set("AimArms", false)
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
	# правый слот: гром
	var cfg_g = load("res://Resources/Weapons/grom.tres")
	var wg = load(cfg_g.WeaponScenePath).instantiate()
	wg.Config = cfg_g
	player.add_child(wg)
	# левый слот: мясорубка
	var cfg_m = load("res://Resources/Weapons/myasorubka.tres")
	var wm = load(cfg_m.WeaponScenePath).instantiate()
	wm.Config = cfg_m
	player.add_child(wm)
	for k in 90:
		await process_frame
	var cam := Camera3D.new()
	root.add_child(cam)
	cam.position = Vector3(-1.0, 1.8, 1.9)
	cam.look_at(Vector3(0, 1.25, 0), Vector3.UP)
	cam.current = true
	for k in 8:
		await process_frame
	root.get_texture().get_image().save_png("C:/tmp/loadout/loadout_now.png")
	print("SHOT loadout_now")
	quit(0)
