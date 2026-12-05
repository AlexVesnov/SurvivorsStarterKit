extends SceneTree
## Предпросмотр игровой экипировки из calib_loadout.tscn:
## grom через preview_right (правое зеркало), myasorubka — левая.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var packed: PackedScene = load("res://Tools/calib_loadout.tscn")
	var sc := packed.instantiate()
	root.add_child(sc)

	sc.set("preview_right", true)
	var hand_l: Node3D = sc.get_node("Sockets/HandL")
	hand_l.get_node("grom").visible = true
	hand_l.get_node("myasorubka").visible = true
	# остальные скрыть не нужно — все кроме myasorubka и так hidden

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -30, 0)
	sun.light_energy = 1.6
	sc.add_child(sun)
	var fill := DirectionalLight3D.new()
	fill.rotation_degrees = Vector3(-20, 140, 0)
	fill.light_energy = 0.7
	sc.add_child(fill)
	var env := WorldEnvironment.new()
	var e := Environment.new()
	e.background_mode = Environment.BG_COLOR
	e.background_color = Color(0.35, 0.37, 0.4)
	e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color = Color(0.55, 0.57, 0.6)
	e.ambient_light_energy = 1.0
	env.environment = e
	sc.add_child(env)

	for k in 15:
		await process_frame

	for shot in [["front", Vector3(0, 0.35, 1).normalized(), 4.2],
			["side", Vector3(1, 0.25, 0).normalized(), 4.2],
			["back", Vector3(0, 0.35, -1).normalized(), 4.2]]:
		var cam := Camera3D.new()
		sc.add_child(cam)
		var target := Vector3(0, 2.5, 0)
		cam.position = target + shot[1] * shot[2]
		cam.look_at(target, Vector3.UP)
		cam.fov = 50.0
		cam.current = true
		for k in 8:
			await process_frame
		var img := root.get_texture().get_image()
		var err := img.save_png("C:/tmp/loadout/game_preview_%s.png" % shot[0])
		print("SHOT ", shot[0], " err=", err)
		cam.queue_free()
	quit(0)
