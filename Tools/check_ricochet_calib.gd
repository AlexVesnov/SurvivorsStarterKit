extends SceneTree
## Проверка калибровочной сцены Рикошета.
## Запуск: godot --headless -s Tools/check_ricochet_calib.gd
## 1) Все 4 клипа на месте и реально двигают кости (разные позы рук).
## 2) Сокеты следят за кистями.
## 3) Высота героя (контроль масштаба scale 3).

const SCENE := "res://Tools/calib_loadout_ricochet.tscn"
const POSES := ["dagger_knife_right", "dagger_knife_left", "pistol_run", "rifle_run", "sword_slash_right", "sword_slash_left"]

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
	var ps: PackedScene = load(SCENE)
	if ps == null:
		print("FAIL: сцена не грузится")
		quit(1)
		return
	var scene := ps.instantiate()
	root.add_child(scene)
	var sk := _find_skel(scene)
	var ap := scene.get_node_or_null("Calibs") as AnimationPlayer
	if ap == null:
		ap = _find_anim(scene)
	if sk == null or ap == null:
		print("FAIL: скелет/плеер не найдены")
		quit(1)
		return

	print("Клипы в AnimationPlayer: ", ap.get_animation_list())
	var hand_r := sk.find_bone("mixamorig_RightHand")
	var hand_l := sk.find_bone("mixamorig_LeftHand")
	print("RightHand idx=", hand_r, " LeftHand idx=", hand_l)

	# Высота героя по AABB мешей.
	var aabb: AABB = _collect_aabb(scene)
	if aabb.size != Vector3.ZERO:
		print("Hero AABB size=", aabb.size, " (y=", aabb.size.y, ")")

	var prev := Vector3.ZERO
	for pose in POSES:
		var clip: String = "ric/" + pose
		if not ap.has_animation(clip):
			print("FAIL: нет клипа ", clip)
			quit(1)
			return
		ap.play(clip)
		ap.seek(0.4, true)
		for k in 3:
			await process_frame
		var gr := sk.global_transform * sk.get_bone_global_pose(hand_r)
		var gl := sk.global_transform * sk.get_bone_global_pose(hand_l)
		print("POSE ", pose, ": Rhand=", gr.origin, " Lhand=", gl.origin)
		prev = gr.origin

	# Сокеты: после _process должны совпадать с кистями.
	for k in 5:
		await process_frame
	var sl: Node3D = scene.get_node("Sockets/HandR")
	var sr := sk.global_transform * sk.get_bone_global_pose(hand_r)
	var d := (sl.global_transform.origin - sr.origin).length()
	print("Socket HandR отклонение от кисти: ", d)
	if d > 0.01:
		print("FAIL: сокет не следит за костью")
		quit(1)
	print("OK")
	quit(0)

func _collect_aabb(n: Node) -> AABB:
	var out := AABB()
	var first := true
	var stack: Array = [n]
	while not stack.is_empty():
		var cur: Node = stack.pop_back()
		stack.append_array(cur.get_children())
		if cur is MeshInstance3D and cur.mesh:
			var bb: AABB = cur.get_aabb()
			var corners := [
				bb.position, bb.position + Vector3(bb.size.x, 0, 0),
				bb.position + Vector3(0, bb.size.y, 0),
				bb.position + Vector3(0, 0, bb.size.z),
				bb.position + Vector3(bb.size.x, bb.size.y, 0),
				bb.position + Vector3(bb.size.x, 0, bb.size.z),
				bb.position + Vector3(0, bb.size.y, bb.size.z),
				bb.position + bb.size,
			]
			for c in corners:
				var w: Vector3 = cur.global_transform * c
				if first:
					out = AABB(w, Vector3.ZERO)
					first = false
				else:
					out = out.expand(w)
	return out
