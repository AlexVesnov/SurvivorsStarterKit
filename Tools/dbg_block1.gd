extends SceneTree
func _initialize():
    var ps = load("res://Prefabs/Arena/arena_block1.tscn")
    if ps == null:
        print("SCENE LOAD FAILED")
        quit(); return
    var inst = ps.instantiate()
    var env = inst.get_node("EnvironmentBlock1")
    var names := []
    for c in env.get_children():
        if c.name.begins_with("env_") or c.name.begins_with("park_") or c.name.begins_with("ParkPond"):
            names.append(c.name)
    print("objects: ", names.size())
    for n in ["env_building_brick_1","env_shop_row_1","env_shop_corner_1","env_building_apartment_1",
              "env_building_apartment1_1","env_building_apartment_red_1","env_grocery_store_1",
              "env_arch_1","env_park_fence_1","park_lamp_1","env_bush_1","env_green_grass_1",
              "env_green_grass1_1","ParkPondRound"]:
        print("  ", n, ": ", "OK" if env.get_node_or_null(n) else "MISSING")
    # проверка дерева: материал с текстурой
    var tree = env.get_node("env_tree1_1/Model/tripo_node_cedc69c0") as MeshInstance3D
    if tree:
        var m = tree.get_active_material(0)
        print("tree mat tex: ", m.albedo_texture != null if m is BaseMaterial3D else "no")
    else:
        print("tree node path changed?")
    quit()
