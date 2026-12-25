extends SceneTree
## Минимальная диагностика визуала Рикошета без player.tscn
## (полный игрок вне игровой сцены зависает — здесь только то, что тестируем).
## Запуск: godot --headless -s Tools/diag_ricochet_visual.gd
## 1) AABB визуала: origin FBX относительно ступней (утопленность).
## 2) RicochetAnimationController: плееры играют, кости едут (не Т-поза).

func _initialize() -> void:
	call_deferred("_run")

func _find_skel(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skel(c)
		if s:
			return s
	return null

var _gbox: AABB

func _gaccum(n: Node) -> void:
	if n is MeshInstance3D and n.mesh:
		var lb: AABB = n.get_aabb()
		var gt: Transform3D = n.global_transform
		for corner in [lb.position, lb.end,
				Vector3(lb.position.x, lb.position.y, lb.end.z),
				Vector3(lb.position.x, lb.end.y, lb.position.z),
				Vector3(lb.position.x, lb.end.y, lb.end.z),
				Vector3(lb.end.x, lb.position.y, lb.position.z),
				Vector3(lb.end.x, lb.position.y, lb.end.z),
				Vector3(lb.end.x, lb.end.y, lb.position.z)]:
			var g: Vector3 = gt * corner
			if _gbox.size == Vector3.ZERO:
				_gbox = AABB(g, Vector3.ZERO)
			else:
				_gbox = _gbox.merge(AABB(g, Vector3.ZERO))
	for c in n.get_children():
		_gaccum(c)

func _run() -> void:
	var body := CharacterBody3D.new()
	root.add_child(body)

	var ps: PackedScene = load("res://Objects/Models/Heroes/Ricochet/ricochet_Idle.fbx")
	if ps == null:
		print("FAIL: FBX не грузится"); quit(1); return
	var visual := ps.instantiate()
	visual.name = "Visual"
	visual.scale = Vector3(3, 3, 3)
	body.add_child(visual)

	# AABB ДО контроллера (bind-поза, без анимации).
	await process_frame
	_gbox = AABB()
	_gaccum(visual)
	print("AABB bind-поза: min.y=", _gbox.position.y, " max.y=", _gbox.end.y, " size=", _gbox.size)

	# Контроллер — как в игре: ребёнок Visual, родитель CharacterBody3D.
	var script: Script = load("res://Scripts/Players/RicochetAnimationController.cs")
	var ctrl := Node3D.new()
	ctrl.name = "RicAnim"
	ctrl.set_script(script)
	visual.add_child(ctrl)
	await process_frame
	await physics_frame

	var lower: AnimationPlayer = ctrl.get_node_or_null("RicLower")
	print("RicLower: ", lower != null, " playing=", lower.is_playing() if lower else "-",
		" cur=", lower.current_animation if lower and lower.is_playing() else "-")
	if lower:
		print("клипы: ", lower.get_animation_list())

	var sk := _find_skel(visual)
	if sk and lower:
		var foot := sk.find_bone("mixamorig_RightFoot")
		var hand := sk.find_bone("mixamorig_RightHand")
		var t1 := lower.current_animation_position
		var f1 := (sk.global_transform * sk.get_bone_global_pose(foot)).origin
		var h1 := (sk.global_transform * sk.get_bone_global_pose(hand)).origin
		for i in 20:
			await physics_frame
		var t2 := lower.current_animation_position
		var f2 := (sk.global_transform * sk.get_bone_global_pose(foot)).origin
		var h2 := (sk.global_transform * sk.get_bone_global_pose(hand)).origin
		print("позиция клипа: ", t1, " -> ", t2)
		print("глоб. Foot: ", f1, " -> ", f2, " dist=", f1.distance_to(f2))
		print("глоб. Hand dist=", h1.distance_to(h2))
		print("min.y по костям (ступня): foot.y=", f2.y, " toe=",
			(sk.global_transform * sk.get_bone_global_pose(sk.find_bone("mixamorig_RightToeBase"))).origin.y)
		print("playing после кадров: ", lower.is_playing(),
			" cur=", lower.current_animation if lower.is_playing() else "-")
	# AABB с анимицией.
	_gbox = AABB()
	_gaccum(visual)
	print("AABB с анимацией: min.y=", _gbox.position.y, " max.y=", _gbox.end.y)
	quit(0)
