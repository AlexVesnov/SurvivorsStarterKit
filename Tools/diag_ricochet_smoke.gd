extends SceneTree
## Смоук-тест интеграции Рикошета.
## Запуск: godot --headless -s Tools/diag_ricochet_smoke.gd
## 1) Все 30 конфигов грузятся, у оружия 10 уровней, у апгрейдов 1.
## 2) shop_data.tres: RicochetCatalog = 30.
## 3) Все 30 .tscn инстанцируются (скрипты Shooting/MeleeSweep/ChainDiscs/RicUpgrade).
## 4) player.tscn + SwapVisualToRicochet: скелет Рикошета, контроллер, кисть анимируется.
## 5) RicUpgrade кладёт стат-модификатор (ricback_killer: Final(Damage)=+0.2; Damage=4 в StatType).

const IDS := [
	"ric_pistol", "ric_smg", "ric_revolver", "ric_rifle",
	"ric_sword", "ric_knife", "ric_knuckles", "ric_tomahawk",
	"ric_tanto", "ric_shuriken", "ric_katana", "ric_kusarigama",
	"ricup_explosive", "ricup_pierce", "ricup_underslung", "ricup_bounce_ammo",
	"ricup_wide", "ricup_magnet", "ricup_poison", "ricup_bleed",
	"ricup_shadow", "ricup_smoke", "ricup_shuriken_bounce", "ricup_crit",
	"ricback_try_kill", "ricback_park", "ricback_spine", "ricback_accord",
	"ricback_dodge", "ricback_killer",
]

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
		var expect := 10 if id.begins_with("ric_") else 1
		if lvls.size() != expect:
			print("FAIL levels ", id, " = ", lvls.size()); fails += 1
	print("1) конфиги OK (", IDS.size(), ")")

	# 2) магазин
	var shop: Resource = load("res://Resources/Economy/shop_data.tres")
	var cat = shop.get("RicochetCatalog")
	if cat == null or cat.size() != 30:
		print("FAIL RicochetCatalog"); fails += 1
	else:
		print("2) RicochetCatalog = 30 OK")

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
		player.call("SwapVisualToRicochet")
		await process_frame
		await process_frame
		var sk := _skel_named(player, "ricochet")
		if sk == null:
			print("FAIL: скелет Рикошета не найден"); fails += 1
		else:
			print("4a) скелет Рикошета OK (кости: ", sk.get_bone_count(), ")")
		var found_ctrl := false
		for c in player.get_children():
			if str(c.get_script().resource_path).ends_with("RicochetAnimationController.cs"):
				found_ctrl = true
				var has: bool = c.call("HasAnimations")
				print("4b) контроллер: HasAnimations=", has)
				if not has:
					fails += 1
		if not found_ctrl:
			print("FAIL: RicochetAnimationController не найден"); fails += 1
		if sk:
			var hand := sk.find_bone("mixamorig_RightHand")
			if hand < 0:
				print("FAIL: кость RightHand нет"); fails += 1
			else:
				var p1 := sk.get_bone_pose_position(hand)
				await create_timer(0.7).timeout
				var p2 := sk.get_bone_pose_position(hand)
				print("4c) смещение кисти за 0.7 c: ", p1.distance_to(p2))

		# 5) RicUpgrade-модификатор (тот же игрок)
		var ups: PackedScene = load("res://Prefabs/Powerups/ricback_killer.tscn")
		var up := ups.instantiate()
		player.add_child(up)
		await create_timer(1.2).timeout
		var stats = player.get("Stats")
		var dmg: float = stats.call("Final", 4)  # StatType.Damage = 4
		print("5) Stats.Final(Damage) с «Инстинкты убийцы» = ", dmg)
		if dmg < 0.19:
			print("FAIL: модификатор +20% не применился"); fails += 1
		player.queue_free()

	print("=== FAILS: ", fails, " ===")
	quit(1 if fails > 0 else 0)
