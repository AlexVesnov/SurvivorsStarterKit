@tool
extends Node3D
## Сцена живой подгонки экипировки Элементалиста
## (Tools/calib_loadout_elementalist.tscn). Клипы собраны генератором
## make_calib_scene_elementalist.gd в AnimationPlayer "Calibs"
## (библиотека "elem"): cast_right, cast_left, twohand_fire, twohand_air,
## summon. Подгонка — ГИЗМО во вьюпорте: выделить модель, тянуть мышкой,
## Ctrl+S. Сокеты сами следят за костями (как в игре), поэтому локальные
## трансформы моделей из этой сцены переносятся в WeaponVisuals.cs /
## ElemOrbit.OrbitModelCalib без пересчёта. СТОРОНЫ калибровать РАЗДЕЛЬНО —
## каст для каждой руки свой клип (cast_left/right). Орбитальные модули
## (каменный кулак, ледяные клинки) — в группе "Orbit" у корня сцены,
## они НЕ на сокетах: владелец задаёт им посадку (масштаб/поворот).

## Клип, который играет в сцене. cast_* — ручные касты (бросок сосульки,
## огненная стрела, ветер, цепная); twohand_* — двуручные касты единения;
## summon — призыв земли (стебли/шип/кулак/кристаллы).
@export_enum("cast_right", "cast_left", "twohand_fire", "twohand_air", "summon") var pose_anim := "cast_right":
	set(v):
		pose_anim = v
		_apply_pose.call_deferred()

## Разводка предплечий (градусы) — то же значение, что SpreadDeg
## у контроллера в игре (по умолчанию 20).
@export var aim_spread := 20.0

## Наклон рук к цели по вертикали (градусы) — PitchDeg из игры.
@export var aim_pitch := -30.0

## Заморозить анимацию на текущем кадре (для спокойной подгонки гизмо).
@export var freeze := false:
	set(v):
		freeze = v
		if not v:
			_has_frozen_base = false

## Скрывает героя, если модель врастает в корпус.
@export var hide_hero := false:
	set(v):
		hide_hero = v
		_apply_hero()

var _skel: Skeleton3D
var _anim: AnimationPlayer
var _arm_l := -1
var _arm_r := -1
var _frozen_l: Basis
var _frozen_r: Basis
var _has_frozen_base := false

## Фаза клипа, на которой замирает freeze: середина шага.
const FREEZE_PHASE := 0.4

func _ready() -> void:
	process_priority = 100
	_skel = _find_skel(get_node_or_null("Hero"))
	# Клипы поз собраны генератором в отдельном плеере "Calibs" на корне
	# (плеер внутри инстанса FBX не сохраняет библиотеки при pack).
	_anim = get_node_or_null("Calibs") as AnimationPlayer
	if _skel:
		_arm_l = _find_bone("LeftArm")
		_arm_r = _find_bone("RightArm")
	_apply_pose()
	_apply_hero()

func _process(_delta: float) -> void:
	if not is_inside_tree():
		return
	if freeze:
		if not _has_frozen_base:
			if _anim and _has_clip(pose_anim):
				_anim.play(_clip(pose_anim))
				_anim.seek(FREEZE_PHASE, true)
			if _skel and _arm_l >= 0 and _arm_r >= 0:
				_rotate(_arm_l, _delta_l())
				_rotate(_arm_r, _delta_r())
			_capture_frozen_base()
			_has_frozen_base = true
		if _anim and _anim.is_playing():
			_anim.pause()
		_apply_spread_frozen()
		_update_sockets()
		return
	if _anim != null and not _anim.is_playing() and _has_clip(pose_anim):
		_anim.play(_clip(pose_anim))
	_apply_spread()
	_update_sockets()

## Имя клипа в AnimationPlayer: генератор складывает все позы в библиотеку
## "elem", поэтому запрашиваем "elem/<pose>".
func _clip(pose: String) -> String:
	return "elem/" + pose

func _has_clip(pose: String) -> bool:
	return _anim != null and _anim.has_animation(_clip(pose))

