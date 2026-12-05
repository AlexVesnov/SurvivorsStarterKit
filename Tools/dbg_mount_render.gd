extends SceneTree
## Рендер: вид сзади героя — где на самом деле wpn_back_mount.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var sc: Node = load("res://Tools/calib_loadout.tscn").instantiate()
	root.add_child(sc)
	await process_frame
	await process_frame
	# только спинная группа, всё остальное скрыть
	var s: Node = sc.get_node("Sockets")
	for n in s.get_children():
		n.visible = n.name == "Mount"
	sc.get_node("Sockets/Mount/wpn_back_mount").visible = true
	for n in sc.get_node("Sockets/Mount/wpn_back_mount").get_children():
		if n is Node3D:
			n.visible = true
	var cam := Camera3D.new()
	root.add_child(cam)
	cam.position = Vector3(0.5, 2.6, -5.5)  # сзади-сверху
	cam.look_at(Vector3(0, 1.6, -0.5))
	cam.current = true
	var light := DirectionalLight3D.new()
	light.rotation_degrees = Vector3(-40, 30, 0)
	root.add_child(light)
	var vp := root.get_viewport()
	vp.size = Vector2i(900, 700)
	await process_frame
	await process_frame
	var img := vp.get_texture().get_image()
	img.save_png("C:/tmp/loadout/mount_render.png")
	print("saved")
	quit(0)
