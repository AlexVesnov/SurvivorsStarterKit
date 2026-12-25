extends SceneTree
## Генератор калибровочных сцен врагов (Tools/enemy_calib/*.tscn).
## Запуск: godot -s Tools/make_enemy_calib_scenes.gd
## Для каждого префаба с оружием на BoneFollower3D создаёт сцену:
## чистая модель врага (анимация ходьбы, freeze), сокет следит за костью,
## оружие — ребёнок сокета с текущим калибровочным трансформом.
## Подгонка гизмо → локальный трансформ переносится в префаб.

const PREFAB_DIR := "res://Prefabs/Enemies"
const OUT_DIR := "res://Tools/enemy_calib"
const PREVIEW_SCRIPT := "res://Tools/enemy_calib_preview.gd"
const FOLLOWER_SCRIPT := "res://Scripts/Enemies/BoneFollower3D.gd"


func _initialize() -> void:
	call_deferred("_run")


func _owner(n: Node, o: Node) -> void:
	n.owner = o
	for c in n.get_children():
		_owner(c, o)


func _run() -> void:
	var follower_script: Script = load(FOLLOWER_SCRIPT)
	var preview_script: Script = load(PREVIEW_SCRIPT)
	var dir := DirAccess.open(PREFAB_DIR)
	if dir == null:
		print("ERROR: нет каталога ", PREFAB_DIR)
		quit(1)
		return
	if DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT_DIR)) != OK:
		print("ERROR: не создался ", OUT_DIR)
		quit(1)
		return

	var made := 0
	for f in dir.get_files():
		if not f.ends_with(".tscn"):
			continue
		var prefab_path := PREFAB_DIR + "/" + f
		var packed: PackedScene = load(prefab_path)
		if packed == null:
			continue
		var inst := packed.instantiate()
		var visual := inst.get_node_or_null("Visual") as Node3D
		if visual == null:
			inst.free()
			continue
		var follower: Node3D = null
		for c in visual.get_children():
			if c.get_script() == follower_script:
				follower = c
				break
		if follower == null:
			inst.free()
			continue

		var visual_scene := visual.scene_file_path
		var bone: StringName = follower.get("bone_name")
		var prop_path: NodePath = follower.get("prop_path")
		var prop := follower.get_node_or_null(prop_path) as Node3D
		if visual_scene == "" or prop == null:
			inst.free()
			continue
		var weapon_scene := prop.scene_file_path
		var weapon_transform := prop.transform
		inst.free()
		if weapon_scene == "":
			continue

		var root := Node3D.new()
		root.name = "EnemyCalib"
		root.set_script(preview_script)
		root.set_meta("prefab", prefab_path)
		root.set_meta("prop", String(prop_path))
		root.add_to_group("enemy_calib_scene")

		var vs: PackedScene = load(visual_scene)
		if vs == null:
			root.free()
			continue
		var v := vs.instantiate() as Node3D
		v.name = "Visual"
		v.transform = visual.transform
		root.add_child(v)

		var sock := Node3D.new()
		sock.name = "BoneFollower3D"
		sock.script = follower_script
		sock.set("bone_name", bone)
		v.add_child(sock)

		var ws: PackedScene = load(weapon_scene)
		if ws == null:
			root.free()
			continue
		var w := ws.instantiate() as Node3D
		w.name = String(prop_path)
		w.transform = weapon_transform
		sock.add_child(w)

		_owner(root, root)
		var out := PackedScene.new()
		if out.pack(root) != OK:
			print("ERROR pack ", f)
			root.free()
			continue
		var out_path := OUT_DIR + "/" + f
		if ResourceSaver.save(out, out_path) != OK:
			print("ERROR save ", out_path)
			root.free()
			continue
		made += 1
		print("SAVED ", out_path, " bone=", bone, " prop=", prop_path)
	print("DONE scenes=", made)
	quit()
