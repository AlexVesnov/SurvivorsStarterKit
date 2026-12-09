extends SceneTree
func _initialize() -> void:
	var a = load("res://Resources/Quality/quality_high.tres")
	print("PROBE4 quality_high source=", a.get("ambient_light_source"),
		" energy=", a.get("ambient_light_energy"))
	var b = load("C:/Temp/env_test.tres")
	print("PROBE4 env_test source=", b.get("ambient_light_source"),
		" energy=", b.get("ambient_light_energy"))
	quit()
