extends SceneTree
## Проверка: сцена с freeze=true (как сохранил пользователь) грузится
## с корректной позой рук, а не с "двойным разведением".
func _initialize() -> void:
	call_deferred("_run")
func _run() -> void:
	var packed: PackedScene = load("res://Tools/calib_loadout.tscn")
	var sc := packed.instantiate()
	sc.set("freeze", true)  # имитируем сцену, сохранённую с freeze
	root.add_child(sc)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -30, 0)
	sc.add_child(sun)
	var cam := Camera3D.new()
	sc.add_child(cam)
	cam.position = Vector3(0, 1.8, 3.2)
	cam.look_at(Vector3(0, 1.4, 0), Vector3.UP)
	cam.current = true
	for k in 10:
		await process_frame
	for i in 3:
		for k in 20:
			await process_frame
		root.get_texture().get_image().save_png("C:/tmp/loadout/frz_%02d.png" % i)
		print("FRZ ", i)
	quit(0)
