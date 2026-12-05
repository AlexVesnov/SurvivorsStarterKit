extends SceneTree
## Рендер героя (или любого GLB) со светом и проигрыванием анимации:
##   godot -s Tools/shot_hero.gd -- --model res://Objects/Models/Heroes/OneManArmy/oma_hero.glb --anim run_fwd --out C:/tmp/oma.png
## Если --anim не указан — рендерится rest-поза.

var _out := "C:\\tmp\\hero.png"
var _model := ""
var _anim := ""
var _scale := 1.0

func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	var i := 0
	while i < args.size():
		match args[i]:
			"--out": _out = args[i + 1]; i += 2
			"--model": _model = args[i + 1]; i += 2
			"--anim": _anim = args[i + 1]; i += 2
			"--scale": _scale = float(args[i + 1]); i += 2
			_: i += 1
	call_deferred("_run")

func _run() -> void:
	if _model == "":
		print("ERROR: укажи --model")
		quit(1)
		return
	var packed: PackedScene = load(_model)
	if packed == null:
		print("ERROR: не загрузился ", _model)
		quit(1)
		return
	var inst: Node3D = packed.instantiate() as Node3D
	inst.scale = Vector3.ONE * _scale
	root.add_child(inst)

	# Свет
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -30, 0)
	sun.light_energy = 1.2
	root.add_child(sun)
	var we := WorldEnvironment.new()
	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	var sky := Sky.new()
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sun_angle_max = 30.0
	sky_mat.sun_curve = 0.15
	sky.sky_material = sky_mat
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_energy = 0.6
	we.environment = env
	root.add_child(we)

	# Материалы — диагностика
	_dump_materials(inst)

	# Поза костей до анимации
	_print_bone(inst, "rest")

	# Анимация
	if _anim != "":
		var ap: AnimationPlayer = _find_anim_player(inst)
		if ap == null:
			print("ERROR: AnimationPlayer не найден")
		elif not ap.has_animation(_anim):
			print("ERROR: клипа нет: ", _anim, " доступные: ", ap.get_animation_list())
		else:
			ap.play(_anim)
			for k in 10:
				await process_frame
			_print_bone(inst, "anim")

	# Камера
	var cam := Camera3D.new()
	root.add_child(cam)
	var t := Vector3(0, 1.0, 0)
	cam.position = t + Vector3(2.4, 1.6, 3.2)
	cam.look_at(t, Vector3.UP)
	cam.current = true

	for k in 30:
		await process_frame
	var img := root.get_texture().get_image()
	var err := img.save_png(_out)
	print("SHOT saved=%s err=%s" % [_out, err])
	quit(0 if err == OK else 1)

func _find_anim_player(n: Node) -> AnimationPlayer:
	if n is AnimationPlayer:
		return n as AnimationPlayer
	for c in n.get_children():
		var r := _find_anim_player(c)
		if r != null:
			return r
	return null

func _print_bone(inst: Node3D, tag: String) -> void:
	var sk := _find_skeleton(inst)
	if sk == null:
		print("  [", tag, "] Skeleton3D не найден")
		return
	for bn in ["mixamorig_Hips", "mixamorig_Head", "mixamorig_LeftHand"]:
		var bi := sk.find_bone(bn)
		if bi < 0:
			continue
		var gp: Vector3 = sk.global_transform * sk.get_bone_global_pose(bi).origin
		print("  [", tag, "] ", bn, " (%.3f, %.3f, %.3f)" % [gp.x, gp.y, gp.z])

func _find_skeleton(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n as Skeleton3D
	for c in n.get_children():
		var r := _find_skeleton(c)
		if r != null:
			return r
	return null

func _dump_materials(n: Node) -> void:
	if n is MeshInstance3D:
		var mi := n as MeshInstance3D
		var mesh := mi.mesh
		if mesh == null:
			return
		for si in mesh.get_surface_count():
			var m: Material = mi.get_surface_override_material(si)
			if m == null:
				m = mesh.surface_get_material(si)
			if m is StandardMaterial3D:
				var sm := m as StandardMaterial3D
				print("  MAT ", n.name, "/", si, " albedo=", sm.albedo_color, " tex=", sm.albedo_texture != null, " metallic=", sm.metallic, " rough=", sm.roughness)
	for c in n.get_children():
		_dump_materials(c)
