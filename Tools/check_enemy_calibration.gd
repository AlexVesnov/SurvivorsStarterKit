extends SceneTree

## Валидация калибровки врагов 20.12: все 26 префабов грузятся, ключевые
## свойства матрицы проставлены. Запуск: Godot --headless --script Tools/check_enemy_calibration.gd

var scenes = [
	"enemy_minion", "enemy_warrior", "enemy_gunner", "enemy_rifleman",
	"enemy_leaper", "enemy_bulwark", "enemy_ram", "enemy_demolition",
	"enemy_sniper", "enemy_juggernaut", "enemy_warden", "enemy_zapper",
	"enemy_enforcer", "enemy_jetpack",
	"elite_executioner", "elite_heavy", "elite_crusher", "elite_sergeant",
	"elite_drone",
	"mini_bastion", "mini_boss_lord", "mini_siege", "mini_twin_strike",
	"mini_twin_blaze",
	"boss_goliath", "boss_crime_king", "boss_dr_cataclysm",
]

func _initialize() -> void:
	var errors := 0
	print("=== КАЛИБРОВКА ВРАГОВ 20.12 ===")
	print("сцена | HP+ур/лвл | урон+ур/лвл | броня | скор | кд | кольцо | орда")
	for name in scenes:
		var ps: PackedScene = load("res://Prefabs/Enemies/%s.tscn" % name)
		if ps == null:
			print("FAIL загрузка: ", name)
			errors += 1
			continue
		var e = ps.instantiate()
		var ranged := e.get("KeepMaxMeters") != null and float(e.get("KeepMaxMeters")) > 0.0
		var cd := "?"
		var timer = e.get_node_or_null("AttackCooldown")
		if timer: cd = str(timer.wait_time)
		print("%s | %s+%s | %s+%s | %s | %s | %s | %s-%s | %s" % [
			name, e.get("Lifepoints"), e.get("HpPerPlayerLevel"),
			e.get("Damages"), e.get("DamagePerPlayerLevel"),
			e.get("Armor"), e.get("MovementSpeed"), cd,
			e.get("SpawnRadiusMinMeters"), e.get("SpawnRadiusMaxMeters"),
			e.get("GroupSizesByDifficulty")])
		# базовые инварианты
		if float(e.get("HpPerPlayerLevel")) < 0.0:
			print("  WARN: HpPerPlayerLevel < 0 (legacy-путь): ", name); errors += 1
		if int(e.get("Damages")) > 0 and float(e.get("DamagePerPlayerLevel")) < 0.0:
			print("  WARN: DamagePerPlayerLevel < 0 (legacy-путь): ", name); errors += 1
		if float(e.get("SpawnRadiusMinMeters")) <= 0.0:
			print("  WARN: нет кольца спавна: ", name); errors += 1
		if ranged and e.get("ProjectilePrefab") == null:
			print("  FAIL: рендж без снаряда: ", name); errors += 1
		if float(e.get("RushCooldownSec")) > 0.0 and float(e.get("HoldMaxMeters")) <= 0.0:
			print("  WARN: рывок без полосы дистанции: ", name); errors += 1
		e.free()
	# граната
	var g = load("res://Prefabs/Enemies/enemy_grenade.tscn")
	if g:
		var gr = g.instantiate()
		print("grenade FuseSec=", gr.get("FuseSec"), " Radius=", gr.get("ExplosionRadiusMeters"))
		if float(gr.get("FuseSec")) <= 0.0: errors += 1
		gr.free()
	else:
		print("FAIL: граната не грузится"); errors += 1
	# HUD
	var hud = load("res://Scenes/HUD.tscn")
	if hud and hud.instantiate().get_node_or_null("StatusEffects"):
		print("HUD: StatusEffects ok")
	else:
		print("FAIL: HUD StatusEffects"); errors += 1
	print("ERRORS: ", errors)
	quit(1 if errors > 0 else 0)
