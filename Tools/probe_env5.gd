extends SceneTree
func _initialize() -> void:
	for p in ["res://Resources/Quality/quality_medium.tres",
			"res://Resources/Quality/quality_low.tres"]:
		var a = load(p)
		print("PROBE5 ", p, " source=", a.get("ambient_light_source"),
			" energy=", a.get("ambient_light_energy"))
	quit()
