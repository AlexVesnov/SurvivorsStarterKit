extends SceneTree
## Стабилен ли глобальный масштаб кости запястья во время бега?
## Если плавает или неравномерный — ScaleComp «один раз» ломает позицию/размер.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var player: Node = load("res://Prefabs/player.tscn").instantiate()
	player.get_node("Visual").set("MoveThresholdMps", -1.0)
	root.add_child(player)
	var floor_body := StaticBody3D.new()
	var floor_col := CollisionShape3D.new()
	var floor_shape := BoxShape3D.new()
	floor_shape.size = Vector3(60, 1, 60)
	floor_col.shape = floor_shape
	floor_col.position = Vector3(0, -0.5, 0)
	floor_body.add_child(floor_col)
	root.add_child(floor_body)
	var skel: Skeleton3D
	for k in 30:
		await process_frame
	skel = _find_skel(player.get_node("Visual"))
	var att := BoneAttachment3D.new()
	att.bone_name = "mixamorig_LeftHand"
	att.override_pose = false
	skel.add_child(att)
	for k in 12:
		await process_frame
		var s: Vector3 = att.global_transform.basis.get_scale()
		print("frame ", k, " scale ", s, " det ", att.global_transform.basis.determinant())
	quit(0)

func _find_skel(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skel(c)
		if s:
			return s
	return null
