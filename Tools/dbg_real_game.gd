extends SceneTree
## Реальный игровой контекст: main_scene + выдача грома/мясорубки как в магазине.
## Дамп: для каждой модели оружия — имя сокет-кости, глобальные позиции модели
## и обеих кистей (читаем в физ-тике и после idle-кадра), эйлеры предплечий.

var _player: Node
var _pending := true

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var main: PackedScene = load("res://Scenes/main_scene.tscn")
	if main == null:
		print("NO MAIN SCENE")
		quit(1)
		return
	var sc: Node = main.instantiate()
	root.add_child(sc)
	# найти игрока после стабилизации
	for k in 60:
		await process_frame
	_player = _find_player(root)
	if _player == null:
		print("NO PLAYER")
		quit(1)
		return
	print("PLAYER ", _player.get_path())
	# выдача оружия как в магазине
	for path in ["res://Resources/Weapons/grom.tres", "res://Resources/Weapons/myasorubka.tres"]:
		var cfg: Resource = load(path)
		var w: Node = load(cfg.WeaponScenePath).instantiate()
		w.Config = cfg
		_player.add_child(w)
	# дать поиграть: враги спавнятся, AimArms целится
	for k in 180:
		await process_frame
	_dump_tree(_player, 0)
	# замер после серии idle-кадров (анимация+модификатор применились)
	await _dump_idle()
	quit(0)

func _dump_tree(n: Node, depth: int) -> void:
	if depth > 3:
		return
	print("  ".repeat(depth), n.name, " <", n.get_class(), ">")
	for c in n.get_children():
		_dump_tree(c, depth + 1)

func _find_player(n: Node) -> Node:
	if n.get_script() != null and n is CharacterBody3D:
		return n
	for c in n.get_children():
		var r := _find_player(c)
		if r:
			return r
	return null

func _find_skel(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skel(c)
		if s:
			return s
	return null

func _dump_idle() -> void:
	# читаем после idle-кадра (модификатор/анимация уже применились)
	await process_frame
	var skel := _find_skel(_player.get_node("Visual"))
	if skel == null:
		print("NO SKEL")
		return
	var wl := skel.find_bone("mixamorig_LeftHand")
	var wr := skel.find_bone("mixamorig_RightHand")
	var gwl: Vector3 = skel.global_transform * skel.get_bone_global_pose(wl).origin
	var gwr: Vector3 = skel.global_transform * skel.get_bone_global_pose(wr).origin
	print("WRIST L ", gwl, "  R ", gwr)
	# все ноды моделей оружия
	_walk(_player, skel, gwl, gwr)

func _walk(n: Node, skel: Skeleton3D, gwl: Vector3, gwr: Vector3) -> void:
	if n is Node3D and (n.name.begins_with("wpn_") or n.name.begins_with("BackMount")):
		var d: float = min(n.global_position.distance_to(gwl), n.global_position.distance_to(gwr))
		print("MODEL ", n.name, " parent=", n.get_parent().name,
			" global=", n.global_position, " dist_to_nearest_wrist=%.3f" % d)
	for c in n.get_children():
		_walk(c, skel, gwl, gwr)
