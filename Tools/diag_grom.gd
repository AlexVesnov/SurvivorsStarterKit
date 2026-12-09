extends SceneTree
# Финальный контроль фикса прицела: воин спавнится и регистрируется
# через GameManager.AdoptEnemy (как живой враг игры — его видит FindTarget).
# Для каждой пули: мин. 3D-дистанция до центра хитбокса за жизнь + факт
# падения HP. После фикса LeadPosition почти все пули должны давать hits.

func _initialize() -> void:
	call_deferred("run")

func close_start_weapon_view(n: Node) -> void:
	var s = n.get_script()
	if s != null and String(s.resource_path).ends_with("StartWeaponView.cs"):
		n.queue_free(); return
	for c in n.get_children():
		close_start_weapon_view(c)

var _tick := 0
var _known := {}
var _enemy = null

func run() -> void:
	var scene = load("res://Scenes/main_scene.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	for i in 90:
		await physics_frame
	var gm = root.get_node_or_null("GameManager")
	paused = false
	close_start_weapon_view(root)
	await physics_frame
	paused = false
	var player = gm.get("Player")
	player.set("Invulnerable", true)
	await physics_frame

	var hits := 0
	var zero := 0
	var far := 0
	var totalHp := 0

	for _i in 3600:
		await physics_frame
		_tick += 1
		if _enemy == null or not is_instance_valid(_enemy) or _enemy.get("IsDead"):
			# спавнер игры сам наспавнит орду; наш воин поверх
			if _enemy == null or not is_instance_valid(_enemy):
				_enemy = load("res://Prefabs/Enemies/enemy_warrior.tscn").instantiate()
				root.add_child(_enemy)
				_enemy.global_position = player.global_position + Vector3(6, 0, 0)
				gm.call("AdoptEnemy", _enemy)
				print("DG: adopted warrior")
		var e: Node3D = _enemy
		if not is_instance_valid(e):
			continue

		var seen := {}
		var cs := current_scene
		if cs != null:
			for c in cs.get_children():
				if c is RigidBody3D and String(c.name).begins_with("Bullet"):
					var id := c.get_instance_id()
					seen[id] = true
					if not _known.has(id):
						_known[id] = {"min": 999.0, "hp": e.get("Lifepoints")}
					var center: Vector3 = e.global_position + Vector3(0, 0.75, 0)
					var d: float = c.global_position.distance_to(center)
					var rec: Dictionary = _known[id]
					if d < rec["min"]: rec["min"] = d
		for id in _known.keys():
			if not seen.has(id):
				var rec: Dictionary = _known[id]
				var dropped: bool = e.get("Lifepoints") < rec["hp"] or e.get("IsDead")
				var minD: float = rec["min"]
				if dropped:
					hits += 1
					totalHp += int(rec["hp"]) - int(e.get("Lifepoints"))
				elif minD < 0.97:
					zero += 1
					print("DG: ZERO-HIT minD=", "%.2f" % minD)
				else:
					far += 1
				_known.erase(id)
	print("DG: END hits=", hits, " zeroHit=", zero, " far(>0.97m)=", far)
	quit()
