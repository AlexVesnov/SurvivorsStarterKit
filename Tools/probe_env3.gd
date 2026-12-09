extends SceneTree
func _initialize() -> void:
	var env = Environment.new()
	env.set("ambient_light_source", 2)
	env.set("ambient_light_color", Color(0.42, 0.46, 0.54))
	env.set("ambient_light_energy", 3.0)
	ResourceSaver.save(env, "C:/Temp/env_test.tres")
	print("PROBE3 saved")
	quit()
