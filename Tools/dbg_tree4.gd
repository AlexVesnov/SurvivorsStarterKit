extends SceneTree
func _initialize():
    var ps = load("res://Prefabs/Arena/arena_block1.tscn")
    var inst = ps.instantiate()
    var mi = inst.get_node("EnvironmentBlock1/env_tree1_1/Model/tripo_node_cedc69c0") as MeshInstance3D
    print("override: ", mi.get_surface_override_material(0))
    var m = mi.get_active_material(0)
    print("active: ", m, " class=", m.get_class() if m else "null")
    # а через обёртку напрямую
    var w = load("res://Prefabs/Environment/env_tree1_fixed.tscn").instantiate()
    var mi2 = w.get_node("tripo_node_cedc69c0") as MeshInstance3D
    print("wrapper override: ", mi2.get_surface_override_material(0))
    quit()
