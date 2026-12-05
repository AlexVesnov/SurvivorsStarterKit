# Диагностика: какие узлы блоков арены есть в main_scene.tscn.
extends SceneTree

func _initialize() -> void:
	var packed: PackedScene = load("res://Scenes/main_scene.tscn")
	if packed == null:
		print("ERR load main_scene")
		quit(1)
		return
	var scene: Node = packed.instantiate()
	print("children of MainScene:")
	for c in scene.get_children():
		var v: String = ""
		if c is Node3D:
			v = " visible=" + str((c as Node3D).visible)
		print("  - ", c.name, " (", c.get_class(), ")", v)
	scene.queue_free()
	quit(0)
