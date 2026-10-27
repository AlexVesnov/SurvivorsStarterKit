extends SceneTree

# Репро «бег назад выглядит застывшим» в РЕАЛЬНОЙ сцене (26.10).
# Запуск: Godot_console.exe --headless --path . -s Tools/diag_game_repro.gd
# ВАЖНО: НЕ переопределять _process в SceneTree-скрипте — это убивает
# обработку дерева и await process_frame зависает (бисект 26.10).
# Сценарий: главная сцена + пистолетчик рядом с героем.
# Фаза A (подход, герой далеко) -> Фаза B (герой на 5 м, отход ПОД
# ОБСТРЕЛОМ) -> Фаза C (герой на 10 м, полоса покоя). Лог каждые 0.1 с.

var player: Node3D
var enemy: Node3D
var ap: AnimationPlayer
var last_pos: Vector3
var prev_anim := ""
var restarts := {}

func _init() -> void:
	call_deferred("run")

func find_ap(n: Node) -> AnimationPlayer:
	if n is AnimationPlayer:
		return n
	for c in n.get_children():
		var r = find_ap(c)
		if r != null:
			return r
	return null

func close_start_weapon_view(n: Node) -> void:
	var script = n.get_script()
	if script != null and String(script.resource_path).ends_with("StartWeaponView.cs"):
		print("CLOSING START VIEW: ", n.get_path())
		n.queue_free()
		return
	for c in n.get_children():
		close_start_weapon_view(c)

func run() -> void:
	var scene = load("res://Scenes/main_scene.tscn").instantiate()
	root.add_child(scene)
	for i in 90:
		await process_frame
	var gm = root.get_node_or_null("GameManager")
	print("GM=", gm)
	if gm == null:
		quit()
		return
	player = gm.get("Player")
	print("PLAYER=", player)
	if player == null:
		print("NO PLAYER — тест бессмысленен")
		quit()
		return

	# Стартовый экран оружия стоит на паузе — снимаем и закрываем его,
	# иначе дерево заморожено (враги не двигаются, анимации не играют).
	paused = false
	close_start_weapon_view(root)
	# Герою нужно оружие, иначе он не стреляет и гипотезу «отход под
	# обстрелом» не проверить. Мимикрируем под Choose() StartWeaponView.
	var shop = gm.get("Shop")
	for cfg in shop.get("Catalog"):
		if cfg == null or cfg.get("Slot") != 0 or String(cfg.get("WeaponScenePath")) == "":
			continue
		var wscene = load(cfg.get("WeaponScenePath"))
		var weapon = wscene.instantiate()
		weapon.set("Config", cfg)
		player.add_child(weapon)
		print("WEAPON GIVEN: ", cfg.get("DisplayName"))
		break

	var ps = load("res://Prefabs/Enemies/enemy_gunner.tscn")
	enemy = ps.instantiate()
	scene.add_child(enemy)
	await process_frame
	ap = find_ap(enemy)
	enemy.global_position = player.global_position + Vector3(11.0, 0.0, 0.0)
	last_pos = enemy.global_position
	print("ENEMY=", enemy, " AP=", ap)

	var phase := 0
	var log_t := 0.0
	var total_frames := 22 * 60
	for f in total_frames:
		await physics_frame
		var t := float(f) / 60.0
		log_t += 1.0 / 60.0

		if phase == 0 and t > 7.0:
			phase = 1
			player.global_position = enemy.global_position + Vector3(5.0, 0.0, 0.0)
			print("=== PHASE B: retreat under fire (hero at 5m) ===")
		elif phase == 1 and t > 15.0:
			phase = 2
			player.global_position = enemy.global_position + Vector3(10.0, 0.0, 0.0)
			print("=== PHASE C: stand band (hero at 10m) ===")

		if log_t >= 0.1:
			log_t = 0.0
			log_tick(t, phase)

	print("=== RESTARTS: ", restarts, " ===")
	print("DIAG DONE")
	quit()

func log_tick(t: float, phase: int) -> void:
	if ap == null:
		return
	var anim: String = String(ap.current_animation)
	if anim != prev_anim:
		restarts[anim] = restarts.get(anim, 0) + 1
		prev_anim = anim
	var dist := (enemy.global_position - player.global_position).length()
	var moved := enemy.global_position - last_pos
	var spd := moved.length() / 0.1
	last_pos = enemy.global_position
	# Ориентация: куда смотрит +Z корня врага относительно героя
	var to_player := (player.global_position - enemy.global_position)
	to_player.y = 0.0
	to_player = to_player.normalized() if to_player.length() > 0.01 else Vector3.ZERO
	var basis_z := -enemy.global_transform.basis.z  # -Z = «взгляд» по конвенции Godot
	var facing := basis_z.dot(to_player)  # ~1 = лицом к герою, ~-1 = спиной
	# Локальная скорость (как её видит контроллер)
	var local := enemy.global_transform.basis.inverse() * (moved / 0.1)
	print("[%.1f] P%d anim=%-26s dist=%5.1f spd=%4.1f face=%5.2f local=(%5.2f %5.2f %5.2f)" % [t, phase, anim, dist, spd, facing, local.x, local.y, local.z])
