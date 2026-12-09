extends SceneTree
# Стенд «Мясорубка не наносит урон»: игроку выдаётся myasorubka,
# перед ним спавнится враг, 10 с логируются Lifepoints врага и
# ближайшее сближение каждой пули с врагом. Если пули долетают
# (closest < 0.6) а HP не падает — сломана регистрация попаданий.

func _initialize() -> void:
	call_deferred("run")

func close_start_weapon_view(n: Node) -> void:
	var s = n.get_script()
	if s != null and String(s.resource_path).ends_with("StartWeaponView.cs"):
		n.queue_free(); return
	for c in n.get_children():
		close_start_weapon_view(c)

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
	if player == null:
		print("SHOTGUN: FAIL no player")
		quit(); return

	# Снять текущее автооружие, выдать мясорубку (как EquipStartWeapon).
	for c in player.get_children():
		if c.get_script() != null and String(c.get_script().resource_path).find("Weapons/") >= 0:
			c.queue_free()
	await process_frame
	var w = load("res://Prefabs/Powerups/myasorubka.tscn").instantiate()
	w.name = "Myasorubka"
	player.add_child(w)
	print("SHOTGUN: equipped Myasorubka")

	# Враг-мишень на 6 м впереди (по +X от игрока).
	var e = load("res://Prefabs/Enemies/enemy_melee.tscn")
	if e == null:
		e = load("res://Prefabs/Enemies/enemy_gunner.tscn")
	var enemy = e.instantiate()
	root.add_child(enemy)
	enemy.global_position = player.global_position + Vector3(6, 0, 0)
	print("SHOTGUN: target ", enemy.name, " hp=", enemy.get("Lifepoints"))

	var best := 999.0
	var pellets := 0
	var min_seen := 999.0
	for i in 900: # ~15 с
		await physics_frame
		if not is_instance_valid(enemy):
			print("SHOTGUN: target DIED at tick ", i)
			break
		var hp = enemy.get("Lifepoints")
		var ep: Vector3 = enemy.global_position
		var d := ep.distance_to(player.global_position)
		if d < best:
			best = d
		# ближайшее сближение пуль
		for c in (current_scene.get_children() if current_scene else []):
			if c is RigidBody3D and String(c.name).begins_with("Bullet"):
				pellets += 1
				var dd: float = c.global_position.distance_to(ep)
				if dd < min_seen:
					min_seen = dd
		if i % 60 == 0:
			print("SHOTGUN: t=", i, " hp=", hp, " dist=", "%.2f" % d,
				" closest_pellet=", "%.2f" % min_seen)
	print("SHOTGUN: RESULT min_dist_target=", "%.2f" % best,
		" closest_pellet_ever=", "%.2f" % min_seen,
		" pellet_ticks=", pellets)
	quit()
