extends SceneTree
## Генератор калибровочной сцены экипировки OMA.
## Запуск: godot -s Tools/make_calib_scene.gd
## Создаёт Tools/calib_loadout.tscn: герой (scale 3, как в игре), застывший
## в pistol_idle; сокеты на ОБЕИХ руках/плечах и на спине; у каждого
## ручного/плечевого оружия — по две модели (_L и _R), стороны калибруются
## раздельно (зеркал нет). Подгонка — гизмо в редакторе, числа потом
## вычитываются из файла и переносятся в WeaponVisuals.cs.

const HERO := "res://Objects/Models/Heroes/OneManArmy/oma_hero.glb"
const WPN_DIR := "res://Objects/Models/Heroes/OneManArmy/weapon"
const OUT := "res://Tools/calib_loadout.tscn"
const PREVIEW_SCRIPT := "res://Tools/calib_preview.gd"
const POSE_ANIM := "pistol_idle"

const HAND := ["grom", "myasorubka", "titan_blades", "electro_sabres", "repulsory", "plazma_igly"]
const SHOULDER := ["dalnoboy", "krio_blaster", "kuvarda", "relsotron", "chain_blades", "plasmatron"]
const BACK := ["zalp", "tolchok", "emi_morta"]
const MOUNT_IDS := ["cyclon", "plazmagan"]

# Ветка «Роботизированная» (16.12): турели/дроны/мина — размещаемые юниты,
# НЕ экипировка на костях. В калибровочной сцене — в ряд у корня (группа
# «Robo»): турели и мина на полу, дроны — на высоте полёта.
const ROBO_FLOOR := [
	"oma_mine", "oma_auto_turret", "oma_tesla_turret",
	"oma_mortar_turret", "oma_minigun_turret",
]
const ROBO_FLYING := ["oma_gun_drone", "oma_support_drone", "oma_siege_drone"]

# Стартовые масштабы (мировые) — просто прикидка, подгоняется гизмо.
const INIT_SCALE := {
	"grom": 0.35, "myasorubka": 0.35, "titan_blades": 0.35, "electro_sabres": 0.35,
	"repulsory": 0.35, "plazma_igly": 0.35,
	"dalnoboy": 0.5, "krio_blaster": 0.5, "kuvarda": 0.5, "relsotron": 0.5,
	"chain_blades": 0.5, "plasmatron": 0.5,
	"cyclon": 0.5, "plazmagan": 0.5, "zalp": 0.5, "tolchok": 0.5, "emi_morta": 0.5,
}

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var scene_root := Node3D.new()
	scene_root.name = "CalibLoadout"
	scene_root.set_script(load(PREVIEW_SCRIPT))
	root.add_child(scene_root)

	var hero: PackedScene = load(HERO)
	if hero == null:
		print("ERROR: не загрузился герой ", HERO)
		quit(1)
		return
	var visual := hero.instantiate()
	visual.name = "Hero"
	visual.scale = Vector3(3, 3, 3)
	visual.set_script(load("res://Scripts/Players/HeroAnimationController.cs"))
	scene_root.add_child(visual)

	for k in 10:
		await process_frame

	var skeleton := _find_skeleton(visual)
	if skeleton == null:
		print("ERROR: Skeleton3D не найден")
		quit(1)
		return

	var internals: Array = []
	_collect_descendants(visual, internals)

	var sockets := Node3D.new()
	sockets.name = "Sockets"
	scene_root.add_child(sockets)

	var hand_l := _make_socket(sockets, "HandL", "mixamorig_LeftHand")
	var hand_r := _make_socket(sockets, "HandR", "mixamorig_RightHand")
	var sh_l := _make_socket(sockets, "ShoulderL", "mixamorig_LeftShoulder")
	var sh_r := _make_socket(sockets, "ShoulderR", "mixamorig_RightShoulder")
	var back := _make_socket(sockets, "Back", "mixamorig_Spine2")
	var mount := _make_socket(sockets, "Mount", "mixamorig_Spine2")
	mount.visible = false  # показывать глазиком только при калибровке крепления

	var mount_model_root: Node3D = null
	var mm: PackedScene = load(WPN_DIR + "/wpn_back_mount.glb")
	if mm:
		var mmod := mm.instantiate()
		mmod.name = "wpn_back_mount"
		mount.add_child(mmod)
		_collect_descendants(mmod, internals)
		mount_model_root = mmod
	else:
		print("WARN: не загрузилось крепление спины")

	for wid in HAND:
		_add_weapon(hand_l, wid, "L", internals)
		_add_weapon(hand_r, wid, "R", internals)
	for wid in SHOULDER:
		_add_weapon(sh_l, wid, "L", internals)
		_add_weapon(sh_r, wid, "R", internals)
	for wid in BACK:
		_add_weapon(back, wid, "B", internals)
	for wid in MOUNT_IDS:
		if mount_model_root:
			_add_weapon(mount_model_root, wid, "B", internals)

	# Роботизированная ветка — размещаемые юниты в ряд у корня (не на сокетах).
	var robo := Node3D.new()
	robo.name = "Robo"
	scene_root.add_child(robo)
	var rx := -3.0
	for fid in ROBO_FLOOR:
		_add_robo(robo, fid, Vector3(rx, 0.0, 1.8), internals)
		rx += 1.2
	for fid in ROBO_FLYING:
		_add_robo(robo, fid, Vector3(rx, 1.5, 1.8), internals)
		rx += 1.2

	visual.set_script(null)
	_set_owner(scene_root, scene_root, internals)

	var packed := PackedScene.new()
	var err := packed.pack(scene_root)
	if err != OK:
		print("ERROR: pack failed ", err)
		quit(1)
		return
	err = ResourceSaver.save(packed, OUT)
	if err != OK:
		print("ERROR: save failed ", err)
		quit(1)
		return
	print("CALIB scene saved=", OUT)
	quit(0)

func _make_socket(parent: Node3D, name: String, bone: String) -> Node3D:
	var s := Node3D.new()
	s.name = name
	s.set_meta("bone", bone)
	parent.add_child(s)
	return s

func _add_weapon(parent: Node3D, wid: String, side: String, internals: Array) -> void:
	var scene: PackedScene = load(WPN_DIR + "/wpn_%s.glb" % wid)
	if scene == null:
		print("WARN: не загрузилось оружие ", wid)
		return
	var m := scene.instantiate()
	m.name = "%s_%s" % [wid, side]
	var sc: float = INIT_SCALE.get(wid, 0.35)
	m.scale = Vector3(sc, sc, sc)
	m.visible = false  # показывать глазиком по одной при калибровке
	parent.add_child(m)
	_collect_descendants(m, internals)

func _add_robo(parent: Node3D, fid: String, pos: Vector3, internals: Array) -> void:
	var scene: PackedScene = load(WPN_DIR + "/%s.glb" % fid)
	if scene == null:
		print("WARN: не загрузилась робо-модель ", fid)
		return
	var m := scene.instantiate()
	m.name = fid.trim_prefix("oma_")
	m.position = pos
	parent.add_child(m)
	_collect_descendants(m, internals)

func _collect_descendants(n: Node, acc: Array) -> void:
	for c in n.get_children():
		acc.append(c)
		_collect_descendants(c, acc)

func _set_owner(n: Node, scene_root: Node, internals: Array) -> void:
	for c in n.get_children():
		if c in internals:
			continue
		c.owner = scene_root
		_set_owner(c, scene_root, internals)

func _find_skeleton(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skeleton(c)
		if s != null:
			return s
	return null
