extends SceneTree
## Генератор сцены подгонки рук Crime King (Tools/ck_calib.tscn).
## Запуск: godot -s Tools/make_ck_calib_scene.gd
## Boss — модель босса (масштаб 3, как в игре); HandR/HandL — свободные
## сферы-маркеры кистей; Gatling — свободная модель оружия.
## Владелец двигает всё гизмо, сохраняет сцену; агент вычитывает трансформы.

const BOSS := "res://Objects/Models/Bosses/crime_king/crime_king.glb"
const GATLING := "res://Objects/Models/Bosses/crime_king/gatling_gun_Crime_King.glb"
const OUT := "res://Tools/ck_calib.tscn"
const PREVIEW_SCRIPT := "res://Tools/ck_calib_preview.gd"


func _initialize() -> void:
	call_deferred("_run")


func _sphere(color: Color, radius: float) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var mesh := SphereMesh.new()
	mesh.radius = radius
	mesh.height = radius * 2.0
	var mat := StandardMaterial3D.new()
	mat.albedo_color = color
	mat.emission_enabled = true
	mat.emission = color * 0.6
	mesh.material = mat
	mi.mesh = mesh
	return mi


func _run() -> void:
	var scene_root := Node3D.new()
	scene_root.name = "CkCalib"
	scene_root.set_script(load(PREVIEW_SCRIPT))
	root.add_child(scene_root)

	var boss_scene: PackedScene = load(BOSS)
	if boss_scene == null:
		print("ERROR: не загрузился босс ", BOSS)
		quit(1)
		return
	var boss := boss_scene.instantiate()
	boss.name = "Boss"
	boss.scale = Vector3(3, 3, 3)
	scene_root.add_child(boss)
	boss.owner = scene_root

	# Сферы-маркеры: стартуют у кистей T-позы (масштаб 3, оси Godot).
	# Правая кисть персонажа — в −X (красная), левая — +X (синяя).
	var hand_r := _sphere(Color(1.0, 0.15, 0.1), 0.09)
	hand_r.name = "HandR"
	hand_r.position = Vector3(-0.39, 0.02, 0.78) * 3.0
	scene_root.add_child(hand_r)
	hand_r.owner = scene_root

	var hand_l := _sphere(Color(0.1, 0.3, 1.0), 0.09)
	hand_l.name = "HandL"
	hand_l.position = Vector3(0.39, 0.02, 0.78) * 3.0
	scene_root.add_child(hand_l)
	hand_l.owner = scene_root

	var gatling_scene: PackedScene = load(GATLING)
	if gatling_scene == null:
		print("ERROR: не загрузился гатлинг ", GATLING)
		quit(1)
		return
	var gatling := gatling_scene.instantiate()
	gatling.name = "Gatling"
	gatling.position = Vector3(0.0, 0.1, 1.2)
	scene_root.add_child(gatling)
	gatling.owner = scene_root

	var packed := PackedScene.new()
	var err := packed.pack(scene_root)
	if err != OK:
		print("ERROR pack: ", err)
		quit(1)
		return
	err = ResourceSaver.save(packed, OUT)
	if err != OK:
		print("ERROR save: ", err)
		quit(1)
		return
	print("SAVED ", OUT)
	quit()


func owner_of(n: Node, o: Node) -> void:
	n.owner = o
	for c in n.get_children():
		owner_of(c, o)
