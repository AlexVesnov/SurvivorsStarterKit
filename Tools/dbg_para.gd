extends SceneTree
## Отладка ComicParallelogram: печатаем Skew/Size/Fill у параллелограммов
## главного меню.   godot -s Tools/dbg_para.gd

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var packed: PackedScene = load("res://Scenes/main_menu.tscn")
	root.add_child(packed.instantiate())
	for n in 10:
		await process_frame
	_walk(root)
	quit(0)

func _walk(node: Node, depth := 0) -> void:
	if node.get("Skew") != null:
		print("PARA FOUND: name=", node.name,
			" class=", node.get_class(),
			" script=", node.get_script(),
			" Skew=", node.get("Skew"),
			" Outer=", node.get("OuterBorder"),
			" Size=", (node as Control).size,
			" vis=", (node as CanvasItem).visible)
	for c in node.get_children():
		_walk(c, depth + 1)
