extends SceneTree
## Генератор калибровочной сцены экипировки Элементалиста.
## Запуск: godot -s Tools/make_calib_scene_elementalist.gd
## Создаёт Tools/calib_loadout_elementalist.tscn: герой
## «Elementalis_Standing Idle.fbx» (scale 3, как в игре), клипы пяти
## дополнительных FBX копируются в AnimationPlayer "Calibs" под именами
## elem/cast_right|cast_left|twohand_fire|twohand_air|summon; сокеты на
## обеих кистях и спине; сосулька — по модели на каждую сторону; орбитальные
## модули (каменный кулак, ледяные клинки) — у корня сцены (группа "Orbit"),
## НЕ на сокетах: владелец расставляет их сам (кулак/клинки крутятся
## вокруг героя, а не сидят в руках).

const DIR := "res://Objects/Models/Heroes/The Elementalist"
const HERO := DIR + "/Elementalis_Standing Idle.fbx"
const WPN_DIR := DIR + "/weapon"
const OUT := "res://Tools/calib_loadout_elementalist.tscn"
const PREVIEW_SCRIPT := "res://Tools/calib_preview_elementalist.gd"

# Дополнительные клипы: pose_name -> FBX-файл. Имена с пробелами —
# см. инвентарь ассетов героя.
const EXTRA_CLIPS := {
	"cast_right": DIR + "/Elementalist_Magic_Attack_Right_hand.fbx",
	"cast_left": DIR + "/Elementalist_Magic_Attack_Left_hand.fbx",
	"twohand_fire": DIR + "/Elementalist_Standing 2H Magic Attack_fire.fbx",
	"twohand_air": DIR + "/Elementalist_Standing_2H_Magic_Attack_Air.fbx",
	"summon": DIR + "/Elementalist_Summon.fbx",
}

# Ручное оружие с 3D-моделью — калибруется на обеих кистях (бросок сосульки).
const HAND := {
	"icicle": "wpn_elementalist_icicle.glb",
}

# Орбитальные модули — у корня сцены (не в руках): кулак и клинки крутятся
# вокруг героя; владелец задаёт им посадку (масштаб/поворот/смещение).
const ORBITALS := [
	["stone_fist", "wpn_elementalist_stone_fist.glb", Vector3(0, 1.0, 2.4)],
	["ice_blades", "wpn_elementalist_ice_blades.glb", Vector3(0, 0.8, 2.2)],
]

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var scene_root := Node3D.new()
	scene_root.name = "CalibLoadoutElementalist"
	scene_root.set_script(load(PREVIEW_SCRIPT))

	var hero: PackedScene = load(HERO)
	if hero == null:
		print("ERROR: не загрузился герой ", HERO)
		quit(1)
		return
	var visual := hero.instantiate()
	visual.name = "Hero"
	visual.scale = Vector3(3, 3, 3)
	root.add_child(scene_root)
	scene_root.add_child(visual)

	for k in 10:
		await process_frame

	var skeleton := _find_skeleton(visual)
	var anim_player := _find_anim(visual)
	if skeleton == null or anim_player == null:
		print("ERROR: Skeleton3D/AnimationPlayer не найдены")
		quit(1)
		return

	# Все клипы — в ОТДЕЛЬНЫЙ AnimationPlayer "Calibs" на корне сцены:
	# библиотека в плеере внутри инстансированной FBX-сцены при pack()
	# теряется. Пути треков переносим на фактический путь скелета героя.
	var calibs := AnimationPlayer.new()
	calibs.name = "Calibs"
	scene_root.add_child(calibs)

	var lib := AnimationLibrary.new()
	var skel_path: String = str(scene_root.get_path_to(skeleton))
	for pose in EXTRA_CLIPS:
		var ps: PackedScene = load(EXTRA_CLIPS[pose])
		if ps == null:
			print("WARN: не загрузился клип ", EXTRA_CLIPS[pose])
			continue
		var inst := ps.instantiate()
		root.add_child(inst)
		var ap := _find_anim(inst)
		if ap == null or ap.get_animation_list().is_empty():
			print("WARN: нет AnimationPlayer в ", EXTRA_CLIPS[pose])
			inst.queue_free()
			continue
		var clip: Animation = _retarget(ap.get_animation(ap.get_animation_list()[0]).duplicate(), skel_path)
		lib.add_animation(pose, clip)
		inst.queue_free()
	calibs.add_animation_library("elem", lib)
	print("Calibs clips: ", calibs.get_animation_list())

	var internals: Array = []
	_collect_descendants(visual, internals)

	var sockets := Node3D.new()
	sockets.name = "Sockets"
	scene_root.add_child(sockets)

	var hand_l := _make_socket(sockets, "HandL", "mixamorig_LeftHand")
	var hand_r := _make_socket(sockets, "HandR", "mixamorig_RightHand")
	var back := _make_socket(sockets, "Back", "mixamorig_Spine2")

	for wid in HAND:
		_add_weapon(hand_l, wid, HAND[wid], "L", internals)
		_add_weapon(hand_r, wid, HAND[wid], "R", internals)

	# Орбитальные модули — у корня сцены (группа "Orbit").
	var orbit := Node3D.new()
	orbit.name = "Orbit"
	scene_root.add_child(orbit)
	for item in ORBITALS:
		var name: String = item[0]
		var file: String = item[1]
		var pos: Vector3 = item[2]
		var ps: PackedScene = load(WPN_DIR + "/" + file)
		if ps == null:
			print("WARN: не загрузился орбитальный модуль ", file)
			continue
		var m := ps.instantiate()
		m.name = name
		m.position = pos
		orbit.add_child(m)
		_collect_descendants(m, internals)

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

## Заменяет в клипе узловую часть путей треков на фактический путь скелета
## героя от корня сцены (сабнейм кости сохраняется).
func _retarget(clip: Animation, skel_path: String) -> Animation:
	for t in range(clip.get_track_count()):
		var p := clip.track_get_path(t)
		var subs: Array = []
		for i in range(p.get_subname_count()):
			subs.append(p.get_subname(i))
		clip.track_set_path(t, NodePath(skel_path + ":" + ":".join(subs)))
	return clip

func _make_socket(parent: Node3D, name: String, bone: String) -> Node3D:
	var s := Node3D.new()
	s.name = name
	s.set_meta("bone", bone)
	parent.add_child(s)
	return s

func _add_weapon(parent: Node3D, wid: String, file: String, side: String, internals: Array) -> void:
	var scene: PackedScene = load(WPN_DIR + "/" + file)
	if scene == null:
		print("WARN: не загрузилось оружие ", file)
		return
	var m := scene.instantiate()
	m.name = "%s_%s" % [wid, side]
	m.visible = false  # показывать глазиком по одной при калибровке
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

func _find_anim(n: Node) -> AnimationPlayer:
	if n is AnimationPlayer:
		return n
	for c in n.get_children():
		var s := _find_anim(c)
		if s != null:
			return s
	return null
