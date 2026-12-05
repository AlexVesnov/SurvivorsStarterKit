extends SceneTree
## Диагностика: что даёт клип, а что — разводка.
## Колонки: spread=0 (чистый клип) | spread=28 | spread=28+pitch=25

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var packed: PackedScene = load("res://Tools/calib_loadout.tscn")
	var sc := packed.instantiate()
	root.add_child(sc)

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -30, 0)
	sun.light_energy = 1.6
	sc.add_child(sun)
	var env := WorldEnvironment.new()
	var e := Environment.new()
	e.background_mode = Environment.BG_COLOR
	e.background_color = Color(0.35, 0.37, 0.4)
	e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color = Color(0.55, 0.57, 0.6)
	e.ambient_light_energy = 1.0
	env.environment = e
	sc.add_child(env)

	for k in 10:
		await process_frame

	var combos := [
		["run_fwd", 0.0, 0.0, "run_fwd spread0"],
		["run_fwd", 28.0, 0.0, "run_fwd spread28"],
		["run_fwd", 28.0, 25.0, "run_fwd spread28 pitch25"],
		["pistol_idle", 0.0, 0.0, "idle spread0"],
		["pistol_idle", 28.0, 0.0, "idle spread28"],
		["pistol_idle", 28.0, 25.0, "idle spread28 pitch25"],
	]

	var cam := Camera3D.new()
	sc.add_child(cam)
	cam.position = Vector3(0, 1.8, 3.4)
	cam.look_at(Vector3(0, 1.4, 0), Vector3.UP)
	cam.fov = 45.0
	cam.current = true

	var i := 0
	for c in combos:
		sc.set("pose_anim", c[0])
		sc.set("pose_time", 0.2)
		sc.set("aim_spread", c[1])
		sc.set("aim_pitch", c[2])
		for k in 8:
			await process_frame
		var err := root.get_texture().get_image().save_png("C:/tmp/loadout/diag_%02d.png" % i)
		print("DIAG ", i, " ", c[3], " err=", err)
		i += 1
	quit(0)
