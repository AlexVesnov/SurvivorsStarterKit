extends SceneTree
# Покадровый учёт пелей мясорубки: спавн (позиция/скорость), исчезновение
# (возраст в кадрах). Отвечает на вопрос: сколько дробин рождается за залп
# и когда умирают. Враг — enemy_warrior (ближний, не убегает).

func _initialize() -> void:
	call_deferred("run")

func close_start_weapon_view(n: Node) -> void:
	var s = n.get_script()
	if s != null and String(s.resource_path).ends_with("StartWeaponView.cs"):
		n.queue_free(); return
	for c in n.get_children():
		close_start_weapon_view(c)

var _known := {}   # id -> [pos, tick]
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
	print("SG2: equipped")
	var e = load("res://Prefabs/Enemies/enemy_warrior.tscn").instantiate()
	root.add_child(e)
	e.global_position = player.global_position + Vector3(5, 0, 0)
	print("SG2: warrior hp=", e.get("Lifepoints"))

	var seen_now := {}
	for _i in 600:
		await process_frame
		_tick += 1
		seen_now.clear()
		var cs := current_scene
		if cs == null:
			continue
		for c in cs.get_children():
			if c is RigidBody3D and String(c.name).begins_with("Bullet"):
				var id := c.get_instance_id()
				seen_now[id] = true
				if not _known.has(id):
					_known[id] = [_tick, c.global_position, c.linear_velocity.length()]
					print("SG2: SPAWN t=", _tick, " id=", id,
						" pos=", c.global_position,
						" v=", "%.1f" % c.linear_velocity.length(),
						" vis=", c.visible, " frozen=", c.freeze)
		for id in _known.keys():
			if not seen_now.has(id):
				print("SG2: GONE t=", _tick, " id=", id, " age_frames=", _tick - _known[id][0])
				_known.erase(id)
		if _tick % 60 == 0 and is_instance_valid(e):
			print("SG2: t=", _tick, " warrior hp=", e.get("Lifepoints"),
				" dist=", "%.1f" % e.global_position.distance_to(player.global_position))
	print("SG2: END")
	quit()
