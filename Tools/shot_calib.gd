extends SceneTree
## Проверка новой calib_loadout.tscn: рендер с включёнными моделями.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var packed: PackedScene = load("res://Tools/calib_loadout.tscn")
	var sc := packed.instantiate()
	root.add_child(sc)

	# покажем по одной модели на разных сторонах
	for path in ["Sockets/HandL/grom_L", "Sockets/HandR/myasorubka_R"]:
		var n: Node3D = sc.get_node_or_null(path)
		if n:
			n.visible = true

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

	for k in 20:
		await process_frame

	for shot in [["front", Vector3(0, 0.35, 1).normalized(), 4.2],
			["side", Vector3(1, 0.25, 0.15).normalized(), 4.2]]:
		var cam := Camera3D.new()
		sc.add_child(cam)
		cam.position = Vector3(0, 2.5, 0) + shot[1] * shot[2]
		cam.look_at(Vector3(0, 2.5, 0), Vector3.UP)
		cam.fov = 50.0
		cam.current = true
		for k in 8:
			await process_frame
		var err := root.get_texture().get_image().save_png("C:/tmp/loadout/calib2_%s.png" % shot[0])
		print("SHOT ", shot[0], " err=", err)
		cam.queue_free()
	quit(0)
