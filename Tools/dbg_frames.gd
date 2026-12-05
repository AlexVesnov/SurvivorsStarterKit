extends SceneTree
## Проверка WYSIWYG: живая анимация + AimModifier (реплика игрового
## HeroArmAimModifier). Ловим 3 момента бега — поза должна быть «руки
## вперёд, разнесённые», как в игре.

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

	var cam := Camera3D.new()
	sc.add_child(cam)
	# Вид сверху-спереди, как у пользователя в редакторе.
	cam.position = Vector3(0, 3.4, 2.6)
	cam.look_at(Vector3(0, 1.4, 0), Vector3.UP)
	cam.fov = 45.0
	cam.current = true

	for i in 6:
		await process_frame
		var img := root.get_texture().get_image()
		var err := img.save_png("C:/tmp/loadout/live_%02d.png" % i)
		print("LIVE ", i, " err=", err)
	quit(0)
