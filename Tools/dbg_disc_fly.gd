extends SceneTree
## Воспроизведение: chain_blades + враг — куда девается диск при залпе.
## Печатаем каждые 15 кадров: позицию disc_L/R, родителя, позицию снарядов.

func _find_skel(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skel(c)
		if s:
			return s
	return null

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
	# враг на расстоянии
	var enemy: Node = load("res://Prefabs/Enemies/enemy_gunner.tscn").instantiate()
	root.add_child(enemy)
	enemy.global_position = Vector3(6, 0, 0)
	# два chain_blades (L и R)
	var cfg = load("res://Resources/Weapons/chain_blades.tres")
	var w1: Node = load(cfg.WeaponScenePath).instantiate()
	w1.Config = cfg
	player.add_child(w1)
	var w: Node = load(cfg.WeaponScenePath).instantiate()
	w.Config = cfg
	player.add_child(w)
	for k in 200:
		await process_frame
		enemy.global_position = Vector3(6, 0, 0)  # держим на месте
		if k % 20 == 0:
			var info := ""
			for p in ["Visual/Armature/Skeleton3D/Socket_mixamorig_LeftShoulder/ScaleComp/wpn_chain_blades_L/disc_L",
					"Visual/Armature/Skeleton3D/Socket_mixamorig_RightShoulder/ScaleComp/wpn_chain_blades_R/disc_R"]:
				var n := player.get_node_or_null(p)
				if n:
					info += str(" [", n.name, " parent=", n.get_parent().name,
						" gpos=", (n as Node3D).global_position, "]")
			# любые свободные диски в сцене
			for c in root.get_children():
				if c.name.begins_with("disc_"):
					info += str(" FREE:", c.name, " gpos=", (c as Node3D).global_position)
			print("frame ", k, info)
	quit(0)
