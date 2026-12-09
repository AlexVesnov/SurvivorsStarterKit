extends SceneTree
func _initialize() -> void:
	var ids := ["wpn_emi_morta", "wpn_zalp", "wpn_tolchok", "wpn_cyclon", "wpn_plazmagan", "wpn_grom"]
	var wrapper := Node3D.new()
	get_root().add_child(wrapper)
	for id in ids:
		var p := "res://Objects/Models/Heroes/OneManArmy/weapon/%s.glb" % id
		var ps: PackedScene = load(p)
		if ps == null:
			print("SIZE: ", id, " NOT LOADED")
			continue
		var n: Node3D = ps.instantiate()
		wrapper.add_child(n)
		var aabb := AABB()
		var any := false
		for vi in n.find_children("*", "VisualInstance3D", true, false):
			var v: VisualInstance3D = vi
			var local: AABB = v.get_aabb()
			var world: AABB = v.get_global_transform() * local
			aabb = aabb.merge(world) if any else world
			any = true
		print("SIZE: ", id, " size=", aabb.size, " (any=", any, ")")
		n.queue_free()
	quit()
