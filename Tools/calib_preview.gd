@tool
extends Node3D
## Сцена живой подгонки экипировки OMA (Tools/calib_loadout.tscn).
## Подгонка — ГИЗМО во вьюпорте: выделить модель оружия, тянуть мышкой,
## Ctrl+S. Сокеты сами следят за костями (как в игре), поэтому локальные
## трансформы моделей из этой сцены переносятся в WeaponVisuals.cs
## без пересчёта.
## Калибруем ЛЕВУЮ и ПРАВУЮ стороны РАЗДЕЛЬНО (модели с суффиксом _L/_R):
## в анимациях руки несимметричны, зеркал между сторонами нет.
##
## Поза героя = ЖИВАЯ анимация + разводка рук (реплика HeroArmAimModifier
## из игры: spread 28°, оси Z∓/±, затем pitch по X). Разводка применяется
## в _process с process_priority=100 — ПОСЛЕ AnimationPlayer, поэтому
## вид в сцене совпадает с игрой (WYSIWYG).

## Клип, который играет в сцене (по кругу). Бо́льшую часть времени в игре
## герой бежит — калибровку делать в "run_fwd".
@export_enum("run_fwd", "pistol_idle", "run_back", "strafe_left", "strafe_right") var pose_anim := "run_fwd":
	set(v):
		pose_anim = v
		_apply_pose.call_deferred()

## Разводка предплечий (градусы) — то же значение, что SpreadDeg
## у HeroArmAimModifier в игре (по умолчанию 28).
@export var aim_spread := 28.0

## Наклон рук к цели по вертикали (градусы) — PitchDeg из игры
## (там он считается по высоте цели, обычно −20…−40: враги ниже груди
## героя). 0 — цель вровень.
@export var aim_pitch := -30.0

## Заморозить анимацию на текущем кадре (для спокойной подгонки гизмо).
## Разводка при этом сохраняется (применяется абсолютно, без накопления).
## База под разводку захватывается лениво при первом кадре заморозки —
## иначе при загрузке сцены с freeze=true (сеттер до _ready) поза рук
## ломалась единичной матрицей вместо базы.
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
# База предплечий на момент заморозки (с дельтой разводки, снятой
# обратным поворотом) — чтобы в freeze держать абсолютную позу без
# накопления. Захватывается лениво при первом кадре freeze.
var _frozen_l: Basis
var _frozen_r: Basis
var _has_frozen_base := false

## Фаза клипа, на которой замирает freeze: середина шага — руки впереди
## героя, удобно резать оружие. Кадр 0 клипа — руки перекрещены, не подходит.
const FREEZE_PHASE := 0.4

func _ready() -> void:
	# Обрабатываемся ПОСЛЕ AnimationPlayer (приоритет 0 у него): читаем
	# позу костей уже после анимации — как модификатор скелета в игре.
	process_priority = 100
	_skel = _find_skel(get_node_or_null("Hero"))
	_anim = _find_anim(get_node_or_null("Hero"))
	if _skel:
		_arm_l = _skel.find_bone("mixamorig_LeftArm")
		_arm_r = _skel.find_bone("mixamorig_RightArm")
	_apply_pose()
	_apply_hero()

func _process(_delta: float) -> void:
	if not is_inside_tree():
		return
	if freeze:
		if not _has_frozen_base:
			# Детерминированная поза: прыгаем в середину клипа, кладём
			# разводку один раз и только потом захватываем базу — иначе
			# freeze ловил случайный кадр (кадр 0: руки перекрещены).
			if _anim and _anim.has_animation(pose_anim):
				_anim.play(pose_anim)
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
	# Импортированные клипы GLB не зациклены: после одного прохода (0.8 с)
	# анимация останавливается и герой замирает. Запускаем заново — сцена
	# всегда в «живом» беге, как в игре.
	if _anim != null and not _anim.is_playing() and _anim.has_animation(pose_anim):
		_anim.play(pose_anim)
	_apply_spread()
	_update_sockets()

func _delta_l() -> Basis:
	var p := Basis.from_euler(Vector3(deg_to_rad(aim_pitch), 0, 0))
	return p * Basis.from_euler(Vector3(0, 0, -deg_to_rad(aim_spread)))

func _delta_r() -> Basis:
	var p := Basis.from_euler(Vector3(deg_to_rad(aim_pitch), 0, 0))
	return p * Basis.from_euler(Vector3(0, 0, deg_to_rad(aim_spread)))

## База на момент заморозки: текущая поза минус текущая дельта разводки.
func _capture_frozen_base() -> void:
	if _skel == null or _arm_l < 0 or _arm_r < 0:
		return
	_frozen_l = _delta_l().inverse() * _skel.get_bone_pose(_arm_l).basis
	_frozen_r = _delta_r().inverse() * _skel.get_bone_pose(_arm_r).basis

## В заморозке анимация не перезаписывает позу, поэтому выставляем
## разводку абсолютно: дельта поверх захваченной базы (накопления нет).
func _apply_spread_frozen() -> void:
	if _skel == null or _arm_l < 0 or _arm_r < 0:
		return
	var pose_l := _skel.get_bone_pose(_arm_l)
	pose_l.basis = _delta_l() * _frozen_l
	_skel.set_bone_pose(_arm_l, pose_l)
	var pose_r := _skel.get_bone_pose(_arm_r)
	pose_r.basis = _delta_r() * _frozen_r
	_skel.set_bone_pose(_arm_r, pose_r)

## Разводка рук: дельта поворота поверх текущей (анимационной) позы.
## Живая анимация каждый кадр перезаписывает позу ключами, поэтому
## накопления нет — как у SkeletonModifier3D в игре. Если анимация
## остановлена вручную — не трогаем позу (иначе дельта накопилась бы).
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
		_anim = _find_anim(get_node_or_null("Hero"))
	# Живое зацикленное воспроизведение — поза костей обновляется ключами
	# каждый кадр, а разводка добавляется поверх (как в игре).
	if _anim != null and _anim.has_animation(pose_anim):
		_anim.play(pose_anim)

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
