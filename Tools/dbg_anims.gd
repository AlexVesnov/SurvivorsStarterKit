extends SceneTree
func _initialize() -> void:
	call_deferred("_run")
func _run() -> void:
	var ps: PackedScene = load("res://Objects/Models/Heroes/OneManArmy/oma_hero.glb")
	var v := ps.instantiate()
	root.add_child(v)
	for k in 5:
		await process_frame
	var ap: AnimationPlayer = null
	var stack: Array = [v]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		if n is AnimationPlayer:
			ap = n
			break
		for c in n.get_children():
			stack.append(c)
	if ap:
		for a in ap.get_animation_list():
			print("CLIP: ", a, " len=", ap.get_animation(a).length)
	quit(0)
