extends SceneTree
## Решающий тест: маркер A — копия кости через формулу сокета (физ-тик),
## маркер B — BoneAttachment3D (движок, следит за костью с модификатором).
## Если B в кулаке, а A у груди — сокеты читают сырую позу без модификатора.

func _initialize() -> void:
	call_deferred("_run")

func _marker(color: Color) -> MeshInstance3D:
	var m := MeshInstance3D.new()
	var s := SphereMesh.new()
	s.radius = 0.05
	s.height = 0.1
	m.mesh = s
	var mat := StandardMaterial3D.new()
	mat.albedo_color = color
	mat.emission_enabled = true
	mat.emission = color
	m.material_override = mat
	return m

func _run() -> void:
	var player: Node = load("res://Prefabs/player.tscn").instantiate()
	player.get_node("Visual").set("MoveThresholdMps", -1.0)  # AimArms оставлен true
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
	var w = load(cfg.WeaponScenePath).instantiate()
	w.Config = cfg
	player.add_child(w)
	for k in 90:
		await process_frame
	# скелет
	var skel: Skeleton3D = _find_skel(player.get_node("Visual"))
	var wl := skel.find_bone("mixamorig_LeftHand")
	# маркер A: формула BoneSocket (глобал = skel.global * get_bone_global_pose)
	var sock := Node3D.new()
	root.add_child(sock)
	sock.global_transform = Transform3D(Basis.IDENTITY, (skel.global_transform * skel.get_bone_global_pose(wl)).origin)
	sock.add_child(_marker(Color.RED))
	# маркер B: BoneAttachment3D
	var att := BoneAttachment3D.new()
	att.bone_name = "mixamorig_LeftHand"
	att.override_pose = false
	skel.add_child(att)
	att.add_child(_marker(Color.GREEN))
	for k in 5:
		await process_frame
	await process_frame
	print("A_socket ", sock.global_position)
	print("B_attach ", att.global_position)
	print("DIST ", sock.global_position.distance_to(att.global_position))
	# кадр
	var cam := Camera3D.new()
	root.add_child(cam)
	cam.position = Vector3(-0.8, 1.8, 1.6)
	cam.look_at(Vector3(0, 1.35, 0), Vector3.UP)
	cam.current = true
	for k in 5:
		await process_frame
	root.get_texture().get_image().save_png("C:/tmp/loadout/markers.png")
	print("SHOT markers")
	quit(0)

func _find_skel(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skel(c)
		if s:
			return s
	return null
