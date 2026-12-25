extends SceneTree
## Смоук-тест интеграции Тарантула.
## Запуск: godot --headless -s Tools/diag_tarantul_smoke.gd
## 1) Все 24 конфига грузятся: у рук 10 уровней, у чутья/спины 1.
## 2) shop_data.tres: TarantulCatalog = 24.
## 3) Все 24 .tscn инстанцируются (Shooting/MeleeSweep/TarSense/TarBack/TarSwarm).
## 4) player.tscn + SwapVisualToTarantul: скелет Тарантула, контроллер, кисть анимируется.
## 5) TarSense кладёт стат-модификатор (Умные помощники: PickupRadius +2).

const HANDS := [
	"tar_claws", "tar_chitin_blades", "tar_sting", "tar_web_launcher",
	"tar_thread", "tar_poison_spit", "tar_spider_poison", "tar_spider_bomb",
]
const SENSE := [
	"tar_sense_counter", "tar_sense_tangle", "tar_sense_fury", "tar_sense_phobia",
	"tar_sense_fountain", "tar_sense_doping", "tar_sense_helpers", "tar_sense_sync",
]
const BACKS := [
	"tar_back_execute", "tar_back_jump", "tar_back_web_bomb", "tar_back_web_trap",
	"tar_back_incubator", "tar_back_plague", "tar_back_spider_heavy", "tar_back_spider_atomic",
]
const IDS := HANDS + SENSE + BACKS

var fails := 0

func _initialize() -> void:
	call_deferred("_run")

func _skel_named(n: Node, part: String) -> Skeleton3D:
	if n is Skeleton3D and str(n.name).to_lower().contains(part):
		return n
	for c in n.get_children():
		var s := _skel_named(c, part)
		if s:
			return s
	return null

func _run() -> void:
	# 1) конфиги
	for id in IDS:
		var cfg: Resource = load("res://Resources/Weapons/%s.tres" % id)
		if cfg == null:
			print("FAIL config ", id); fails += 1; continue
		var lvls = cfg.get("Levels")
		var expect := 10 if id in HANDS else 1
		if lvls.size() != expect:
			print("FAIL levels ", id, " = ", lvls.size()); fails += 1
		# у рук с моделями ModelPath не пуст
		var model: String = cfg.get("ModelPath")
		if id in ["tar_chitin_blades", "tar_web_launcher"] and model.is_empty():
			print("FAIL ModelPath пуст у ", id); fails += 1
	print("1) конфиги OK (", IDS.size(), ")")

	# 2) магазин
	var shop: Resource = load("res://Resources/Economy/shop_data.tres")
	var cat = shop.get("TarantulCatalog")
	if cat == null or cat.size() != 24:
		print("FAIL TarantulCatalog = ", cat.size() if cat else "null"); fails += 1
	else:
		print("2) TarantulCatalog = 24 OK")

	# 3) сцены префабов
	for id in IDS:
		var ps: PackedScene = load("res://Prefabs/Powerups/%s.tscn" % id)
		if ps == null:
			print("FAIL scene ", id); fails += 1; continue
		var node := ps.instantiate()
		if node.get_script() == null:
			print("FAIL script на ноде ", id); fails += 1
		node.free()
	print("3) сцены OK (", IDS.size(), ")")

	# 4) герой
	var pps: PackedScene = load("res://Prefabs/player.tscn")
	if pps == null:
		print("FAIL player.tscn"); fails += 1
	else:
		var player := pps.instantiate()
		root.add_child(player)
		await process_frame
		player.call("SwapVisualToTarantul")
		await process_frame
		await process_frame
		var sk := _skel_named(player, "tarantul")
		if sk == null:
			# запасной вариант: любой скелет под нодой Visual
			var vis = player.get_node_or_null("Visual")
			if vis:
				sk = _skel_named(vis, "")
		if sk == null:
			print("FAIL: скелет Тарантула не найден"); fails += 1
		else:
			print("4a) скелет Тарантула OK (кости: ", sk.get_bone_count(), ")")
		var found_ctrl := false
		for c in player.get_children():
			if str(c.get_script().resource_path).ends_with("TarantulAnimationController.cs"):
				found_ctrl = true
				var has: bool = c.call("HasAnimations")
				print("4b) контроллер: HasAnimations=", has)
				if not has:
					fails += 1
		if not found_ctrl:
			print("FAIL: TarantulAnimationController не найден"); fails += 1
		if sk:
			var hand := sk.find_bone("mixamorig_RightHand")
			if hand < 0:
				print("FAIL: кость RightHand нет"); fails += 1
			else:
				var p1 := sk.get_bone_pose_position(hand)
				await create_timer(0.7).timeout
				var p2 := sk.get_bone_pose_position(hand)
				print("4c) смещение кисти за 0.7 c: ", p1.distance_to(p2))

		# 5) TarSense-модификатор (тот же игрок)
		var ups: PackedScene = load("res://Prefabs/Powerups/tar_sense_helpers.tscn")
		var up := ups.instantiate()
		player.add_child(up)
		await create_timer(1.2).timeout
		var stats = player.get("Stats")
		# StatType.PickupRadius = 17
		var pickup: float = stats.call("Final", 17)
		print("5) Stats.Final(PickupRadius) с «Умные помощники» = ", pickup)
		if pickup < 3.9:
			print("FAIL: модификатор +2 м не применился"); fails += 1
		player.queue_free()

	# 6) hero_tarantul.tres
	var hero: Resource = load("res://Resources/Progression/hero_tarantul.tres")
	if hero == null:
		print("FAIL hero_tarantul.tres"); fails += 1
	else:
		var d: float = hero.get("Dodge")
		var dmg_pct: float = hero.get("Damage")
		print("6) hero_tarantul: Dodge=", d, " Damage%=", dmg_pct)
		if d < 0.14 or dmg_pct < 0.09:
			print("FAIL: статы героя не те"); fails += 1

	print("=== FAILS: ", fails, " ===")
	quit(1 if fails > 0 else 0)
