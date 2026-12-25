extends SceneTree
## Генератор калибровочной сцены экипировки Тарантула.
## Запуск: godot -s Tools/make_calib_scene_tarantul.gd
## Создаёт Tools/calib_loadout_tarantul.tscn: герой Tarantul_Idle.fbx
## (scale 3, как в игре), клипы четырёх дополнительных FBX копируются в
## AnimationPlayer "Calibs" под именами tar/boxing_right|boxing_left|
## pistol_run|throw; сокеты на обеих кистях и спине; ручное оружие с
## 3D-моделями (web_launcher, chitin_blades) — по модели на каждую сторону;
## паучки роя — в ряд на полу у ног (группа "Swarm"), роевой модуль —
## над головой. Паучки НЕ на сокетах — владелец расставляет их сам
## (они живут на уровне ног / висят над героем, а не в руках).

const DIR := "res://Objects/Models/Heroes/Tarantul"
const HERO := DIR + "/Tarantul_Idle.fbx"
const WPN_DIR := DIR + "/weapon"
const OUT := "res://Tools/calib_loadout_tarantul.tscn"
const PREVIEW_SCRIPT := "res://Tools/calib_preview_tarantul.gd"

# Дополнительные клипы: pose_name -> FBX-файл. Базовая стойка героя
# (mixamo_com из Tarantul_Idle.fbx) в сцену не идёт — вместо неё бокс.
# Бокс — отдельно для правой и левой руки (как dagger_knife у Рикошета).
const EXTRA_CLIPS := {
	"boxing_right": DIR + "/Tarantul_Boxing_Right.fbx",
	"boxing_left": DIR + "/Tarantul_Boxing_Left.fbx",
	"pistol_run": DIR + "/Tarantul_Pistol_Run.fbx",
	"throw": DIR + "/Tarantul_Throw.fbx",
}

# Ручное оружие с 3D-моделями — калибруется на обеих кистях.
# Когти/жало/нить/плевок моделей не имеют (анимация бокса/поза достаточны).
const HAND := {
	"web_launcher": "wpn_web_launcher.glb",
	"chitin_blades": "wpn_tarantul_chitin_blades.glb",
}

# Паучки роя и роевой модуль — на полу в ряд и над головой (не в руках).
const FLOOR_SPIDERS := [
	"wpn_tarantul_spider_poison.glb",
	"wpn_tarantul_spider_bomb.glb",
	"wpn_tarantul_spider_heavy.glb",
	"wpn_tarantul_spider_atomic.glb",
]
const SWARM_MODULE := "wpn_tarantul_swarm_module.glb"

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var scene_root := Node3D.new()
	scene_root.name = "CalibLoadoutTarantul"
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
	calibs.add_animation_library("tar", lib)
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

	# Паучки роя — в ряд на полу перед героем (уровень ног); роевой модуль
	# — над головой. Видимы сразу: владелец подгоняет масштаб/поворот гизмо.
	var swarm := Node3D.new()
	swarm.name = "Swarm"
	scene_root.add_child(swarm)
	var x := -1.5
	for f in FLOOR_SPIDERS:
		var ps: PackedScene = load(WPN_DIR + "/" + f)
		if ps == null:
			print("WARN: не загрузился паук ", f)
			continue
		var m := ps.instantiate()
		m.name = f.get_basename().trim_prefix("wpn_tarantul_")
		m.position = Vector3(x, 0.0, 1.6)
		x += 1.0
		swarm.add_child(m)
		_collect_descendants(m, internals)
	var mod_scene: PackedScene = load(WPN_DIR + "/" + SWARM_MODULE)
	if mod_scene != null:
		var mod := mod_scene.instantiate()
		mod.name = "swarm_module"
		mod.position = Vector3(0, 2.4, 0)
		swarm.add_child(mod)
		_collect_descendants(mod, internals)
	else:
		print("WARN: не загрузился роевой модуль ", SWARM_MODULE)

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
