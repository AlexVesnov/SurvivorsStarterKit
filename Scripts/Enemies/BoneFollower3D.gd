@tool
extends Node3D
## Крепление предмета к кости скелета (пайплайн 22.10: оружие врагов —
## отдельные модели, Tripo гнёт запечённое оружие при анимации).
## Ищет Skeleton3D в поддереве родителя и каждый кадр копирует
## глобальную позу кости. Предмет — дочерняя нода (_prop_path) с
## калибровочным трансформом; масштаб предмета выставляется из глобального
## скейла скелета, чтобы не зависеть от цепочки импортных масштабов.
## @tool: чтобы предмет показывался в руке и в редакторе (иначе scale 100
## калибровки рисует его гигантским — фолловер вне игры не работал).

# NB: редактор санитизирует имена костей при импорте — двоеточие
# «mixamorig:RightHand» становится «mixamorig_RightHand». Дефолт — уже
# санитизированное имя (проверено в игре 22.10).
@export var bone_name: StringName = &"mixamorig_RightHand"
@export var prop_path: NodePath = ^"Pistol"

var _skel: Skeleton3D
var _prop: Node3D
var _bone_idx := -1


func _ready() -> void:
	add_to_group("bone_follower")
	_skel = _find_skel(get_parent())
	_prop = get_node_or_null(prop_path) as Node3D
	if _skel == null:
		push_warning("BoneFollower3D: Skeleton3D не найден под %s" % get_parent().get_path())
		return
	_bone_idx = _find_bone()
	if _bone_idx == -1:
		var names: Array[String] = []
		for i in _skel.get_bone_count():
			names.append(_skel.get_bone_name(i))
		push_warning("BoneFollower3D: кость '%s' не найдена. Кости скелета: %s"
			% [bone_name, ", ".join(names)])
		return
	# Масштаб предмета НЕ трогаем: он зашит в калибровочный трансформ
	# (prefab enemy_gunner: scale 100 = компенсация импортного 0.01 скелета).
	# Автоподгонка здесь перезаписала бы ручную калибровку хвата (22.10).


func _find_bone() -> int:
	var idx := _skel.find_bone(bone_name)
	if idx != -1:
		return idx
	# Запасные варианты имени: без двоеточия, затем по вхождению —
	# редактор может санитизировать импортные имена костей.
	# «:» может стать «_» (или исчезнуть) — пробуем все варианты.
	for alt in [String(bone_name).replace(":", "_"), String(bone_name).replace(":", "")]:
		idx = _skel.find_bone(alt)
		if idx != -1:
			return idx
		for i in _skel.get_bone_count():
			if String(_skel.get_bone_name(i)).contains(alt):
				return i
	return -1


func _find_skel(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var r: Skeleton3D = _find_skel(c)
		if r != null:
			return r
	return null


func _process(_delta: float) -> void:
	if _skel == null or _bone_idx == -1:
		return
	global_transform = _skel.global_transform * _skel.get_bone_global_pose(_bone_idx)


## Смерть носителя (решение владельца 28.10): предмет отрывается от кости
## и падает на арену отдельно от тела — дуга вверх-вниз, лёгкий кувырок,
## затем исчезновение. Щит Тарана так падает рядом с телом.
func detach_and_drop() -> void:
	if Engine.is_editor_hint() or _prop == null or not _prop.is_inside_tree():
		return
	set_process(false)
	var prop := _prop
	_prop = null
	var world := prop.global_transform
	var scene := get_tree().current_scene
	if scene == null:
		scene = get_tree().root
	remove_child(prop)
	scene.add_child(prop)
	prop.global_transform = world
	# Дуга: короткий подброс вверх, затем падение на «пол» (y ~0.05).
	# Твины привязаны к предмету: носитель умирает и исчезает раньше,
	# чем падение заканчивается.
	var peak := world.origin + Vector3(0.0, 0.35, 0.0)
	var land := Vector3(world.origin.x + randf_range(-0.35, 0.35), 0.05,
		world.origin.z + randf_range(-0.35, 0.35))
	var fall := prop.create_tween()
	fall.tween_property(prop, "position", peak, 0.18).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	fall.tween_property(prop, "position", land, 0.42).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EaseType.EASE_IN)
	var spin := prop.create_tween().set_parallel(true)
	spin.tween_property(prop, "rotation:x", prop.rotation.x + randf_range(-1.2, 1.2), 0.6)
	spin.tween_property(prop, "rotation:z", prop.rotation.z + randf_range(-1.2, 1.2), 0.6)
	fall.tween_interval(2.2)
	fall.tween_callback(prop.queue_free)
