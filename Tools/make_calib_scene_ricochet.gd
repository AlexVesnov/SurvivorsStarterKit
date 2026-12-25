extends SceneTree
## Генератор калибровочной сцены экипировки Рикошета.
## Запуск: godot -s Tools/make_calib_scene_ricochet.gd
## Создаёт Tools/calib_loadout_ricochet.tscn: герой ricochet_Idle.fbx
## (scale 3, как в игре), клипы трёх дополнительных FBX копируются в его
## AnimationPlayer под именами ric/idle|pistol_run|rifle_run|sword_slash;
## сокеты на обеих руках и спине; у каждого оружия — по две модели
## (_L и _R, стороны калибруются раздельно, зеркал нет).

const DIR := "res://Objects/Models/Heroes/Ricochet"
const HERO := DIR + "/ricochet_Idle.fbx"
const WPN_DIR := DIR + "/weapon"
const OUT := "res://Tools/calib_loadout_ricochet.tscn"
const PREVIEW_SCRIPT := "res://Tools/calib_preview_ricochet.gd"
const POSE_ANIM := "dagger_knife_right"

# Дополнительные клипы: pose_name -> FBX-файл. Базовая стойка героя
# (mixamo_com из ricochet_Idle.fbx) в сцену не идёт — вместо неё
# стойка с коротким холодным оружием. Холодное оружие — отдельно
# для правой и левой руки (14.12, владелец): калибровать каждую
# сторону со своей анимацией.
const EXTRA_CLIPS := {
	"dagger_knife_right": DIR + "/Ricochet_dagger_knife_right v.2.fbx",
	"dagger_knife_left": DIR + "/Ricochet_dagger_knife_left v.2.fbx",
	"pistol_run": DIR + "/Ricochet_Pistol _Run_Forward.fbx",
	"rifle_run": DIR + "/ricochet_Run_Forward_rifle.fbx",
	"sword_slash_right": DIR + "/Ricochet_Sword_Slash_right.fbx",
	"sword_slash_left": DIR + "/Ricochet_Sword_Slash_left.fbx",
}

# Ручное/метательное оружие — калибруется на обеих кистях.
const HAND := [
	"pistol", "smg", "revolver", "rifle", "rifle_grenade_launcher",
	"sword", "knife", "knuckles", "tomahawk", "tanto", "shuriken",
	"katana", "kusarigama",
]

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var scene_root := Node3D.new()
	scene_root.name = "CalibLoadoutRicochet"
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

	# Собираем все клипы в ОТДЕЛЬНЫЙ AnimationPlayer "Calibs" на корне сцены:
	# библиотека, добавленная в плеер внутри инстансированной FBX-сцены,
	# при pack() теряется (внутренние узлы не принадлежат сцене).
	# Пути треков в клипах относительны ("Skeleton3D:кость"), переносим на
	# фактический путь скелета героя от корня сцены.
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
	calibs.add_animation_library("ric", lib)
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
		_add_weapon(hand_l, wid, "L", internals)
		_add_weapon(hand_r, wid, "R", internals)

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

func _add_weapon(parent: Node3D, wid: String, side: String, internals: Array) -> void:
	var scene: PackedScene = load(WPN_DIR + "/wpn_rikoshet_%s.glb" % wid)
	if scene == null:
		print("WARN: не загрузилось оружие ", wid)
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
