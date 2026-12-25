extends SceneTree

## Автономная проверка загрузки боевых параметров префабов без запуска игры.
func _initialize():
	var paths = [
		"res://Prefabs/Enemies/enemy_leaper.tscn",
		"res://Prefabs/Enemies/enemy_ram.tscn",
		"res://Prefabs/Enemies/mini_bastion.tscn",
		"res://Prefabs/Enemies/mini_siege.tscn",
	]
	var failed = false
	for path in paths:
		var scene = load(path) as PackedScene
		if scene == null:
			push_error("RUSH PREFAB: не загружается " + path)
			failed = true
			continue
		var enemy = scene.instantiate()
		var cooldown = float(enemy.get("RushCooldownSec"))
		var windup = float(enemy.get("RushWindupSec"))
		var trigger = float(enemy.get("RushTriggerMeters"))
		var pursuit_timeout = float(enemy.get("RushPursuitTimeoutSec"))
		var is_siege = path.contains("mini_siege")
		var stand_min = float(enemy.get("KeepMinMeters" if is_siege else "HoldMinMeters"))
		var stand_max = float(enemy.get("KeepMaxMeters" if is_siege else "HoldMaxMeters"))
		var expected_trigger = 26.0 if path.contains("enemy_leaper") else 20.0
		var expected_stand_min = 12.0 if path.contains("enemy_leaper") else 8.0
		print("RUSH PREFAB: ", path, " cooldown=", cooldown,
			" windup=", windup, " trigger=", trigger,
			" pursuit_timeout=", pursuit_timeout, " stand=", stand_min, "–", stand_max)
		if cooldown <= 0.0 or windup <= 0.0 or pursuit_timeout < 0.0:
			push_error("RUSH PREFAB: некорректные параметры " + path)
			failed = true
		if not is_equal_approx(trigger, expected_trigger) \
			or not is_equal_approx(stand_min, expected_stand_min) \
			or not is_equal_approx(stand_max, expected_trigger):
			push_error("RUSH PREFAB: радиус/полоса не совпадают с решением владельца " + path)
			failed = true
		if is_siege and not is_equal_approx(float(enemy.get("TargetDistanceMeters")), 14.0):
			push_error("RUSH PREFAB: Siege должен подходить к середине полосы (14 м)")
			failed = true
		enemy.free()
	quit(1 if failed else 0)
