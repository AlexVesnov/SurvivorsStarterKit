extends SceneTree
func _initialize():
    var ps = load("res://Prefabs/Environment/env_tree1_fixed.tscn")
    if ps == null:
        print("WRAPPER LOAD FAILED")
        quit()
        return
    var inst = ps.instantiate()
    var mi = inst.get_node("tripo_node_cedc69c0") as MeshInstance3D
    var m = mi.get_active_material(0)
    print("mat albedo tex: ", m.albedo_texture if m is BaseMaterial3D else "not base")
    quit()
