extends SceneTree
func _init() -> void:
	var errors: Array[String] = []
	for s in ["oma_mine","oma_gun_drone","oma_tesla","oma_turret","oma_support_drone","oma_siege_drone"]:
		var scene := load("res://Prefabs/Powerups/" + s + ".tscn")
		if scene == null:
			errors.append("SCENE FAIL: " + s)
			continue
		var n = scene.instantiate()
		if n == null or n.get("Config") == null:
			errors.append("INSTANTIATE FAIL: " + s)
		else:
			print("SCENE OK: ", s, " -> ", n.get("Config").get("DisplayName"))
	# каталог магазина: 24 предмета
	var shop = load("res://Resources/Economy/shop_data.tres")
	var cat = shop.get("Catalog")
	print("CATALOG SIZE: ", cat.size())
	for e in errors:
		printerr("ERROR: ", e)
	quit(0 if errors.is_empty() else 1)
