extends SceneTree
# Замер мирового AABB прикреплённых моделей оружия спины (игровой путь:
# WeaponVisuals + BoneAttachment3D + ScaleComp).
var _frames := 0
var _player: Node

func _initialize() -> void:
	_player = load("res://Prefabs/player.tscn").instantiate()
	get_root().add_child(_player)
	var w1 = load("res://Prefabs/Powerups/emi_morta.tscn").instantiate()
	_player.add_child(w1)
	var w2 = load("res://Prefabs/Powerups/tolchok.tscn").instantiate()
	_player.add_child(w2)

func _process(_dt: float) -> bool:
	_frames += 1
	if _frames == 90:
		for key in ["wpn_emi_morta_B", "wpn_tolchok_B"]:
			var m: Node3D = _player.find_child(key, true, false)
			if m == null:
				print("CHK: ", key, " NOT FOUND")
				continue
			var aabb := AABB()
			var any := false
			for vi in m.find_children("*", "VisualInstance3D", true, false):
				var v: VisualInstance3D = vi
				var world: AABB = v.get_global_transform() * v.get_aabb()
				aabb = aabb.merge(world) if any else world
				any = true
			print("CHK: ", key, " world_size=", aabb.size,
				" model_scale=", m.scale, " comp_scale=", m.get_parent_node_3d().scale,
				" socket_scale=", m.get_parent_node_3d().get_parent_node_3d().global_transform.basis.get_scale())
		quit()
	return false
