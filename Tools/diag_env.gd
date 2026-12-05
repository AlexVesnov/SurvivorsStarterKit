extends SceneTree

func _initialize():
    var ps = load("res://Prefabs/Arena/environment_block1.tscn")
    if ps == null:
        print("DIAG: FAILED to load environment_block1.tscn")
        quit(1)
    var root = ps.instantiate()
    get_root().add_child(root)
    await process_frame
    await process_frame
    var n = 0
    var missing := []
    for child in root.get_children():
        n += 1
        var model = child.get_node_or_null("Model")
        if model == null:
            missing.append(child.name)
            continue
        if n <= 6:
            var mi := _find_mesh(model)
            if mi != null:
                var aabb: AABB = mi.get_aabb()
                print("DIAG ", child.name, " pos=", child.position,
                      " mesh_aabb=", aabb.size, " scale=", (model as Node3D).scale)
    print("DIAG total children=", n, " missing model=", missing.size())
    quit(0)

func _find_mesh(node: Node) -> MeshInstance3D:
    if node is MeshInstance3D:
        return node
    for c in node.get_children():
        var r = _find_mesh(c)
        if r != null:
            return r
    return null
