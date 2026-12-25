extends SceneTree
## Сравнение высоты героей по кости Head (скелетный мир, масштаб 3).
## AABB меша для скинов непоказателен (кости несут масштаб).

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

func _find_anim(n: Node) -> AnimationPlayer:
	if n is AnimationPlayer:
		return n
	for c in n.get_children():
		var s := _find_anim(c)
		if s:
			return s
	return null

func _run() -> void:
	for item in [
		["res://Objects/Models/Heroes/OneManArmy/oma_hero.glb", "OMA", "mixamorig_Head"],
		["res://Objects/Models/Heroes/Ricochet/ricochet_Idle.fbx", "Ricochet", "mixamorig_Head"],
	]:
		var ps: PackedScene = load(item[0])
		if ps == null:
			print(item[1], ": не загрузился")
			continue
		var inst := ps.instantiate()
		inst.scale = Vector3(3, 3, 3)
		root.add_child(inst)
		for k in 5:
			await process_frame
		var sk := _find_skel(inst)
		if sk == null:
			print(item[1], ": скелет не найден")
			inst.queue_free()
			continue
		# Играем idle, если клип есть — иначе сравниваем не то (рест-поза).
		var ap := _find_anim(inst)
		if ap:
			var played := false
			for a in ap.get_animation_list():
				if str(a).to_lower().contains("idle"):
					ap.play(a)
					played = true
					break
			if not played and not ap.get_animation_list().is_empty():
				ap.play(ap.get_animation_list()[0])
			for k in 5:
				await process_frame
		var idx := sk.find_bone(item[2])
		if idx < 0:
			idx = sk.find_bone("Head")
		var gp: Vector3 = (sk.global_transform * sk.get_bone_global_pose(idx)).origin
		print(item[1], " Head world y=", gp.y)
		inst.queue_free()
	quit(0)
