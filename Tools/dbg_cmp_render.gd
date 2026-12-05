extends SceneTree
## Визуальное сравнение: игра (принудительный run_fwd) vs сцена (run_fwd, freeze).
func _initialize() -> void:
	call_deferred("_run")

func _shot(tag: String) -> void:
	var cam := Camera3D.new()
	root.add_child(cam)
	cam.position = Vector3(-1.0, 1.8, 1.9)
	cam.look_at(Vector3(0, 1.25, 0), Vector3.UP)
	cam.current = true
	for k in 8:
		await process_frame
	root.get_texture().get_image().save_png("C:/tmp/loadout/cmp_%s.png" % tag)
	print("SHOT ", tag)
	cam.queue_free()

func _run() -> void:
	# --- игра ---
	var packed: PackedScene = load("res://Prefabs/player.tscn")
	var player := packed.instantiate()
	player.get_node("Visual").set("AimArms", true)
	player.get_node("Visual").set("MoveThresholdMps", -1.0)  # всегда run_fwd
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
	var cfg = load("res://Resources/Weapons/grom.tres")
	for i in 2:
		var w = load(cfg.WeaponScenePath).instantiate()
		w.Config = cfg
		player.add_child(w)
	for k in 90:
		await process_frame
	await _shot("game_run")
	player.queue_free()
	await process_frame
	for k in 3:
		await process_frame

	# --- сцена ---
	var sp: PackedScene = load("res://Tools/calib_loadout.tscn")
	var sc := sp.instantiate()
	sc.set("pose_anim", "run_fwd")
	sc.set("freeze", true)
	root.add_child(sc)
	for k in 30:
		await process_frame
	await _shot("scene_run")
	quit(0)
