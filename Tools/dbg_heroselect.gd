extends SceneTree
## Диагностика вёрстки экрана выбора героя: глобальные границы всех
## верхних элементов в базовых пикселях вьюпорта.
##   godot -s Tools/dbg_heroselect.gd

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var packed: PackedScene = load("res://Scenes/hero_select.tscn")
	root.add_child(packed.instantiate())
	for n in 6:
		await process_frame
	print("=== viewport: ", root.size, " ===")
	for c in root.get_children():
		_walk(c, c.name)
	quit(0)

func _walk(node: Node, path: String) -> void:
	if node is Control:
		var c := node as Control
		if not c.visible:
			return
		var r := Rect2(c.global_position, c.size)
		print(path, "  [", int(r.position.x), "..", int(r.end.x),
			" x ", int(r.position.y), "..", int(r.end.y), "]  min=", c.get_combined_minimum_size())
	for ch in node.get_children():
		_walk(ch, path + "/" + ch.name)
