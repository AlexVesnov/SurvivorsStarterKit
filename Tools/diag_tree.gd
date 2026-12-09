extends SceneTree

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	var scene = load("res://Scenes/main_scene.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	for i in 60:
		await physics_frame
	print("DT: root children:")
	for n in root.get_children():
		print("DT:  - ", n.name, " [", n.get_class(), "]",
			" script=", n.get_script() != null and n.get_script().resource_path or "")
	print("DT: current_scene=", current_scene.name, " children:")
	for n in current_scene.get_children():
		print("DT:  - ", n.name, " [", n.get_class(), "]",
			" script=", n.get_script() != null and n.get_script().resource_path or "")
	var gm = root.get_node_or_null("GameManager")
	print("DT: autoload gm=", gm, " current_scene gm=",
		current_scene.get_node_or_null("GameManager"))
	if gm != null:
		print("DT: gm.Player=", gm.get("Player"), " in tree=",
			gm.get("Player") != null and (gm.get("Player") as Node).is_inside_tree())
	quit()
