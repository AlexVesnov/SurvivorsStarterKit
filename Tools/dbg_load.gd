extends SceneTree
func _init() -> void:
	var ps: PackedScene = load("res://Prefabs/Arena/arena_block1.tscn")
	if ps == null:
		print("LOADCHECK FAIL"); quit(1); return
	var a = ps.instantiate()
	for n in ["env_dumpster_1","env_trashbags1_1","env_kiosk_1","env_fence_5","env_fence_6"]:
		var node = a.get_node_or_null("EnvironmentBlock1/" + n)
		print("LOADCHECK ", n, " pos=", node.position if node else "MISSING")
	var surf = a.get_node("ArenaGroundBlock1/Surface")
	print("LOADCHECK ground mesh=", surf.mesh.get("size") if surf and surf.mesh is PlaneMesh else "?")
	quit(0)
