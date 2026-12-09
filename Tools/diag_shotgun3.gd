extends SceneTree
# Один залп мясорубки под микроскопом: покадрово позиции всех Bullet,
# позиция игрока и мишени. Окно лога: 200..280 процессных кадров.

func _initialize() -> void:
	call_deferred("run")

func close_start_weapon_view(n: Node) -> void:
	var s = n.get_script()
	if s != null and String(s.resource_path).ends_with("StartWeaponView.cs"):
		n.queue_free(); return
	for c in n.get_children():
		close_start_weapon_view(c)

var _tick := 0

func run() -> void:
	var scene = load("res://Scenes/main_scene.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	for i in 90:
		await process_frame
	var gm = root.get_node_or_null("GameManager")
	paused = false
	close_start_weapon_view(root)
	await process_frame
	paused = false
	var player = gm.get("Player")
	for c in player.get_children():
		if c.get_script() != null and String(c.get_script().resource_path).find("Weapons/") >= 0:
			c.queue_free()
	await process_frame
	var w = load("res://Prefabs/Powerups/myasorubka.tscn").instantiate()
	w.name = "Myasorubka"
	player.add_child(w)
	print("SG3: equipped; player at ", player.global_position)
	var e = load("res://Prefabs/Enemies/enemy_warrior.tscn").instantiate()
	root.add_child(e)
	e.global_position = player.global_position + Vector3(5, 0, 0)
	print("SG3: target at ", e.global_position)

	for _i in 400:
		await process_frame
		_tick += 1
		if _tick < 200 or _tick > 280:
			continue
		var cs := current_scene
		if cs == null:
			continue
		var parts := []
		for c in cs.get_children():
			if c is RigidBody3D and String(c.name).begins_with("Bullet"):
				parts.append("%d:(%.1f,%.1f,%.1f)v%.0f%s" % [
					c.get_instance_id() % 100000,
					c.global_position.x, c.global_position.y, c.global_position.z,
					c.linear_velocity.length(),
					"F" if c.freeze else ""])
		print("SG3: t=", _tick, " n=", parts.size(), " | ", " ".join(parts))
	print("SG3: END player=", (gm.get("Player") as Node3D).global_position)
	quit()