func _find_bone(suffix: String) -> int:
	# Точное имя кости, затем перебор: импортёр FBX может слегка менять
	# префикс (mixamorig_ / mixamorig: и т.п.).
	if _skel.find_bone("mixamorig_" + suffix) >= 0:
		return _skel.find_bone("mixamorig_" + suffix)
	for i in range(_skel.get_bone_count()):
		if _skel.get_bone_name(i).ends_with(suffix):
			return i
	return -1

func _delta_l() -> Basis:
	var p := Basis.from_euler(Vector3(deg_to_rad(aim_pitch), 0, 0))
	return p * Basis.from_euler(Vector3(0, 0, -deg_to_rad(aim_spread)))

func _delta_r() -> Basis:
	var p := Basis.from_euler(Vector3(deg_to_rad(aim_pitch), 0, 0))
	return p * Basis.from_euler(Vector3(0, 0, deg_to_rad(aim_spread)))

func _capture_frozen_base() -> void:
	if _skel == null or _arm_l < 0 or _arm_r < 0:
		return
	_frozen_l = _delta_l().inverse() * _skel.get_bone_pose(_arm_l).basis
	_frozen_r = _delta_r().inverse() * _skel.get_bone_pose(_arm_r).basis

func _apply_spread_frozen() -> void:
	if _skel == null or _arm_l < 0 or _arm_r < 0:
		return
	var pose_l := _skel.get_bone_pose(_arm_l)
	pose_l.basis = _delta_l() * _frozen_l
	_skel.set_bone_pose(_arm_l, pose_l)
	var pose_r := _skel.get_bone_pose(_arm_r)
	pose_r.basis = _delta_r() * _frozen_r
	_skel.set_bone_pose(_arm_r, pose_r)

func _apply_spread() -> void:
	if _skel == null or _arm_l < 0 or _arm_r < 0:
		return
	if _anim == null or not _anim.is_playing():
		return
	var s_l := Basis.from_euler(Vector3(0, 0, -deg_to_rad(aim_spread)))
	var s_r := Basis.from_euler(Vector3(0, 0, deg_to_rad(aim_spread)))
	var p := Basis.from_euler(Vector3(deg_to_rad(aim_pitch), 0, 0))
	_rotate(_arm_l, p * s_l)
	_rotate(_arm_r, p * s_r)

func _rotate(idx: int, delta: Basis) -> void:
	var pose := _skel.get_bone_pose(idx)
	pose.basis = delta * pose.basis
	_skel.set_bone_pose(idx, pose)

func _apply_pose() -> void:
	if not is_inside_tree():
		return
	if _anim == null:
		_anim = get_node_or_null("Calibs") as AnimationPlayer
		if _anim == null:
			_anim = _find_anim(get_node_or_null("Hero"))
	if _anim != null and _has_clip(pose_anim):
		_anim.play(_clip(pose_anim))

func _update_sockets() -> void:
	if _skel == null:
		return
	var s := get_node_or_null("Sockets")
	if s == null:
		return
	for n in s.get_children():
		var bone: String = n.get_meta("bone", "")
		if bone.is_empty():
			continue
		var idx := _skel.find_bone(bone)
		if idx < 0:
			# Запасной вариант: поиск по суффиксу имени кости.
			var suffix := bone.trim_prefix("mixamorig_")
			idx = _find_bone(suffix)
			if idx < 0:
				continue
		var gp: Transform3D = _skel.global_transform * _skel.get_bone_global_pose(idx)
		n.global_transform = Transform3D(gp.basis.orthonormalized(), gp.origin)

func _apply_hero() -> void:
	if not is_inside_tree():
		return
	var hero := get_node_or_null("Hero")
	if hero:
		hero.visible = not hide_hero

func _find_skel(n: Node) -> Skeleton3D:
	if n == null:
		return null
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skel(c)
		if s:
			return s
	return null

func _find_anim(n: Node) -> AnimationPlayer:
	if n == null:
		return null
	if n is AnimationPlayer:
		return n
	for c in n.get_children():
		var s := _find_anim(c)
		if s:
			return s
	return null
