extends SceneTree
func _initialize():
    var ps = load("res://Objects/Models/Environment/City_Block1/env_tree1.fbx")
    var inst = ps.instantiate()
    print("ROOT: ", inst.name, " children=", inst.get_child_count())
    for c in inst.get_children():
        print("  child: ", c.name, " type=", c.get_class())
    quit()
