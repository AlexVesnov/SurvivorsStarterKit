extends SceneTree
# Наблюдение за естественным спавном: кто жив под MainScene, их IsDead/HP,
# кого NearestEnemy считает ближайшим к игроку. Ищем "зомби": IsDead=true,
# но враг ходит и дерётся.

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
		await physics_frame
	var gm = root.get_node_or_null("GameManager")
	paused = false
	close_start_weapon_view(root)
	await physics_frame
	paused = false
	var player = gm.get("Player")
	player.set("Invulnerable", true)
	var main = root.get_node("MainScene")

	for _i in 5400:
		await physics_frame
		_tick += 1
		if _tick % 60 != 0:
			continue
		var nearest = gm.call("NearestEnemy", player.global_position)
		var nName: String = "<null>" if nearest == null else String(nearest.name)
		var parts := []
		for n in main.get_children():
			if n is CharacterBody3D and n.get_script() != null \
					and String(n.get_script().resource_path).ends_with("Enemy.cs"):
				var d: float = n.global_position.distance_to(player.global_position)
				parts.append("%s dead=%s hp=%s d=%.1f v=%.1f" % [
					n.name, str(n.get("IsDead")), str(n.get("Lifepoints")),
					d, n.velocity.length()])
		print("DW: t=", _tick, " nearest=", nName, " | ", " ; ".join(parts))
	quit()
