extends SceneTree
## Диагностика: есть ли треки анимации для предплечий и накапливается
## ли поворот в игровом модификаторе.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var packed: PackedScene = load("res://Prefabs/player.tscn")
	var player := packed.instantiate()
	root.add_child(player)

	# пол
	var floor_body := StaticBody3D.new()
	var floor_col := CollisionShape3D.new()
	var floor_shape := BoxShape3D.new()
	floor_shape.size = Vector3(60, 1, 60)
	floor_col.shape = floor_shape
	floor_col.position = Vector3(0, -0.5, 0)
	floor_body.add_child(floor_col)
	root.add_child(floor_body)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -30, 0)
	root.add_child(sun)

	var visual = player.get_node("Visual")
	var skel: Skeleton3D = null
	var ap: AnimationPlayer = null
	var stack: Array = [visual]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		if n is Skeleton3D and skel == null:
			skel = n
		if n is AnimationPlayer and ap == null:
			ap = n
		for c in n.get_children():
			stack.append(c)
	print("DIAG skel=", skel != null, " anim=", ap != null)

	if ap:
		var anim = ap.get_animation("run_fwd")
		if anim:
			var arm_tracks := 0
			for i in anim.get_track_count():
				var path := str(anim.track_get_path(i))
				if path.contains("LeftArm") or path.contains("RightArm"):
					arm_tracks += 1
					if arm_tracks <= 4:
						print("DIAG track: ", path, " type=", anim.track_get_type(i))
			print("DIAG arm tracks in run_fwd: ", arm_tracks, "/", anim.get_track_count())

	if skel:
		var idx = skel.find_bone("mixamorig_LeftArm")
		for k in 5:
			await physics_frame
		var prev: Basis = skel.get_bone_pose(idx).basis
		for s in 6:
			for k in 30:
				await physics_frame
			var now: Basis = skel.get_bone_pose(idx).basis
			var delta := now * prev.inverse()
			var e := delta.get_euler()
			print("STEP ", s, " delta euler deg=", Vector3(rad_to_deg(e.x), rad_to_deg(e.y), rad_to_deg(e.z)).round())
			prev = now
	quit(0)
